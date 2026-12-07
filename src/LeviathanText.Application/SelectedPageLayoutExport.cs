using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public static partial class ProjectBundle
{
    public const int MaxSelectedPageLayouts = 12;
    private const int MaxSelectedPageBytes = 12 * 1024 * 1024;
    public const long MaxSelectedSourceArchiveBytes = 64L * 1024 * 1024;

    public readonly record struct PageLayoutTarget(EntityId SurfaceId, EntityId CaptureId, EntityId FrameRef);

    public static string? RegisteredPageLayoutFilename(NativeProject project, EntityId surfaceId)
    {
        var surface = NativeImageTarget.Surface(project, surfaceId);
        var capture = surface.Captures.FirstOrDefault();
        var filename = surface.ExternalRefs.GetValueOrDefault(InterchangeService.UploadFilenameRef);
        if (!ValidRegisteredImageFilename(filename) || capture is null || capture.Frame.ImageRef != capture.Id
            || capture.WidthPx is not > 0 || capture.HeightPx is not > 0 || surface.Lines.Count == 0
            || surface.Lines.Any(line => line.FrameRef != capture.Id)
            || surface.Regions.Any(region => region.FrameRef != capture.Id))
            return null;

        string normalizedName = filename.Normalize();
        bool ambiguous = project.Objects.SelectMany(owner => owner.Surfaces).Any(other =>
            other.Id != surface.Id && RegisteredImageFilename(other, other.Captures.FirstOrDefault()) is { } otherName
            && StringComparer.OrdinalIgnoreCase.Equals(normalizedName, otherName.Normalize()));
        return ambiguous ? null : filename;
    }

    public static byte[] ExportSelectedPageLayouts(NativeProject project, IReadOnlyList<PageLayoutTarget> targets,
        CancellationToken cancellationToken = default)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            int index = 0;
            foreach (var page in SelectedPageLayouts(project, targets, cancellationToken))
                WriteTextEntry(archive, PageEntry(++index), page.Xml);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (output.Length > MaxSelectedPageBytes)
            throw new InvalidDataException("The PAGE archive exceeds the download size limit. Select fewer pages.");
        return output.ToArray();
    }

    public static async Task<FileStream> ExportSelectedPageSources(NativeProject project, IReadOnlyList<PageLayoutTarget> targets,
        CancellationToken cancellationToken = default)
    {
        var output = OpenPrivateExportArchive("page-sources");
        try
        {
            int index = 0;
            long remaining = MaxSelectedSourceArchiveBytes;
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var page in SelectedPageLayouts(project, targets, cancellationToken))
                {
                    if (!PortableSourceName(page.Filename))
                        throw new InvalidDataException("Each packaged source needs its exact portable PNG or JPEG filename.");
                    byte[] bytes = await CaptureDisplayService.ReadVerifiedArchiveSource(project, page.Capture, page.Filename, cancellationToken);
                    remaining -= bytes.Length + page.XmlLength;
                    if (remaining < 0)
                        throw new InvalidDataException("The images and PAGE documents exceed 64 MiB. Select fewer pages.");
                    var image = archive.CreateEntry($"images/{page.Filename}", CompressionLevel.NoCompression);
                    await using (var member = image.Open())
                        await member.WriteAsync(bytes, cancellationToken);
                    WriteTextEntry(archive, $"page/{PageEntry(++index)}", page.Xml);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (output.Length > MaxSelectedSourceArchiveBytes)
                throw new InvalidDataException("The source archive exceeds the 64-MiB download limit. Select fewer pages.");
            output.Position = 0;
            return output;
        }
        catch
        {
            await output.DisposeAsync();
            throw;
        }
    }

    internal static FileStream OpenPrivateExportArchive(string purpose)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.None,
            Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose, BufferSize = 64 * 1024,
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(Path.Combine(Path.GetTempPath(), $"lt-{purpose}-{Guid.NewGuid():N}.zip"), options);
    }

    private static string PageEntry(int index) => index.ToString("000", System.Globalization.CultureInfo.InvariantCulture) + ".page.xml";

    private static IEnumerable<(NativeCapture Capture, string Filename, string Xml, int XmlLength)> SelectedPageLayouts(
        NativeProject project, IReadOnlyList<PageLayoutTarget> targets, CancellationToken cancellationToken)
    {
        if (targets.Count is 0 or > MaxSelectedPageLayouts || targets.Select(target => target.SurfaceId).Distinct().Count() != targets.Count)
            throw new InvalidDataException("Select up to 12 distinct pages with saved layout.");

        var exchange = new InterchangeService(new ProjectService(ProjectStoreFree.Instance));
        var imageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int totalBytes = 0;
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var surface = NativeImageTarget.Surface(project, target.SurfaceId);
            var capture = NativeImageTarget.Capture(project, surface, "PAGE export requires a primary capture.");
            if (surface.Lines.Count == 0)
                throw new InvalidDataException("Every selected page needs saved line layout.");
            var filename = RegisteredImageFilename(surface, capture);
            if (!ValidRegisteredImageFilename(filename))
                throw new InvalidDataException("Every selected image needs its registered filename without a directory.");
            if (!imageNames.Add(filename.Normalize()))
                throw new InvalidDataException("Selected pages have indistinguishable registered image filenames.");

            string xml = exchange.ExportStandardPageLayout(project, target.SurfaceId, filename, target.CaptureId, target.FrameRef);
            int bytes = Encoding.UTF8.GetByteCount(xml);
            if (bytes > TeiXml.MaxAttachmentBytes)
                throw new InvalidDataException("Every selected PAGE document must fit within 2 MiB.");
            if (totalBytes + bytes > MaxSelectedPageBytes)
                throw new InvalidDataException("The selected PAGE documents exceed 12 MiB. Select fewer pages.");
            totalBytes += bytes;
            yield return (capture, filename, xml, bytes);
        }
    }

    public static bool PortableSourceName(string filename)
    {
        string extension = Path.GetExtension(filename);
        if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            return false;
        if (Encoding.UTF8.GetByteCount(filename) > 255 || filename.IndexOfAny(['<', '>', ':', '"', '|', '?', '*']) >= 0)
            return false;
        string stem = filename[..filename.IndexOf('.')].TrimEnd().ToUpperInvariant();
        return stem.Length > 0 && stem is not ("CON" or "PRN" or "AUX" or "NUL")
            && !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                && (stem[3] is >= '1' and <= '9' or '¹' or '²' or '³'));
    }

    internal static string? RegisteredImageFilename(NativeSurface surface, NativeCapture? capture) =>
        surface.ExternalRefs.GetValueOrDefault(InterchangeService.UploadFilenameRef)
        ?? (capture?.ImageLocation is { } path && Path.IsPathFullyQualified(path) ? Path.GetFileName(path) : null);

    private static bool ValidRegisteredImageFilename([NotNullWhen(true)] string? filename) =>
        !string.IsNullOrWhiteSpace(filename) && filename.Length <= 255 && filename is not ("." or "..")
        && filename.IndexOfAny(['/', '\\']) < 0 && !filename.Any(char.IsControl);
}
