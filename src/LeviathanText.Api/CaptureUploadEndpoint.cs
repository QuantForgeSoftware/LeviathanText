using System.Security.Cryptography;
using System.Text;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

namespace LeviathanText.Api;

internal static class CaptureUploadEndpoint
{
    private const string ImageNameHeader = "X-Leviathan-Image-Name";
    private const string PdfNameHeader = "X-Leviathan-Pdf-Name";
    private static readonly PdfRenderer.CompleteDocumentLimits PdfLimits = new(Pages: 50, Pixels: 220_000_000,
        PagePixels: CaptureDisplayService.MaxSourcePixels, PageBytes: CaptureDisplayService.MaxEncodedBytes);
    private static readonly SemaphoreSlim PdfDecodeGate = new(1, 1);

    public static Task<IResult> Image(HttpContext http, IConfiguration configuration, LocalStore store,
        ApiStoreLifetime lifetime, ProjectService projects, InterchangeService interchange, ICaptureDisplayService display, string id,
        CancellationToken cancellationToken) =>
        Import(http, configuration, store, lifetime, projects, interchange, id, display, cancellationToken);

    public static Task<IResult> Pdf(HttpContext http, IConfiguration configuration, LocalStore store,
        ApiStoreLifetime lifetime, ProjectService projects, InterchangeService interchange, string id,
        CancellationToken cancellationToken) =>
        Import(http, configuration, store, lifetime, projects, interchange, id, display: null, cancellationToken);

    private static async Task<IResult> Import(HttpContext http, IConfiguration configuration, LocalStore store,
        ApiStoreLifetime lifetime, ProjectService projects, InterchangeService interchange, string id,
        ICaptureDisplayService? display,
        CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        try
        {
            CaptureAccessPolicy.BindWrite(http, store, configuration, projectId);
            _ = projects.Load(projectId);
            return await ReadUpload(http, lifetime, interchange, LoadCurrent, display, cancellationToken);
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Write access to this project is no longer available." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        NativeProject LoadCurrent()
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
            return projects.Load(projectId);
        }
    }

    private static async Task<IResult> ReadUpload(HttpContext http, ApiStoreLifetime lifetime, InterchangeService interchange,
        Func<NativeProject> loadCurrent, ICaptureDisplayService? display, CancellationToken cancellationToken)
    {
        bool pdf = display is null;
        long byteLimit = pdf ? ImageResolver.MaxBytes : CaptureDisplayService.MaxEncodedBytes;
        var request = http.Request;
        if (!string.Equals(request.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            return Results.Json(new { message = "Send one file as application/octet-stream." },
                statusCode: StatusCodes.Status415UnsupportedMediaType);
        var names = request.Headers[pdf ? PdfNameHeader : ImageNameHeader];
        if (names.Count != 1 || names[0] is not { Length: > 0 and <= 4096 } encodedName)
            return Results.BadRequest(new { message = "Supply the upload filename." });
        string filename = Uri.UnescapeDataString(encodedName);
        if (filename.Length is 0 or > 255 || filename is "." or ".."
            || filename.IndexOfAny(['/', '\\']) >= 0 || filename.Any(char.IsControl))
            return Results.BadRequest(new { message = "Supply a filename without a path or control characters." });
        if (request.ContentLength > byteLimit)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = byteLimit;

        Directory.CreateDirectory(lifetime.UploadDirectory);
        string key = Guid.NewGuid().ToString("N");
        string staged = Path.Combine(lifetime.UploadDirectory, key + ".part");
        string? destination = null;
        bool published = false;
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
                Options = FileOptions.Asynchronous, BufferSize = 64 * 1024,
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var output = new FileStream(staged, options))
            {
                var buffer = new byte[64 * 1024];
                long total = 0;
                while (true)
                {
                    int available = (int)Math.Min(buffer.Length, byteLimit - total + 1);
                    int read = await request.Body.ReadAsync(buffer.AsMemory(0, available), cancellationToken);
                    if (read == 0) break;
                    total += read;
                    if (total > byteLimit) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            if (display is null)
                return await PublishPdf(staged, filename, lifetime.UploadDirectory, key, interchange, loadCurrent,
                    cancellationToken);

            Checksum checksum;
            string extension;
            try
            {
                (checksum, extension) = await display.ValidateUploadAsync(staged, cancellationToken);
            }
            catch (LeviathanException error) when (error.Error.Code is ErrorCode.RejectedArchive or ErrorCode.StageContractViolation)
            {
                return Results.UnprocessableEntity(new { message = error.Error.Message });
            }

            destination = Path.Combine(lifetime.UploadDirectory, key + extension);
            File.Move(staged, destination);
            for (int attempt = 0; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var project = loadCurrent();
                var duplicate = project.Objects.SelectMany(obj => obj.Surfaces.Select(surface => (Object: obj, Surface: surface)))
                    .FirstOrDefault(item => item.Surface.ExternalRefs.GetValueOrDefault(InterchangeService.UploadFilenameRef) == filename
                        && item.Surface.Captures.FirstOrDefault()?.Frame.ImageChecksum.Digest == checksum.Digest);
                if (duplicate.Surface is not null)
                {
                    var capture = duplicate.Surface.Captures[0];
                    if (!await MatchesSavedSource(capture.ImageLocation, checksum.Digest, byteLimit, cancellationToken))
                        return SavedSourceUnavailable();
                    _ = loadCurrent();
                    return Receipt(duplicate.Object, duplicate.Surface, reused: true);
                }
                try
                {
                    var imported = interchange.ImportImage(project, destination, "codex-page", originalFilename: filename);
                    published = true;
                    return Receipt(imported, imported.Surfaces[0], reused: false);
                }
                catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict && attempt < 2)
                {
                    // Read the authoritative project again after a competing project edit.
                }
            }
        }
        finally
        {
            File.Delete(staged);
            if (!published && destination is not null) File.Delete(destination);
        }
    }

    private static async Task<IResult> PublishPdf(string staged, string filename, string root, string key,
        InterchangeService interchange, Func<NativeProject> loadCurrent, CancellationToken cancellationToken)
    {
        string digest;
        await using (var file = File.OpenRead(staged))
            digest = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken));

        // Bound native rasterization across uploads and let identical requests reuse the first result.
        await PdfDecodeGate.WaitAsync(cancellationToken);
        string? destination = null;
        bool published = false;
        try
        {
            var duplicate = FindPdf(loadCurrent(), filename, digest);
            if (duplicate is not null) return await ReusePdf(duplicate);

            // Derivatives and source belong to exactly one upload.
            destination = Path.Combine(root, "pdf-" + key);
            Directory.CreateDirectory(destination);
            string original = Path.Combine(destination, "source.pdf");
            File.Move(staged, original);
            IReadOnlyList<PdfRenderer.RenderedPage> pages;
            try
            {
                pages = PdfRenderer.Render(original, destination, complete: PdfLimits, cancellationToken: cancellationToken);
            }
            catch (LeviathanException error) when (error.Error.Code == ErrorCode.RejectedArchive)
            {
                string? message = error.Error.Details?.GetValueOrDefault("reason") == "pdf-document-limit"
                    ? error.Error.Message : "Choose a readable, unencrypted PDF within the supported dimensions.";
                return Results.UnprocessableEntity(new { message });
            }

            // Register distinct page filenames for the same upload identity used for deduplication.
            string nameDigest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(filename)).AsSpan(0, 8));
            var registeredPages = new PdfRenderer.RenderedPage[pages.Count];
            for (int index = 0; index < pages.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = pages[index];
                string name = FormattableString.Invariant($"pdf-{digest}-{nameDigest}-page-{page.PageNumber:0000}.png");
                string path = Path.Combine(destination, name);
                File.Move(page.ImagePath, path);
                registeredPages[index] = page with { ImagePath = path };
            }

            for (int attempt = 0; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var project = loadCurrent();
                duplicate = FindPdf(project, filename, digest);
                if (duplicate is not null) return await ReusePdf(duplicate);
                try
                {
                    var imported = interchange.ImportUploadedPdf(project, registeredPages, filename, digest);
                    published = true;
                    return PdfReceipt(imported, reused: false);
                }
                catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict && attempt < 2)
                {
                    // Retry only the project write. The exact same source and page derivatives remain staged.
                }
            }
        }
        finally
        {
            try
            {
                if (!published && destination is not null && Directory.Exists(destination))
                    Directory.Delete(destination, recursive: true);
            }
            finally
            {
                PdfDecodeGate.Release();
            }
        }

        async Task<IResult> ReusePdf(NativeObject obj)
        {
            if (obj.Surfaces.Count == 0 || obj.Surfaces.Any(surface => surface.Captures.Count != 1))
                return SavedSourceUnavailable();
            string? parent = Path.GetDirectoryName(obj.Surfaces[0].Captures[0].ImageLocation);
            if (parent is null || !await MatchesSavedSource(Path.Combine(parent, "source.pdf"), digest,
                    ImageResolver.MaxBytes, cancellationToken))
                return SavedSourceUnavailable();
            foreach (var surface in obj.Surfaces)
            {
                var capture = surface.Captures[0];
                if (!await MatchesSavedSource(capture.ImageLocation, capture.Frame.ImageChecksum.Digest,
                        CaptureDisplayService.MaxEncodedBytes, cancellationToken))
                    return SavedSourceUnavailable();
            }
            _ = loadCurrent();
            return PdfReceipt(obj, reused: true);
        }
    }

    internal static async Task<bool> MatchesSavedSource(string location, string digest, long maxBytes, CancellationToken cancellationToken)
    {
        if (!Path.IsPathFullyQualified(location)) return false;
        try
        {
            var file = new FileInfo(location);
            if (!file.Exists || file.LinkTarget is not null || file.Length > maxBytes) return false;
            await using var stream = new FileStream(location, FileMode.Open, FileAccess.Read, FileShare.Read,
                64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length > maxBytes) return false;
            string actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken));
            return stream.Position <= maxBytes && string.Equals(actual, digest, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static IResult SavedSourceUnavailable() => Results.Conflict(new
    {
        code = "saved_capture_unavailable",
        message = "This file is already registered, but a saved source file is missing or has changed. Restore or rebind the collection's capture files.",
    });

    private static NativeObject? FindPdf(NativeProject project, string filename, string digest) =>
        project.Objects.FirstOrDefault(item =>
            item.Metadata.GetValueOrDefault(InterchangeService.PdfUploadFilename) == filename
            && item.Metadata.GetValueOrDefault(InterchangeService.PdfUploadSourceChecksum) == digest);

    private static IResult PdfReceipt(NativeObject obj, bool reused) =>
        Results.Ok(new
        {
            objectId = obj.Id, reused,
            pages = obj.Surfaces.Select(surface => new { surfaceId = surface.Id, captureId = surface.Captures[0].Id }),
        });

    private static IResult Receipt(NativeObject obj, NativeSurface surface, bool reused) =>
        Results.Ok(new { objectId = obj.Id, surfaceId = surface.Id, captureId = surface.Captures[0].Id, reused });
}
