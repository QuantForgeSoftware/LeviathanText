using LeviathanText.Contracts;
using PDFtoImage;
using SkiaSharp;

namespace LeviathanText.Imaging;

/// <summary>
/// Bounded PDF page rasterization for ingestion (Phase 4). PDFtoImage/PDFium is used only
/// to render pages to PNG; no PDF text extraction or layout interpretation is claimed.
/// Pages are rendered sequentially because PDFium is not thread-safe. The original PDF is
/// not copied into the project store; rendered derivatives are immutable captures.
/// </summary>
public static class PdfRenderer
{
    public const long MaxEncodedBytes = 200L * 1024 * 1024;
    public const int MaxPages = 500;
    public const int DefaultDpi = 200;
    public const int MaxDimension = 12_000;
    public const long MaxPixels = 50_000_000;

    public sealed record RenderedPage(int PageNumber, string ImagePath, int WidthPx, int HeightPx, Checksum Checksum);

    /// <summary>Whole-document limits for untrusted uploads. Existing paged imports may still request a prefix.</summary>
    public sealed record CompleteDocumentLimits(int Pages, long Pixels, long PagePixels, int PageBytes);

    // PDFtoImage declares platform support but its analyzer only recognizes a platform
    // attribute; the runtime guard below is the effective check for this application.
#pragma warning disable CA1416
    public static IReadOnlyList<RenderedPage> Render(
        string pdfPath, string outputDirectory, int dpi = DefaultDpi, int maxPages = MaxPages,
        CompleteDocumentLimits? complete = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = pdfPath,
                Message = "PDF file is not readable on this host.",
            });
        if (string.IsNullOrWhiteSpace(outputDirectory))
            throw new ArgumentException("An output directory is required.", nameof(outputDirectory));

        var file = new FileInfo(pdfPath);
        if (file.Length > MaxEncodedBytes)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.RejectedArchive,
                Scope = pdfPath,
                Details = new Dictionary<string, string>
                {
                    ["bytes"] = file.Length.ToString(),
                    ["max"] = MaxEncodedBytes.ToString(),
                },
                Message = "PDF exceeds the configured size limit.",
            });

        dpi = Math.Clamp(dpi, 72, 600);
        maxPages = Math.Clamp(maxPages, 1, MaxPages);
        var bytes = File.ReadAllBytes(pdfPath);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sizes = Conversion.GetPageSizes(bytes, password: null);
            if (sizes.Count == 0)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.RejectedArchive,
                    Scope = pdfPath,
                    Message = "PDF contains no pages.",
                });

            if (complete is not null && sizes.Count > complete.Pages)
                throw CompleteDocumentRefusal(pdfPath, $"The PDF contains more than {complete.Pages} pages. Split it into smaller PDFs.");
            int count = complete is null ? Math.Min(sizes.Count, maxPages) : sizes.Count;
            long totalPixels = 0;
            int[] pageDpis = new int[count];
            for (int i = 0; i < count; i++)
            {
                int pageDpi = dpi;
                long pageLimit = complete?.PagePixels ?? MaxPixels;
                var (width, height) = DimensionsAt(pageDpi);
                while (complete is not null && pageDpi > 72 && width > 0 && height > 0
                    && !Fits(width, height, pageLimit))
                    (width, height) = DimensionsAt(--pageDpi);
                if (!Fits(width, height, pageLimit))
                    throw new LeviathanException(new LeviathanError
                    {
                        Code = ErrorCode.RejectedArchive,
                        Scope = $"{pdfPath}#page-{i + 1}",
                        Details = new Dictionary<string, string>
                        {
                            ["width"] = width.ToString(),
                            ["height"] = height.ToString(),
                            ["maxDimension"] = MaxDimension.ToString(),
                            ["maxPixels"] = pageLimit.ToString(),
                        },
                        Message = "Rendered PDF page falls outside the supported pixel and dimension bounds.",
                    });
                totalPixels += width * height;
                if (complete is not null && totalPixels > complete.Pixels)
                    throw CompleteDocumentRefusal(pdfPath, "The PDF exceeds the total raster size allowed for an upload. Split it into smaller PDFs.");
                pageDpis[i] = pageDpi;

                (long Width, long Height) DimensionsAt(int atDpi) =>
                    ((long)Math.Ceiling(sizes[i].Width * atDpi / 72.0),
                     (long)Math.Ceiling(sizes[i].Height * atDpi / 72.0));
            }

            var stem = SafeStem(Path.GetFileNameWithoutExtension(pdfPath));
            var targets = Enumerable.Range(1, count)
                .Select(page => Path.Combine(outputDirectory, $"{stem}-page-{page:0000}.png")).ToArray();
            // Check every predictable destination before rendering even the first page.
            // Exclusive creation below also protects against later competing writers.
            foreach (var target in targets)
                if (Path.Exists(target) || new FileInfo(target).LinkTarget is not null)
                    throw OutputRefusal(target, "pdf-output-exists",
                        "PDF page destination already exists. Choose a new output directory; existing files are never replaced.");
            Directory.CreateDirectory(outputDirectory);
            var pages = new List<RenderedPage>(count);

            for (int page = 0; page < count; page++)
            {
                int pageDpi = pageDpis[page];
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var bitmap = Conversion.ToImage(bytes, page, password: null, new RenderOptions(Dpi: pageDpi));
                    using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 90)
                        ?? throw new LeviathanException(new LeviathanError
                        {
                            Code = ErrorCode.RejectedArchive,
                            Scope = $"{pdfPath}#page-{page + 1}",
                            Message = "Rendered PDF page could not be encoded as PNG.",
                        });
                    if (complete is not null && encoded.Size > complete.PageBytes)
                    {
                        if (pageDpi == 72)
                            throw CompleteDocumentRefusal(pdfPath, "A rendered PDF page exceeds the supported capture size.");
                        pageDpi = Math.Max(72, pageDpi * 4 / 5);
                        continue;
                    }
                    var imagePath = targets[page];
                    var imageBytes = encoded.ToArray();
                    PublishNewPage(imagePath, imageBytes);
                    pages.Add(new RenderedPage(page + 1, imagePath, bitmap.Width, bitmap.Height,
                        ImageDecoder.ChecksumOf(imageBytes)));
                    break;
                }
            }

            return pages;
        }
        catch (LeviathanException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.RejectedArchive,
                Scope = pdfPath,
                Details = new Dictionary<string, string> { ["reason"] = ex.GetType().Name },
                Message = "PDF could not be rendered; it may be encrypted, malformed or unsupported.",
            });
        }
    }
#pragma warning restore CA1416

    private static bool Fits(long width, long height, long limit) =>
        width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension && width * height <= limit;

    private static LeviathanException CompleteDocumentRefusal(string path, string message) => new(new LeviathanError
    {
        Code = ErrorCode.RejectedArchive, Scope = path,
        Details = new Dictionary<string, string> { ["reason"] = "pdf-document-limit" },
        Message = message,
    });

    // This operation owns only the newly created stream. Never delete a pathname
    // on failure: another writer could have replaced it, and earlier derivatives
    // may already be in use. Partial/new files can remain after a later failure.
    private static void PublishNewPage(string targetPath, byte[] imageBytes)
    {
        FileStream output;
        try { output = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw OutputRefusal(targetPath, "pdf-output-not-created",
                "Could not create a new PDF page destination. Choose a new writable output directory; existing files are never replaced.");
        }
        using (output) output.Write(imageBytes);
    }

    private static LeviathanException OutputRefusal(string path, string reason, string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation, Scope = path,
        Details = new Dictionary<string, string> { ["reason"] = reason }, Message = message,
    });

    private static string SafeStem(string stem)
    {
        var chars = stem.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray();
        var safe = new string(chars).Trim('-');
        return string.IsNullOrEmpty(safe) ? "pdf" : safe[..Math.Min(48, safe.Length)];
    }
}
