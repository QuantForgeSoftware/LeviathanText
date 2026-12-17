using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli;

/// <summary>Explicitly reviewed slope corrections for local NOMIKOS on one checked PAGE input.</summary>
public sealed class LocalSlopeManifest
{
    public const string Option = "--local-slope-manifest";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private readonly Document _document;

    private LocalSlopeManifest(Document document, string sha256)
    {
        _document = document;
        Sha256 = sha256;
    }

    public string Sha256 { get; }

    internal static int WriteFromRecoveredBody(string[] args)
    {
        if (args is not [var layout, var output, "--image", var image])
            throw new ArgumentException("Use image body-slope-manifest <layout.page.xml> <new-slope.json> --image <photo>.");
        var outputPath = Path.GetFullPath(output);
        if (Path.Exists(outputPath) || new FileInfo(outputPath).LinkTarget is not null)
            throw new IOException("The slope manifest output already exists. Choose a new path.");

        var (content, layoutSha256) = NeonOpticalArchive.ReadLayout(layout);
        if (LegacyFormats.Detect(content) != LegacyFormat.Page)
            throw new ArgumentException("A body slope manifest requires PAGE XML.");
        using var decoded = ImageDecoder.Decode(image);
        var page = PageXml.Import(content, new EntityId(EntityKind.Capture, "xml"), decoded.SourceChecksum);
        int width = decoded.Bitmap.Width, height = decoded.Bitmap.Height;
        if (page.Regions.Count != 1 || page.WidthPx != width || page.HeightPx != height)
            throw new InvalidDataException("The PAGE layout must describe one region and match the image frame.");

        var (rectangles, ids) = ReadRectangles(page, width, height);
        var proposals = BodyProfileLineRecovery.ProposeSlopes(decoded.Bitmap, rectangles)
            ?? throw new InvalidDataException("The PAGE lines do not match body recovery on this image at native resolution.");
        if (proposals.Count == 0)
        {
            Console.WriteLine("The recovered lines have no qualifying slope corrections.");
            return 0;
        }
        var manifest = new Document
        {
            SchemaVersion = 1,
            ImageSha256 = decoded.SourceChecksum.Digest,
            PageSha256 = layoutSha256,
            ImageWidth = width,
            ImageHeight = height,
            Lines = proposals.Select(proposal => ToRow(ids[proposal.LineIndex],
                rectangles[proposal.LineIndex], proposal.Correction)).ToArray(),
        };
        string staging = outputPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, manifest, new JsonSerializerOptions(JsonOptions) { WriteIndented = true });
            File.Move(staging, outputPath);
        }
        finally { File.Delete(staging); }
        Console.WriteLine($"Wrote {proposals.Count} local slope corrections.");
        return 0;
    }

    internal static int WriteFromSlopedBody(string[] args)
    {
        bool trimFacingLeaf = false, paperSupportedGrid = false, normalizeContrast = false;
        var remaining = new List<string>();
        foreach (string arg in args)
        {
            if (arg == "--trim-facing-leaf")
            {
                if (trimFacingLeaf) throw new ArgumentException("Duplicate --trim-facing-leaf option.");
                trimFacingLeaf = true;
            }
            else if (arg == "--paper-supported-grid")
            {
                if (paperSupportedGrid) throw new ArgumentException("Duplicate --paper-supported-grid option.");
                paperSupportedGrid = true;
            }
            else if (arg == "--normalize-layout-contrast")
            {
                if (normalizeContrast) throw new ArgumentException("Duplicate --normalize-layout-contrast option.");
                normalizeContrast = true;
            }
            else remaining.Add(arg);
        }
        if (normalizeContrast && !paperSupportedGrid)
            throw new ArgumentException("--normalize-layout-contrast requires --paper-supported-grid.");
        if (remaining is not [var input, var output, "--image", var image])
            throw new ArgumentException("Use image recover-sloped-body <layout.page.xml> <new-directory> --image <photo> [--trim-facing-leaf|--paper-supported-grid [--normalize-layout-contrast]].");
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        if (Path.Exists(directory) || new FileInfo(directory).LinkTarget is not null)
            throw new IOException("The recovered layout directory already exists. Choose a new path.");

        var (content, _) = NeonOpticalArchive.ReadLayout(input);
        if (LegacyFormats.Detect(content) != LegacyFormat.Page)
            throw new ArgumentException("Sloped body recovery requires PAGE XML.");

        using var decoded = ImageDecoder.Decode(image);
        var captureId = new EntityId(EntityKind.Capture, "sloped-body");
        int width = decoded.Bitmap.Width, height = decoded.Bitmap.Height;
        var page = PageXml.Import(content, captureId, decoded.SourceChecksum);
        if (page.Regions.Count != 1 || page.WidthPx != width || page.HeightPx != height)
            throw new InvalidDataException("The PAGE layout must describe one writing region and match the image frame.");
        if (page.Revisions.Count > 0 || page.Unsupported.Any(issue => issue.Severity == PageXml.IssueSeverity.Loss))
            throw new InvalidDataException("Sloped body recovery requires an untranscribed PAGE layout without unsupported elements.");
        if (page.Regions[0].Direction is TextDirection.VerticalTopToBottom or TextDirection.VerticalBottomToTop ||
            page.Lines.Any(line => line.Direction is TextDirection.VerticalTopToBottom or TextDirection.VerticalBottomToTop))
            throw new InvalidDataException("Sloped body recovery requires horizontal writing.");

        var (rectangles, _) = ReadRectangles(page, width, height);
        string decision = "no-supported-sloped-run";
        BodyProfileLineRecovery.SlopedRun? proposal;
        if (paperSupportedGrid)
        {
            using var contrast = normalizeContrast && LayoutContrast.HasSupportedPaperArea(decoded.Bitmap, out _)
                ? LayoutContrast.NormalizePreview(decoded.Bitmap) : null;
            proposal = BodyProfileLineRecovery.ProposePaperSupportedGrid(contrast ?? decoded.Bitmap, rectangles, out decision);
        }
        else
        {
            proposal = BodyProfileLineRecovery.ProposeSlopedRun(decoded.Bitmap, rectangles);
        }
        if (proposal is null || HasOversizedBand(proposal.Lines))
        {
            Console.WriteLine($"No supported sequence of separate sloping body lines was recovered ({decision}); original layout retained.");
            return 0;
        }
        if (trimFacingLeaf)
            proposal = BodyProfileLineRecovery.TrimFacingLeaf(decoded.Bitmap, proposal);

        var capture = new NativeCapture
        {
            Id = captureId,
            ImageLocation = Path.GetFileName(image),
            Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = decoded.SourceChecksum },
            WidthPx = width,
            HeightPx = height,
        };
        var region = page.Regions[0];
        var lines = proposal.Lines.Select((rect, index) => new NativeLine
        {
            Id = new EntityId(EntityKind.Line, $"sloped-line-{index + 1:D3}"),
            RegionId = region.Id,
            FrameRef = captureId,
            Polygon =
            [
                new PointD(rect.Left, rect.Top), new PointD(rect.Right, rect.Top),
                new PointD(rect.Right, rect.Bottom), new PointD(rect.Left, rect.Bottom),
            ],
            Baseline = [new PointD(rect.Left, rect.Bottom), new PointD(rect.Right, rect.Bottom)],
        }).ToArray();
        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "sloped-body"),
            Kind = "codex-page",
            Captures = [capture],
            Regions = [region],
            Lines = lines,
        };

        string staging = directory + $".{Guid.NewGuid():N}.tmp";
        Directory.CreateDirectory(staging);
        try
        {
            string layout = Path.Combine(staging, "layout.page.xml");
            File.WriteAllText(layout, PageXml.Export(surface, capture, []));
            var (_, layoutSha256) = NeonOpticalArchive.ReadLayout(layout);
            var manifest = new Document
            {
                SchemaVersion = 1,
                ImageSha256 = decoded.SourceChecksum.Digest,
                PageSha256 = layoutSha256,
                ImageWidth = width,
                ImageHeight = height,
                Lines = proposal.Lines.Select((rect, index) =>
                    ToRow(lines[index].Id.Suffix, rect, proposal.Correction)).ToArray(),
            };
            using (var stream = new FileStream(Path.Combine(staging, "slopes.json"), FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, manifest, new JsonSerializerOptions(JsonOptions) { WriteIndented = true });
            Directory.Move(staging, directory);
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
        Console.WriteLine($"Wrote a PAGE layout and local slope manifest for {lines.Length} recovered lines.");
        return 0;
    }

    private static bool HasOversizedBand(IReadOnlyList<SKRectI> lines)
    {
        var heights = lines.Select(line => line.Height).Order().ToArray();
        double typical = (heights[(heights.Length - 1) / 2] + heights[heights.Length / 2]) / 2.0;
        return heights[^1] > 1.75 * typical;
    }

    private static (SKRectI[] Rectangles, string[] Ids) ReadRectangles(
        PageXml.PageImportResult page, int width, int height)
    {
        var rectangles = new SKRectI[page.Lines.Count];
        var ids = new string[page.Lines.Count];
        var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < page.Lines.Count; index++)
        {
            var line = page.Lines[index];
            if (!page.SourceIds.TryGetValue(line.Id, out string? id) || !uniqueIds.Add(id) ||
                !TryReadRectangle(line.Polygon, width, height, out var rect))
                throw new InvalidDataException("Body slope estimation requires unique PAGE lines with native-resolution rectangles.");
            rectangles[index] = rect;
            ids[index] = id;
        }
        return (rectangles, ids);
    }

    private static Row ToRow(string id, SKRectI rect, LineSlopeCropper.Correction correction) => new()
    {
        Id = id,
        Bbox = Edges(rect),
        SourceBand = Edges(correction.SourceBand),
        SampleMinX = correction.SampleMinX,
        SampleMaxX = correction.SampleMaxX,
        AnchorX = correction.AnchorX,
        VerticalPixelsPerColumn = correction.VerticalPixelsPerColumn,
    };

    private static int[] Edges(SKRectI rect) => [rect.Left, rect.Top, rect.Right, rect.Bottom];

    private static bool TryReadRectangle(IReadOnlyList<PointD> points, int width, int height, out SKRectI rect)
    {
        rect = default;
        if (points.Count != 4 || points.Distinct().Count() != 4 || points.Any(p =>
            p.X < 0 || p.X > width || p.Y < 0 || p.Y > height ||
            p.X != Math.Truncate(p.X) || p.Y != Math.Truncate(p.Y)))
            return false;
        int left = (int)points.Min(p => p.X), right = (int)points.Max(p => p.X);
        int top = (int)points.Min(p => p.Y), bottom = (int)points.Max(p => p.Y);
        if (right <= left || bottom <= top || points.Any(p => (p.X != left && p.X != right) || (p.Y != top && p.Y != bottom)))
            return false;
        rect = new(left, top, right, bottom);
        return true;
    }

    public static LocalSlopeManifest? ReadOption(string[] args)
    {
        var index = Array.IndexOf(args, Option);
        if (index < 0)
            return null;
        if (index < 4 || index == args.Length - 1 || args[index + 1].StartsWith("--", StringComparison.Ordinal) ||
            Array.LastIndexOf(args, Option) != index)
            throw new ArgumentException($"Supply one path for {Option}.");
        if (args is not ["image", "ocr", var layout, _, ..] ||
            !string.Equals(Path.GetExtension(layout), ".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"{Option} requires image ocr with PAGE XML.");
        if (Array.IndexOf(args, "--model", 4) >= 0)
            throw new ArgumentException($"{Option} requires an explicit local NOMIKOS --package.");
        int package = Array.IndexOf(args, "--package", 4);
        if (package < 0 || package == args.Length - 1 || args[package + 1].StartsWith("--", StringComparison.Ordinal) ||
            Array.LastIndexOf(args, "--package") != package)
            throw new ArgumentException($"{Option} requires one explicit local NOMIKOS --package.");
        int linetype = Array.IndexOf(args, "--linetype", 4);
        if (linetype >= 0 && (linetype == args.Length - 1 || args[linetype + 1] is not ("auto" or "bbox") ||
            Array.LastIndexOf(args, "--linetype") != linetype))
            throw new ArgumentException($"{Option} requires polygon crops.");

        byte[] contents = File.ReadAllBytes(args[index + 1]);
        Document document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(contents, JsonOptions)
                ?? throw new InvalidDataException("Slope manifest must be a JSON object.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid local slope manifest JSON.", ex);
        }
        if (document.SchemaVersion != 1 || !IsSha256(document.ImageSha256) || !IsSha256(document.PageSha256) ||
            document.ImageWidth <= 0 || document.ImageHeight <= 0 || document.Lines is not { Length: > 0 })
            throw new InvalidDataException("Slope manifest requires schema version 1, image and PAGE hashes, dimensions, and corrections.");
        return new LocalSlopeManifest(document, Convert.ToHexStringLower(SHA256.HashData(contents)));
    }

    public static void RequireNomikos(IOcrLineModel loaded)
    {
        if (loaded is not LineRecognitionPackage { Recognizer: NomikosCalamariRecognizer })
            throw new ArgumentException($"{Option} requires an explicit local NOMIKOS --package.");
    }

    public IReadOnlyDictionary<EntityId, LineSlopeCropper.Correction> Bind(
        string pageSha256, Checksum captureChecksum, int width, int height, IReadOnlyList<NativeLine> selected,
        IReadOnlyDictionary<EntityId, string> pageSourceIds)
    {
        if (captureChecksum.Algorithm != "sha256" || captureChecksum.Digest != _document.ImageSha256 ||
            pageSha256 != _document.PageSha256 || width != _document.ImageWidth || height != _document.ImageHeight)
            throw new InvalidDataException("Slope manifest does not match the source image, PAGE XML or frame dimensions.");

        var available = new Dictionary<string, NativeLine>(StringComparer.Ordinal);
        foreach (var line in selected)
        {
            if (!pageSourceIds.TryGetValue(line.Id, out string? sourceId) || !available.TryAdd(sourceId, line))
                throw new InvalidDataException("Slope manifest requires unique source IDs for the selected PAGE lines.");
        }

        var corrections = new Dictionary<EntityId, LineSlopeCropper.Correction>();
        foreach (var row in _document.Lines)
        {
            if (row?.Id is not { Length: > 0 } id || !available.TryGetValue(id, out var line) ||
                corrections.ContainsKey(line.Id) || row.Bbox is not { Length: 4 } || row.SourceBand is not { Length: 4 } ||
                line.Polygon.Count < 3 || !Matches(row.Bbox, line.Polygon))
                throw new InvalidDataException("Slope manifest correction requires a unique selected PAGE line ID with matching polygon bounds.");

            var band = new SKRectI(row.SourceBand[0], row.SourceBand[1], row.SourceBand[2], row.SourceBand[3]);
            var correction = new LineSlopeCropper.Correction(
                band, row.SampleMinX, row.SampleMaxX, row.AnchorX, row.VerticalPixelsPerColumn);
            var points = line.Polygon.Select(p => new SKPoint((float)p.X, (float)p.Y)).ToArray();
            try
            {
                LineSlopeCropper.Validate(width, height, points, correction);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"Invalid slope correction for PAGE line '{id}'.", ex);
            }
            corrections.Add(line.Id, correction);
        }
        return corrections;
    }

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static bool Matches(int[] bounds, IReadOnlyList<PointD> points) =>
        bounds[0] == Math.Floor(points.Min(p => p.X)) &&
        bounds[1] == Math.Floor(points.Min(p => p.Y)) &&
        bounds[2] == Math.Ceiling(points.Max(p => p.X)) &&
        bounds[3] == Math.Ceiling(points.Max(p => p.Y));

    private sealed class Document
    {
        public required int SchemaVersion { get; init; }
        public required string ImageSha256 { get; init; }
        public required string PageSha256 { get; init; }
        public required int ImageWidth { get; init; }
        public required int ImageHeight { get; init; }
        public required Row?[] Lines { get; init; }
    }

    private sealed class Row
    {
        public required string Id { get; init; }
        public required int[] Bbox { get; init; }
        public required int[] SourceBand { get; init; }
        public required int SampleMinX { get; init; }
        public required int SampleMaxX { get; init; }
        public required double AnchorX { get; init; }
        public required double VerticalPixelsPerColumn { get; init; }
    }
}
