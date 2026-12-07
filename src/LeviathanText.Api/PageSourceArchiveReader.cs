using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ICSharpCode.SharpZipLib.Checksum;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;

namespace LeviathanText.Api;

internal static class PageSourceArchiveReader
{
    public const long MaxArchiveBytes = ProjectBundle.MaxSelectedSourceArchiveBytes;
    private const int MaxMetsBytes = 64 * 1024;
    private const int MaxPageBytes = 12 * 1024 * 1024;
    private const int MaxEntries = 2 * ProjectBundle.MaxSelectedPageLayouts + 1;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal sealed record Prepared(PageSourceArchiveManifest Manifest, IReadOnlyList<PreparedArchivePage> Pages, string? OriginalMets);

    public static async Task<Prepared> Read(FileStream source, string archiveSha256, string imageDirectory,
        ICaptureDisplayService display, CancellationToken cancellationToken)
    {
        int entryCount = ReadEntryCount(source);
        using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: Utf8);
        if (archive.Entries.Count != entryCount) throw InvalidArchive();
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        var portableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long extractedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            int fileType = (entry.ExternalAttributes >> 16) & 0xf000;
            if (fileType is not (0 or 0x8000) || entry.FullName.Length is 0 or > 260 || entry.FullName.Any(char.IsControl)
                || !portableNames.Add(entry.FullName.Normalize()) || !entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException("ZIP members must be regular, distinct files with unambiguous names.");
            if (entry.Length <= 0 || entry.Length > MaxArchiveBytes || (extractedBytes += entry.Length) > MaxArchiveBytes)
                throw new InvalidDataException("The archive contents must fit within 64 MiB after extraction.");
        }

        bool stock = entries.TryGetValue("METS.xml", out var mets);
        string? originalMets = null, metsSha256 = null;
        IReadOnlyList<(string? ImageMember, string PageMember)> ordered;
        if (stock)
        {
            if (entries.Keys.Any(name => !BareName(name) || !(name == "METS.xml" || IsXml(name) || ProjectBundle.PortableSourceName(name))))
                throw new InvalidDataException("An eScriptorium PAGE export must contain flat image and PAGE filenames plus METS.xml.");
            byte[] bytes = await ReadText(mets!, MaxMetsBytes, cancellationToken);
            originalMets = Utf8.GetString(bytes);
            metsSha256 = Digest(bytes);
            ordered = PageSourceMets.ReadOrder(WithoutBom(originalMets)).Select(pair => ((string?)pair.ImageMember, pair.PageMember)).ToArray();
        }
        else
        {
            if (entries.Keys.Any(name => !IsNativeSource(name) && !IsNativePage(name)))
                throw new InvalidDataException("Choose a PAGE-and-images ZIP with images/ and numbered page/ entries, or a flat eScriptorium PAGE export with images.");
            var pageNames = entries.Keys.Where(IsNativePage).Order(StringComparer.Ordinal).ToArray();
            if (pageNames.Where((name, index) => name != FormattableString.Invariant($"page/{index + 1:000}.page.xml")).Any())
                throw new InvalidDataException("Number the PAGE entries consecutively from page/001.page.xml.");
            ordered = pageNames.Select(name => ((string?)null, name)).ToArray();
        }

        if (ordered.Count is < 1 or > ProjectBundle.MaxSelectedPageLayouts
            || entries.Count != ordered.Count * 2 + (stock ? 1 : 0))
            throw new InvalidDataException("Supply one image and one PAGE XML for each of 1 to 12 pages.");

        var used = new HashSet<string>(StringComparer.Ordinal);
        if (stock) used.Add("METS.xml");
        long pageBytes = 0;
        var members = new List<PageSourceArchiveMember>();
        var pages = new List<PreparedArchivePage>();
        foreach (var (declaredImage, pageName) in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!entries.TryGetValue(pageName, out var document) || !IsXml(pageName) || !used.Add(pageName))
                throw new InvalidDataException("Every page must reference a distinct PAGE XML member in the ZIP.");
            if ((pageBytes += document.Length) > MaxPageBytes)
                throw new InvalidDataException("The PAGE XML files together exceed 12 MiB.");

            byte[] bytes = await ReadText(document, TeiXml.MaxAttachmentBytes, cancellationToken);
            string xml = WithoutBom(Utf8.GetString(bytes));
            var captureId = new EntityId(EntityKind.Capture, $"zip-{Guid.NewGuid():N}");
            PageXml.PageImportResult layout;
            try
            {
                layout = PageXml.Import(xml, captureId, new Checksum { Algorithm = "unavailable", Digest = "pending" }, bindSingleImage: true);
            }
            catch (InvalidDataException error) { throw InvalidPage(pageName, error); }
            string? filename = layout.ImageFilename;
            if (filename is null || !BareName(filename) || !ProjectBundle.PortableSourceName(filename))
                throw new InvalidDataException($"{pageName}: PAGE must name a local JPEG or PNG by its exact basename.");
            string imageName = stock ? filename : "images/" + filename;
            if (stock && declaredImage != imageName)
                throw new InvalidDataException($"{pageName}: METS and PAGE name different images.");
            if (!entries.TryGetValue(imageName, out var image) || !used.Add(imageName))
                throw new InvalidDataException($"{pageName}: the named image {filename} is missing or already paired to another page.");
            if (image.Length > CaptureDisplayService.MaxEncodedBytes)
                throw new InvalidDataException($"{filename}: choose a JPEG or PNG up to 16 MiB.");

            int number = pages.Count + 1;
            string extension = Path.GetExtension(filename).ToLowerInvariant();
            string path = Path.Combine(imageDirectory, FormattableString.Invariant($"image-{number:000}{extension}"));
            await using (var target = OpenPrivateFile(path))
                await CopyMember(image, target, cancellationToken);
            Checksum checksum;
            string observedExtension;
            try { (checksum, observedExtension) = await display.ValidateUploadAsync(path, cancellationToken); }
            catch (LeviathanException error) when (error.Error.Code is ErrorCode.RejectedArchive or ErrorCode.StageContractViolation)
            {
                throw new InvalidDataException($"{filename}: {error.Error.Message}", error);
            }
            if (observedExtension != (extension == ".jpeg" ? ".jpg" : extension))
                throw new InvalidDataException($"{filename}: the image format differs from its filename.");
            var (width, height) = ImageDecoder.Dimensions(path);
            try { InterchangeService.ValidatePositionedPage(layout, filename, width, height); }
            catch (InvalidDataException error) { throw InvalidPage(pageName, error); }

            members.Add(new(number, filename, imageName, pageName, width, height, layout.Regions.Count, layout.Lines.Count,
                checksum.Digest, Digest(bytes), Digest(Utf8.GetBytes(xml))));
            pages.Add(new(new NativeCapture
            {
                Id = captureId, Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = checksum },
                ImageLocation = path, WidthPx = width, HeightPx = height,
            }, layout, xml));
        }
        if (used.Count != entries.Count) throw new InvalidDataException("Every archive member needs one matching page or image.");
        return new(new(archiveSha256, stock ? "escriptorium-page" : "leviathan-page", metsSha256, members), pages, originalMets);
    }

    private static bool IsNativeSource(string name) => name.StartsWith("images/", StringComparison.Ordinal)
        && BareName(name[7..]) && ProjectBundle.PortableSourceName(name[7..]);

    private static bool IsNativePage(string name) => name.StartsWith("page/", StringComparison.Ordinal)
        && BareName(name[5..]) && name.EndsWith(".page.xml", StringComparison.Ordinal);

    private static bool IsXml(string name) => name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

    private static bool BareName(string name) => name.Length is > 0 and <= 255 && name is not ("." or "..")
        && name.IndexOfAny(['/', '\\', ':']) == -1 && !name.Any(char.IsControl);

    // Bound the central directory before ZipArchive enumerates or allocates entries.
    private static int ReadEntryCount(Stream source)
    {
        int length = (int)Math.Min(source.Length, 65557);
        var tail = new byte[length];
        source.Position = source.Length - length;
        source.ReadExactly(tail);
        for (int offset = length - 22; offset >= 0; offset--)
        {
            var record = tail.AsSpan(offset);
            if (BinaryPrimitives.ReadUInt32LittleEndian(record) != 0x06054b50
                || BinaryPrimitives.ReadUInt16LittleEndian(record[20..]) != record.Length - 22) continue;
            int count = BinaryPrimitives.ReadUInt16LittleEndian(record[10..]);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
            uint start = BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(record[4..]) != 0
                || BinaryPrimitives.ReadUInt16LittleEndian(record[8..]) != count
                || count is < 2 or > MaxEntries || size > MaxMetsBytes || (long)start + size != source.Length - length + offset)
                throw InvalidArchive();
            source.Position = 0;
            return count;
        }
        throw InvalidArchive();
    }

    private static async Task<byte[]> ReadText(ZipArchiveEntry entry, long maxBytes, CancellationToken cancellationToken)
    {
        if (entry.Length > maxBytes) throw new InvalidDataException($"{entry.FullName}: this XML member exceeds its size limit.");
        using var content = new MemoryStream((int)entry.Length);
        await CopyMember(entry, content, cancellationToken);
        return content.ToArray();
    }

    private static async Task CopyMember(ZipArchiveEntry entry, Stream destination, CancellationToken cancellationToken)
    {
        using var input = entry.Open();
        var checksum = new Crc32();
        var buffer = new byte[64 * 1024];
        long remaining = entry.Length;
        while (remaining > 0)
        {
            int count = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(remaining, buffer.Length)), cancellationToken);
            if (count == 0) throw InvalidArchive();
            checksum.Update(new ArraySegment<byte>(buffer, 0, count));
            await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            remaining -= count;
        }
        if (await input.ReadAsync(buffer.AsMemory(0, 1), cancellationToken) != 0 || (uint)checksum.Value != entry.Crc32)
            throw new InvalidDataException($"The ZIP member {entry.FullName} has invalid data or a checksum mismatch.");
    }

    private static FileStream OpenPrivateFile(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(path, options);
    }

    private static string WithoutBom(string text) => text.StartsWith('\ufeff') ? text[1..] : text;
    private static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static InvalidDataException InvalidArchive() => new("Use a complete, single-volume ZIP with at most 12 PAGE and image pairs.");
    private static InvalidDataException InvalidPage(string name, InvalidDataException error) => new($"{name}: {error.Message}", error);
}
