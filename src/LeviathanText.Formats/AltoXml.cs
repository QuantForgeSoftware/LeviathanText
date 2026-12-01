using System.Globalization;
using System.Xml.Linq;
using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>
/// Bounded ALTO XML adapter (todo Phase 4: ALTO among later format adapters; also a
/// migration path for legacy OCR exports).
///
/// Supported subset: Layout/Page, PrintSpace/TextBlock, TextLine, Shape/Polygon and
/// String@CONTENT. We do not synthesize word segmentation: a line without word boxes is
/// exported as one String carrying the line text (round-trips exactly), and imports
/// concatenate String contents. Unsupported elements are reported, never flattened
/// silently. External entities/DTDs are refused.
/// </summary>
public static class AltoXml
{
    private static readonly XNamespace Alto = "http://www.loc.gov/standards/alto/ns-v4#";

    public sealed record AltoImportResult(
        IReadOnlyList<NativeRegion> Regions,
        IReadOnlyList<NativeLine> Lines,
        IReadOnlyList<TextRevision> Revisions,
        IReadOnlyList<PageXml.ImportIssue> Unsupported)
    {
        /// <summary>Declared page width; zero/missing is treated as unavailable.</summary>
        public int? WidthPx { get; init; }

        /// <summary>Declared page height; zero/missing is treated as unavailable.</summary>
        public int? HeightPx { get; init; }

        /// <summary>Explicit ALTO reading-order groups; element refs are source IDs.</summary>
        public IReadOnlyList<PageXml.ReadingOrderGroup> ReadingOrders { get; init; } = [];
    }

    public static string Export(NativeSurface surface, NativeCapture capture, IReadOnlyList<TextRevision> revisions)
        => Write(surface, capture, revisions, null);

    public static string ExportRecognition(NativeSurface surface, NativeCapture capture, RawRecognitionText recognition)
        => Write(surface, capture, [], recognition);

    private static string Write(NativeSurface surface, NativeCapture capture, IReadOnlyList<TextRevision> revisions, RawRecognitionText? recognition)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(capture);

        var diplomatic = new PositionedDiplomaticText(revisions);

        XElement LineElement(NativeLine line)
        {
            XElement? text = null;
            var reading = recognition is null ? diplomatic.Resolve(line)?.Text : recognition.Lines[line.Id];
            if (reading is not null)
            {
                var first = line.Baseline.Count > 0 ? line.Baseline[0] : new PointD(0, 0);
                text = new XElement(Alto + "String",
                    new XAttribute("ID", line.Id.Suffix + "-s1"),
                    new XAttribute("CONTENT", reading),
                    new XAttribute("HPOS", first.X),
                    new XAttribute("VPOS", first.Y));
            }

            var polygon = new XElement(Alto + "Polygon",
                new XAttribute("POINTS", string.Join(" ", line.Polygon.Select(p => FormattableString.Invariant($"{p.X:R},{p.Y:R}")))));

            var attributes = new List<XAttribute> { new("ID", line.Id.Suffix) };
            if (line.Languages.Count > 0) attributes.Add(new XAttribute("LANG", string.Join(' ', line.Languages)));
            if (DirectionAttribute(line.Direction) is { } lineDirection) attributes.Add(lineDirection);
            if (line.Baseline.Count >= 2)
                attributes.Add(new XAttribute("BASELINE", string.Join(' ', line.Baseline.Select(p => FormattableString.Invariant($"{p.X:R} {p.Y:R}")))));
            return new XElement(Alto + "TextLine", attributes,
                new XElement(Alto + "Shape", polygon),
                text);
        }

        var blocks = surface.Regions.OrderBy(r => r.ReadingOrderIndex).Select(region =>
        {
            var attributes = new List<XAttribute> { new("ID", region.Id.Suffix) };
            if (region.Languages.Count > 0) attributes.Add(new XAttribute("LANG", string.Join(' ', region.Languages)));
            if (DirectionAttribute(region.Direction) is { } regionDirection) attributes.Add(regionDirection);
            var shape = region.Polygon.Count == 0 ? null : new XElement(Alto + "Shape",
                new XElement(Alto + "Polygon", new XAttribute("POINTS",
                    string.Join(' ', region.Polygon.Select(point => FormattableString.Invariant($"{point.X:R},{point.Y:R}"))))));
            return new XElement(Alto + "TextBlock", attributes, shape,
                surface.Lines.Where(l => l.RegionId == region.Id).Select(LineElement));
        });

        var page = new XElement(Alto + "Page",
            new XAttribute("ID", surface.Id.Suffix),
            new XAttribute("WIDTH", capture.WidthPx ?? 0),
            new XAttribute("HEIGHT", capture.HeightPx ?? 0),
            new XElement(Alto + "PrintSpace", blocks));

        var alto = new XElement(Alto + "alto",
            new XAttribute(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance"),
            new XElement(Alto + "Description",
                new XElement(Alto + "MeasurementUnit", "pixel"),
                recognition is null ? null : new XElement(Alto + "Processing", new XAttribute("ID", RawRecognitionText.MetadataId),
                    new XElement(Alto + "processingStepDescription", "Raw line recognition (L0)"),
                    new XElement(Alto + "processingSoftware",
                        new XElement(Alto + "softwareName", recognition.ModelIdentity),
                        new XElement(Alto + "applicationDescription", recognition.Credit)))),
            new XElement(Alto + "Layout", page));

        diplomatic.AddLoss(alto);
        return new XDocument(new XDeclaration("1.0", "UTF-8", null), alto).ToString();
    }

    public static AltoImportResult Import(string xml, EntityId frameEntity, Checksum frameChecksum)
    {
        var doc = XmlImportDocument.Parse(xml, LoadOptions.None);

        var root = doc.Root ?? throw new InvalidDataException("Missing ALTO root.");
        if (root.Name.LocalName != "alto")
            throw new InvalidDataException($"Unexpected root {root.Name.LocalName}; expected ALTO.");
        if (root.Name.Namespace.NamespaceName != Alto.NamespaceName)
            throw new InvalidDataException($"ALTO namespace {root.Name.Namespace} is not the pinned v4 namespace.");

        var description = root.Element(Alto + "Description");
        var processing = description?.Elements(Alto + "Processing")
            .FirstOrDefault(step => (string?)step.Attribute("ID") == RawRecognitionText.MetadataId);
        var ocrAuthor = RawRecognitionText.ModelAuthor((string?)processing?.Element(Alto + "processingSoftware")?.Element(Alto + "softwareName"));
        var measurementUnit = (string?)description?.Element(Alto + "MeasurementUnit");
        if (!string.IsNullOrWhiteSpace(measurementUnit)
            && !string.Equals(measurementUnit, "pixel", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"ALTO measurement unit '{measurementUnit}' is unsupported; coordinates are interpreted as pixels.");
        var sourceImage = description?.Element(Alto + "sourceImageInformation")?.Element(Alto + "fileName");
        if (sourceImage is not null && string.IsNullOrWhiteSpace(sourceImage.Value))
            throw new InvalidDataException("ALTO sourceImageInformation/fileName is present but empty.");

        var unsupported = new List<PageXml.ImportIssue>();
        var regions = new List<NativeRegion>();
        var lines = new List<NativeLine>();
        var revisions = new List<TextRevision>();
        var tagMap = new Dictionary<string, (string? Type, string? Label)>(StringComparer.Ordinal);
        var tagGroups = root.Descendants(Alto + "OtherTag")
            .Where(tag => tag.Attribute("ID") is not null)
            .GroupBy(tag => (string)tag.Attribute("ID")!, StringComparer.Ordinal);
        foreach (var group in tagGroups)
        {
            var definitions = group.Select(tag => (Type: (string?)tag.Attribute("TYPE"),
                Label: (string?)tag.Attribute("LABEL"))).Distinct().Take(2).ToArray();
            if (definitions.Length == 1)
                tagMap.Add(group.Key, definitions[0]);
            else
                unsupported.Add(new PageXml.ImportIssue("OtherTag",
                    $"Conflicting optional tag definitions for ID '{group.Key}' were omitted."));
        }
        var pages = root.Descendants(Alto + "Page").Take(2).ToArray();
        if (pages.Length > 1)
            throw new InvalidDataException("ALTO import takes one page and one capture; supply a single-page ALTO document with its matching image.");
        var page = pages.FirstOrDefault();
        var pageMetadata = MetadataOf(page ?? root, tagMap);
        if (page is not null) ReportUnsupportedDirection(page, (string?)page.Attribute("ID") ?? "page", unsupported);
        var readingOrders = ParseReadingOrders(root);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        int regionOrder = 0;

        foreach (var block in root.Descendants(Alto + "TextBlock"))
        {
            var blockId = UniqueId(seenIds,
                ExternalIds.Sanitize((string?)block.Attribute("ID") ?? $"altoregion{regionOrder}"), "TextBlock");
            var blockMetadata = pageMetadata.Merge(MetadataOf(block, tagMap));
            ReportUnsupportedDirection(block, blockId, unsupported);
            regions.Add(new NativeRegion
            {
                Id = new EntityId(EntityKind.Region, blockId),
                FrameRef = frameEntity,
                Polygon = ReadRegionGeometry(block, blockId, unsupported),
                LayoutSource = LayoutSource.Imported,
                ReadingOrderIndex = regionOrder,
                Languages = blockMetadata.Languages,
                Tags = blockMetadata.Tags,
                Split = blockMetadata.Split,
                Direction = blockMetadata.Direction,
            });
            regionOrder++;

            foreach (var line in block.Elements(Alto + "TextLine"))
            {
                var lineId = UniqueId(seenIds,
                    ExternalIds.Sanitize((string?)line.Attribute("ID") ?? $"altoline{lines.Count}"), "TextLine");
                var lineMetadata = blockMetadata.Merge(MetadataOf(line, tagMap));
                ReportUnsupportedDirection(line, lineId, unsupported);
                var polygon = ParseGeometry(line);
                var text = string.Concat(line.Elements()
                    .Where(element => element.Name == Alto + "String" || element.Name == Alto + "SP")
                    .Select(element => element.Name == Alto + "SP" ? " " : (string?)element.Attribute("CONTENT") ?? ""));

                var lineEntityId = new EntityId(EntityKind.Line, lineId);
                TextRevision? revision = null;
                if (text.Length > 0 || (ocrAuthor is not null && line.Elements(Alto + "String").Attributes("CONTENT").Any()))
                {
                    revision = new TextRevision
                    {
                        Id = new EntityId(EntityKind.TranscriptionRevision, ExternalIds.Sanitize($"alto-{lineId}")),
                        ScopeId = lineEntityId,
                        Layer = ocrAuthor is null ? TextLayer.L1Diplomatic : TextLayer.L0RawRecognition,
                        Author = ocrAuthor ?? new AgentRef { Id = "alto-import", IsModel = false },
                        CreatedAt = DateTimeOffset.UtcNow,
                        Text = text,
                    };
                    revisions.Add(revision);
                }

                lines.Add(new NativeLine
                {
                    Id = lineEntityId,
                    RegionId = new EntityId(EntityKind.Region, blockId),
                    FrameRef = frameEntity,
                    Polygon = polygon,
                    Baseline = ParseBaseline((string?)line.Attribute("BASELINE")) is { Count: >= 2 } baseline
                        ? baseline
                        : polygon.Count >= 2 ? [polygon[^1], polygon[^2]] : [],
                    DiplomaticRevisionId = ocrAuthor is null ? revision?.Id : null,
                    Languages = lineMetadata.Languages,
                    Tags = lineMetadata.Tags,
                    Split = lineMetadata.Split,
                    Direction = lineMetadata.Direction,
                });

                foreach (var child in line.Elements())
                    if (child.Name == Alto + "SP")
                        unsupported.Add(new PageXml.ImportIssue("SP",
                            "Explicit SP was mapped to one U+0020 space; its geometry and attributes were omitted."));
                    else if (child.Name != Alto + "Shape" && child.Name != Alto + "String")
                        unsupported.Add(new PageXml.ImportIssue(child.Name.LocalName,
                            "ALTO element outside the bounded subset (word/hyphenation/attributes not mapped)"));
            }
        }

        return new AltoImportResult(regions, lines, revisions, unsupported)
        {
            WidthPx = PositiveInt((string?)page?.Attribute("WIDTH")),
            HeightPx = PositiveInt((string?)page?.Attribute("HEIGHT")),
            ReadingOrders = readingOrders,
        };
    }

    private sealed record Metadata(IReadOnlyList<string> Languages,
        IReadOnlyDictionary<string, IReadOnlyList<string>> Tags, string? Split,
        TextDirection? Direction)
    {
        public Metadata Merge(Metadata other) => new(
            Languages.Concat(other.Languages).Distinct(StringComparer.Ordinal).ToArray(),
            Tags.Concat(other.Tags).GroupBy(p => p.Key)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.SelectMany(p => p.Value).Distinct(StringComparer.Ordinal).ToArray()),
            other.Split ?? Split,
            other.Direction ?? Direction);
    }

    private static Metadata MetadataOf(XElement element,
        IReadOnlyDictionary<string, (string? Type, string? Label)> tagMap)
    {
        var languages = ((string?)element.Attribute("LANG") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var tags = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string? split = null;
        foreach (var id in ((string?)element.Attribute("TAGREFS") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!tagMap.TryGetValue(id, out var tag)) continue;
            if (tag.Type == "language") { if (!string.IsNullOrWhiteSpace(tag.Label)) languages.Add(tag.Label); continue; }
            if (tag.Type == "split") { split = tag.Label; continue; }
            var key = tag.Type ?? "tag";
            if (!string.IsNullOrWhiteSpace(tag.Label))
            {
                if (!tags.TryGetValue(key, out var list)) tags[key] = list = [];
                list.Add(tag.Label);
            }
        }
        return new Metadata(languages.Distinct(StringComparer.Ordinal).ToArray(),
            tags.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value.ToArray()), split,
            ParseDirection((string?)element.Attribute("BASEDIRECTION")));
    }

    private static string UniqueId(HashSet<string> seen, string id, string element)
    {
        if (!seen.Add(id))
            throw new InvalidDataException($"Duplicate {element} ID '{id}' is not allowed.");
        return id;
    }

    private static IReadOnlyList<PageXml.ReadingOrderGroup> ParseReadingOrders(XElement root)
    {
        var groups = new List<PageXml.ReadingOrderGroup>();
        foreach (var readingOrder in root.Elements(Alto + "ReadingOrder"))
        {
            foreach (var child in readingOrder.Elements())
            {
                if (child.Name == Alto + "OrderedGroup")
                    AddGroup(child, isTotal: true);
                else if (child.Name == Alto + "UnorderedGroup")
                    foreach (var ordered in child.Elements(Alto + "OrderedGroup"))
                        AddGroup(ordered, isTotal: false);
            }
        }
        return groups;

        void AddGroup(XElement group, bool isTotal)
        {
            var refs = group.Descendants()
                .Where(element => element.Name == Alto + "ElementRef" || element.Name == Alto + "RegionRef")
                .Select(element => ExternalIds.Sanitize(
                    (string?)element.Attribute("REF") ?? (string?)element.Attribute("ref") ?? ""))
                .Where(id => id.Length > 0)
                .ToArray();
            groups.Add(new PageXml.ReadingOrderGroup(
                ExternalIds.Sanitize((string?)group.Attribute("ID") ?? $"ro{groups.Count}"),
                (string?)group.Attribute("TAGREFS"),
                isTotal,
                refs));
        }
    }

    private static void ReportUnsupportedDirection(XElement element, string id, List<PageXml.ImportIssue> unsupported)
    {
        if (element.Attribute("BASEDIRECTION") is { } direction && ParseDirection(direction.Value) is null)
            unsupported.Add(new PageXml.ImportIssue("BASEDIRECTION",
                $"Unsupported BASEDIRECTION on {element.Name.LocalName} '{id}' was omitted."));
    }

    private static TextDirection? ParseDirection(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "ltr" => TextDirection.Ltr,
        "rtl" => TextDirection.Rtl,
        "ttb" => TextDirection.VerticalTopToBottom,
        "btt" => TextDirection.VerticalBottomToTop,
        _ => null,
    };

    private static XAttribute? DirectionAttribute(TextDirection? direction) => direction switch
    {
        TextDirection.Ltr => new XAttribute("BASEDIRECTION", "ltr"),
        TextDirection.Rtl => new XAttribute("BASEDIRECTION", "rtl"),
        TextDirection.VerticalTopToBottom => new XAttribute("BASEDIRECTION", "ttb"),
        TextDirection.VerticalBottomToTop => new XAttribute("BASEDIRECTION", "btt"),
        _ => null,
    };

    private static int? PositiveInt(string? value)
    {
        if (value is null) return null;
        if (!int.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
            throw new InvalidDataException($"Declared page dimension '{value}' is not a non-negative integer.");
        return parsed > 0 ? parsed : null;
    }

    private static List<PointD> ParseBaseline(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        var numbers = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<PointD>();
        for (int i = 0; i + 1 < numbers.Length; i += 2)
            if (double.TryParse(numbers[i], System.Globalization.CultureInfo.InvariantCulture, out var x)
                && double.TryParse(numbers[i + 1], System.Globalization.CultureInfo.InvariantCulture, out var y))
                result.Add(new PointD(x, y));
        return result;
    }

    private static PointD[] ReadRegionGeometry(XElement block, string id, List<PageXml.ImportIssue> unsupported)
    {
        var shapes = block.Elements(Alto + "Shape").ToArray();
        if (shapes.Length == 0 && !RegionRectangleAttributes.Any(name => block.Attribute(name) is not null))
            return [];

        PointD[]? points = null;
        if (shapes.Length == 0)
            points = ReadRegionRectangle(block);
        else if (shapes.Length == 1 && shapes[0].Elements().Take(2).ToArray() is [var geometry])
        {
            if (geometry.Name == Alto + "Polygon")
                points = ReadRegionPolygon((string?)geometry.Attribute("POINTS"));
            else if (geometry.Name == Alto + "Rect")
                points = ReadRegionRectangle(geometry);
        }

        if (points is not null) return points;
        unsupported.Add(new PageXml.ImportIssue("TextBlock-geometry",
            $"Malformed or unsupported geometry on TextBlock '{id}' was omitted."));
        return [];
    }

    private static readonly string[] RegionRectangleAttributes = ["HPOS", "VPOS", "WIDTH", "HEIGHT"];

    private static PointD[]? ReadRegionRectangle(XElement element)
    {
        if (!TryFinite((string?)element.Attribute("HPOS"), out var left)
            || !TryFinite((string?)element.Attribute("VPOS"), out var top)
            || !TryFinite((string?)element.Attribute("WIDTH"), out var width)
            || !TryFinite((string?)element.Attribute("HEIGHT"), out var height)
            || width <= 0 || height <= 0)
            return null;

        var right = left + width;
        var bottom = top + height;
        if (!double.IsFinite(right) || !double.IsFinite(bottom) || right <= left || bottom <= top)
            return null;
        return [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];
    }

    private static PointD[]? ReadRegionPolygon(string? value)
    {
        if (value is null) return null;
        var tokens = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 3) return null;
        var points = new PointD[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            var pair = tokens[i].Split(',');
            if (pair.Length != 2 || !TryFinite(pair[0], out var x) || !TryFinite(pair[1], out var y))
                return null;
            points[i] = new PointD(x, y);
        }
        return points;
    }

    private static bool TryFinite(string? value, out double number) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

    private static List<PointD> ParseGeometry(XElement line)
    {
        var shape = line.Element(Alto + "Shape");
        var polygon = ParsePolygon((string?)shape?.Element(Alto + "Polygon")?.Attribute("POINTS"));
        if (polygon.Count >= 2) return polygon;

        var rect = shape?.Element(Alto + "Rect");
        if (rect is not null)
        {
            var fromRect = ParseRect(rect);
            if (fromRect.Count == 4) return fromRect;
        }
        var fromLine = ParseRect(line);
        return fromLine.Count == 4 ? fromLine : [];
    }

    private static List<PointD> ParseRect(XElement element)
    {
        static double? Number(XElement e, string name) =>
            double.TryParse((string?)e.Attribute(name), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;
        var left = Number(element, "HPOS");
        var top = Number(element, "VPOS");
        var width = Number(element, "WIDTH");
        var height = Number(element, "HEIGHT");
        if (left is null || top is null || width is null || height is null || width <= 0 || height <= 0)
            return [];
        return
        [
            new PointD(left.Value, top.Value),
            new PointD(left.Value + width.Value, top.Value),
            new PointD(left.Value + width.Value, top.Value + height.Value),
            new PointD(left.Value, top.Value + height.Value),
        ];
    }

    private static List<PointD> ParsePolygon(string? points)
    {
        if (string.IsNullOrWhiteSpace(points)) return [];
        var result = new List<PointD>();
        foreach (var pair in points.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split(',');
            if (parts.Length != 2) continue;
            if (double.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out var x)
                && double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var y))
                result.Add(new PointD(x, y));
        }
        return result;
    }
}
