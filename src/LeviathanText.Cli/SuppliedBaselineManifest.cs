using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Cli;

/// <summary>Binds explicitly authored PAGE baselines to one exact image and layout.</summary>
internal sealed class SuppliedBaselineManifest
{
    public const string Option = "--rectify-supplied-baselines";
    public const string RetryOption = "--guarded-baseline-retry";
    public const string Recipe = "supplied-baseline-rectification-v1";
    public const string RetryRecipe = "guarded-baseline-retry-v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private readonly Document _document;

    private SuppliedBaselineManifest(Document document, string sha256, bool guardedRetry = false)
    {
        _document = document;
        Sha256 = sha256;
        GuardedRetry = guardedRetry;
    }

    public string Sha256 { get; }
    public string AuthoredBy => _document.AuthoredBy;
    public string? GeneratedBy => _document.GeneratedBy;
    public bool GuardedRetry { get; }

    internal sealed record ReviewedLine(string SourceLineId, SuppliedBaselineCropper.Rectification? Warp, string? RetryReason);

    internal static int WriteFromPage(string[] args)
    {
        const string usage = "Use image supplied-baseline-manifest <reviewed.page.xml> <new.json> " +
            "--authored-by <name> (--line <original-PAGE-id> ... | --reviewed-page) [--image <photo>], or replace " +
            "--authored-by with --generated-by and --reviewed-page with --all-lines for machine geometry.";
        if (args is not [var input, var output, ..] ||
            !string.Equals(Path.GetExtension(input), ".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(usage);

        string? author = null;
        string? generatedBy = null;
        bool allGeneratedLines = false;
        string? image = null;
        bool wholePage = false;
        var requested = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 2; i < args.Length; i++)
        {
            string ReadValue()
            {
                if (++i == args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException(usage);
                return args[i];
            }

            switch (args[i])
            {
                case "--generated-by" when generatedBy is null && author is null: generatedBy = ReadValue(); break;
                case "--all-lines" when !allGeneratedLines: allGeneratedLines = true; break;
                case "--authored-by" when author is null && generatedBy is null: author = ReadValue(); break;
                case "--image" when image is null: image = ReadValue(); break;
                case "--reviewed-page" when !wholePage: wholePage = true; break;
                case "--line":
                    if (!requested.Add(ReadValue()))
                        throw new ArgumentException("A reviewed PAGE line ID may be supplied only once.");
                    break;
                default: throw new ArgumentException(usage);
            }
        }
        if ((author is null && generatedBy is null) ||
            (generatedBy is not null && wholePage) || (author is not null && allGeneratedLines) ||
            (wholePage || allGeneratedLines) == (requested.Count > 0))
            throw new ArgumentException(usage);

        wholePage |= allGeneratedLines;
        string destination = Path.GetFullPath(output);
        if (Path.Exists(destination) || new FileInfo(destination).LinkTarget is not null)
            throw new IOException("The reviewed baseline manifest already exists. Choose a new path.");
        var (content, pageSha256) = NeonOpticalArchive.ReadLayout(input);
        if (LegacyFormats.Detect(content) != LegacyFormat.Page)
            throw new ArgumentException("A reviewed baseline manifest requires PAGE XML.");
        var page = PageXml.Import(content, new EntityId(EntityKind.Capture, "xml"),
            new Checksum { Algorithm = "unavailable", Digest = "pending" });
        image ??= page.ImageFilename;
        if (string.IsNullOrWhiteSpace(image))
            throw new ArgumentException("The PAGE document does not name an image. Supply --image <photo>.");
        if (!Path.IsPathRooted(image))
            image = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input))!, image);
        using var decoded = ImageDecoder.Decode(image);
        int width = decoded.Bitmap.Width, height = decoded.Bitmap.Height;

        var rows = page.Lines.Select(line => (Line: line, SourceId: page.SourceIds[line.Id]))
            .Where(entry => wholePage || requested.Contains(entry.SourceId))
            .Select(entry => new Row
            {
                SourceLineId = entry.SourceId,
                Polygon = entry.Line.Polygon.Select(point => new[] { point.X, point.Y }).ToArray(),
                AuthoredBaseline = entry.Line.Baseline.Select(point => new[] { point.X, point.Y }).ToArray(),
            }).ToArray();
        if (rows.Length == 0 || (!wholePage && rows.Length != requested.Count))
            throw new InvalidDataException("Every declared line must match an original PAGE line ID.");

        var document = new Document
        {
            SchemaVersion = 1,
            ImageSha256 = decoded.SourceChecksum.Digest,
            PageSha256 = pageSha256,
            ImageWidth = width,
            ImageHeight = height,
            AuthoredBy = author ?? generatedBy!,
            GeneratedBy = generatedBy,
            Lines = rows,
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, new JsonSerializerOptions(JsonOptions) { WriteIndented = true });
        var manifest = new SuppliedBaselineManifest(document, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        _ = manifest.Bind(content, pageSha256, decoded.SourceChecksum, width, height, page, page.Lines);

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string staging = destination + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write))
                stream.Write(bytes);
            File.Move(staging, destination);
        }
        finally { File.Delete(staging); }
        Console.WriteLine($"Wrote {(generatedBy is null ? "authored" : "machine-generated")} baseline geometry for {rows.Length} PAGE line(s).");
        return 0;
    }

    public static SuppliedBaselineManifest? ReadOption(string[] args)
    {
        int index = Array.IndexOf(args, Option);
        int retryIndex = Array.IndexOf(args, RetryOption);
        if (retryIndex >= 0 && (retryIndex < 4 || index < 0 || Array.LastIndexOf(args, RetryOption) != retryIndex))
            throw new ArgumentException($"Supply {RetryOption} once with {Option}.");
        if (index < 0)
            return null;
        string path = RequiredValue(args, Option);
        if (args is not ["image", "ocr", var layout, _, ..] ||
            !string.Equals(Path.GetExtension(layout), ".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"{Option} requires image ocr with PAGE XML.");
        if (args.Contains("--model") || args.Contains("--neon-capture") || args.Contains("--neon-usage") ||
            args.Contains(LocalSlopeManifest.Option))
            throw new ArgumentException($"{Option} requires local recognition and its own crop geometry.");
        _ = RequiredValue(args, "--package");
        if (RequiredValue(args, "--format") != "json")
            throw new ArgumentException($"{Option} requires --format json for optical provenance.");
        if (args.Contains("--linetype") && RequiredValue(args, "--linetype") is not ("auto" or "bbox"))
            throw new ArgumentException($"{Option} requires polygon crops.");

        byte[] bytes = File.ReadAllBytes(path);
        Document document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(bytes, JsonOptions)
                ?? throw new InvalidDataException("Reviewed baseline manifest must be a JSON object.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid reviewed baseline manifest JSON.", ex);
        }
        if (document.SchemaVersion != 1 || !IsSha256(document.ImageSha256) || !IsSha256(document.PageSha256) ||
            document.ImageWidth <= 0 || document.ImageHeight <= 0 || string.IsNullOrWhiteSpace(document.AuthoredBy) ||
            document.Lines is not { Length: > 0 })
            throw new InvalidDataException("Reviewed baseline manifest requires version 1, source hashes, frame dimensions, an author and authored lines.");
        if (document.GeneratedBy is not null && (string.IsNullOrWhiteSpace(document.GeneratedBy) || document.GeneratedBy != document.AuthoredBy))
            throw new InvalidDataException("Generated geometry requires consistent generator attribution.");
        return new SuppliedBaselineManifest(document, Convert.ToHexStringLower(SHA256.HashData(bytes)), retryIndex >= 0);
    }

    public IReadOnlyDictionary<EntityId, ReviewedLine> Bind(string alreadyParsedXml, string pageSha256,
        Checksum captureChecksum, int width, int height, PageXml.PageImportResult page,
        IReadOnlyList<NativeLine> selected)
    {
        if (captureChecksum.Algorithm != "sha256" || captureChecksum.Digest != _document.ImageSha256 ||
            pageSha256 != _document.PageSha256 || width != _document.ImageWidth || height != _document.ImageHeight ||
            page.WidthPx != width || page.HeightPx != height)
            throw new InvalidDataException("Reviewed baseline manifest does not match the source image, PAGE XML or frame dimensions.");

        var available = new Dictionary<string, NativeLine>(StringComparer.Ordinal);
        foreach (var line in selected)
        {
            if (!page.SourceIds.TryGetValue(line.Id, out string? sourceId) || !available.TryAdd(sourceId, line))
                throw new InvalidDataException("Baseline rectification requires unique selected PAGE line IDs.");
        }

        // PageXml.Import has already parsed this exact string with DTDs prohibited. Verify that
        // the PAGE adapter kept every vertex from the single explicit Coords and Baseline elements.
        var root = XDocument.Parse(alreadyParsedXml).Root!;
        var ns = root.Name.Namespace;
        var rawLines = root.Element(ns + "Page")!.Elements(ns + "TextRegion").Elements(ns + "TextLine")
            .ToLookup(line => (string?)line.Attribute("id"), StringComparer.Ordinal);
        var regions = page.Regions.ToDictionary(region => region.Id);
        var bound = new Dictionary<EntityId, ReviewedLine>();
        foreach (var row in _document.Lines)
        {
            if (row?.SourceLineId is not { Length: > 0 } id || !available.TryGetValue(id, out var line) ||
                bound.ContainsKey(line.Id) || !Matches(row.Polygon, line.Polygon, 3) ||
                !Matches(row.AuthoredBaseline, line.Baseline, 2))
                throw new InvalidDataException("Each authored baseline requires a unique selected PAGE line with matching polygon and baseline.");

            if (rawLines[id].ToArray() is not [var raw] || !Complete(raw, ns + "Coords", line.Polygon.Count) ||
                !Complete(raw, ns + "Baseline", line.Baseline.Count))
                throw new InvalidDataException($"PAGE line '{id}' must have separate, complete Coords and Baseline elements.");
            var orientation = line.Direction ?? regions[line.RegionId].Direction;
            if (orientation is TextDirection.VerticalTopToBottom or TextDirection.VerticalBottomToTop)
                throw new InvalidDataException($"PAGE line '{id}' must use horizontal writing for baseline rectification.");

            if (line.Polygon.Concat(line.Baseline).Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y) ||
                p.X < 0 || p.X > width || p.Y < 0 || p.Y > height))
                throw new InvalidDataException($"PAGE line '{id}' lies outside the bound source frame.");
            try
            {
                var warp = SuppliedBaselineCropper.TryPlan(width, height, ToPixels(line.Polygon), ToPixels(line.Baseline),
                    GuardedRetry, out var retry);
                string? retryReason = retry switch
                {
                    SuppliedBaselineCropper.RetryReason.SteepSegments => "steep-segments",
                    SuppliedBaselineCropper.RetryReason.OutsideContourEndpoints => "outside-contour-endpoints",
                    _ => null,
                };
                bound.Add(line.Id, new ReviewedLine(id, warp, retryReason));
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"Invalid authored baseline geometry on PAGE line '{id}'.", ex);
            }
        }
        return bound;
    }

    private static string RequiredValue(string[] args, string option)
    {
        int index = Array.IndexOf(args, option);
        if (index < 4 || index == args.Length - 1 || args[index + 1].StartsWith("--", StringComparison.Ordinal) ||
            Array.LastIndexOf(args, option) != index)
            throw new ArgumentException($"Supply one value for {option} with {Option}.");
        return args[index + 1];
    }

    private static bool Matches(double[]?[]? declared, IReadOnlyList<PointD> native, int minimum) =>
        declared is not null && declared.Length == native.Count && native.Count >= minimum &&
        declared.Zip(native).All(pair => pair.First is [var x, var y] && pair.Second == new PointD(x, y));

    private static bool Complete(XElement raw, XName geometry, int pointCount)
    {
        var elements = raw.Elements(geometry).ToArray();
        return elements is [var element] && element.Attribute("points")?.Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == pointCount;
    }

    private static SKPoint[] ToPixels(IReadOnlyList<PointD> points) =>
        points.Select(point => new SKPoint((float)point.X, (float)point.Y)).ToArray();

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private sealed class Document
    {
        public required int SchemaVersion { get; init; }
        public required string ImageSha256 { get; init; }
        public required string PageSha256 { get; init; }
        public required int ImageWidth { get; init; }
        public required int ImageHeight { get; init; }
        public required string AuthoredBy { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? GeneratedBy { get; init; }
        public required Row?[] Lines { get; init; }
    }

    private sealed class Row
    {
        public required string SourceLineId { get; init; }
        public required double[]?[] Polygon { get; init; }
        public required double[]?[] AuthoredBaseline { get; init; }
    }
}
