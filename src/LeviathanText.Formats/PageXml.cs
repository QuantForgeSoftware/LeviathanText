using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>
/// Bounded PAGE XML adapter (todo Phase 1: supported PAGE subset for annotation
/// interchange). Supported: Pc/Page, TextRegion (with Coords and optional
/// readingDirection/primaryScript), TextLine (Coords + Baseline + the same optional
/// direction/script attributes), TextEquiv/Unicode text. Unsupported elements are never
/// silently flattened: they are collected into the import report (interchange-and-api.md §1.2).
/// </summary>
public static class PageXml
{
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>Pinned accepted PAGE schema versions (project-plan §3: pin schema versions).</summary>
    private static readonly string[] AcceptedNamespaces =
    [
        "http://schema.primaresearch.org/PAGE/gts/pagecontent/2013-07-15",
        "http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15",
    ];

    public sealed record PageImportResult(
        IReadOnlyList<NativeRegion> Regions,
        IReadOnlyList<NativeLine> Lines,
        IReadOnlyList<TextRevision> Revisions,
        IReadOnlyList<ImportIssue> Unsupported,
        string? ImageFilename)
    {
        /// <summary>Declared page width; zero/missing is treated as unavailable.</summary>
        public int? WidthPx { get; init; }

        /// <summary>Declared page height; zero/missing is treated as unavailable.</summary>
        public int? HeightPx { get; init; }

        /// <summary>Explicit reading-order groups, including partial groups under an unordered parent.</summary>
        public IReadOnlyList<ReadingOrderGroup> ReadingOrders { get; init; } = [];

        /// <summary>Source XML IDs before native sanitization.</summary>
        public IReadOnlyDictionary<EntityId, string> SourceIds { get; init; } = new Dictionary<EntityId, string>();
    }

    /// <summary>A source reading-order group, with region references in declared order.</summary>
    public sealed record ReadingOrderGroup(
        string Id,
        string? Caption,
        bool IsTotal,
        IReadOnlyList<string> RegionRefs);

    public enum IssueSeverity { Loss, Note }

    public sealed record ImportIssue(string Element, string Description, IssueSeverity Severity = IssueSeverity.Loss);

    public static PageImportResult Import(string xml, EntityId frameEntity, Checksum frameChecksum)
    {
        // A whitespace-only Unicode element can be an explicit reading.
        var doc = XmlImportDocument.Parse(xml, LoadOptions.PreserveWhitespace);
        var unsupported = new List<ImportIssue>();

        var pcGts = doc.Root ?? throw new InvalidDataException("Missing root element.");
        if (pcGts.Name.LocalName != "PcGts") throw new InvalidDataException($"Unexpected root {pcGts.Name}; expected PAGE PcGts.");
        if (!AcceptedNamespaces.Contains(pcGts.Name.Namespace.NamespaceName))
            throw new InvalidDataException($"PAGE namespace {pcGts.Name.Namespace} is not in the accepted, pinned set.");
        var Pc = pcGts.Name.Namespace;
        var ocrMetadata = pcGts.Element(Pc + "Metadata")?.Elements(Pc + "MetadataItem")
            .FirstOrDefault(item => (string?)item.Attribute("name") == RawRecognitionText.MetadataId);
        var ocrAuthor = RawRecognitionText.ModelAuthor((string?)ocrMetadata?.Attribute("value"));

        var page = pcGts.Element(Pc + "Page") ?? throw new InvalidDataException("Missing Page element.");

        var regions = new List<NativeRegion>();
        var lines = new List<NativeLine>();
        var revisions = new List<TextRevision>();
        var frame = new CoordinateFrame { ImageRef = frameEntity, ImageChecksum = frameChecksum };
        var pageMetadata = MetadataOf(page);
        int regionOrder = 0;

        // Consume Page/ReadingOrder (RegionRefIndexed) when present — real reading order, not a loss.
        var declaredOrder = page.Elements(Pc + "ReadingOrder")
            .SelectMany(ro => ro.Descendants(Pc + "RegionRefIndexed"))
            .GroupBy(rr => (string?)rr.Attribute("regionRef"))
            .ToDictionary(g => g.Key ?? "", g => (int?)g.First().Attribute("index"));
        var readingOrders = ParseReadingOrders(page, Pc);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var sourceIds = new Dictionary<EntityId, string>();

        foreach (var region in page.Elements(Pc + "TextRegion"))
        {
            var sourceRegionId = RequireId(region, "TextRegion");
            var regionId = UniqueId(seenIds, ExternalIds.Sanitize(sourceRegionId), "TextRegion");
            var regionEntityId = new EntityId(EntityKind.Region, regionId);
            sourceIds.Add(regionEntityId, sourceRegionId);
            var customIndex = TryParseCustomIndex(region);
            var regionMetadata = pageMetadata.Merge(MetadataOf(region));
            var poly = ParsePoints(region.Element(Pc + "Coords")?.Attribute("points")?.Value);
            regions.Add(new NativeRegion
            {
                Id = regionEntityId,
                FrameRef = frameEntity,
                Polygon = poly,
                LayoutSource = LayoutSource.Imported,
                ReadingOrderIndex = declaredOrder.GetValueOrDefault(sourceRegionId) ?? customIndex ?? regionOrder,
                Direction = ReadDirection(region, regionId, unsupported),
                Script = ReadScript(region),
                Languages = regionMetadata.Languages,
                Tags = regionMetadata.Tags,
                Split = regionMetadata.Split,
            });
            regionOrder++;

            foreach (var issue in UnsupportedChildren(region, ["Coords", "TextLine", "TextEquiv"]))
                unsupported.Add(issue);
            if (region.Element(Pc + "TextEquiv") is not null)
                unsupported.Add(new ImportIssue("region-TextEquiv",
                    "region-level default text is recognized but not mapped: per-line diplomatic labels are authoritative",
                    IssueSeverity.Note));

            foreach (var line in region.Elements(Pc + "TextLine"))
            {
                var sourceLineId = RequireId(line, "TextLine");
                var lineId = UniqueId(seenIds, ExternalIds.Sanitize(sourceLineId), "TextLine");
                var lineMetadata = regionMetadata.Merge(MetadataOf(line));
                var baseline = ParsePoints(line.Element(Pc + "Baseline")?.Attribute("points")?.Value);
                var linePolygon = ParsePoints(line.Element(Pc + "Coords")?.Attribute("points")?.Value);

                // Line text: the line's own TextEquiv when present; otherwise assembled
                // from the Word elements' TextEquiv values (Transkribus convention, e.g.
                // M02a). Assembly is recorded in the revision author reference.
                var lineText = line.Elements(Pc + "TextEquiv").FirstOrDefault(e => (string?)e.Attribute("conf") == null)?.Element(Pc + "Unicode")?.Value
                               ?? line.Elements(Pc + "TextEquiv").FirstOrDefault()?.Element(Pc + "Unicode")?.Value;
                string? assemblyNote = null;
                if (string.IsNullOrEmpty(lineText))
                {
                    var words = line.Elements(Pc + "Word")
                        .Select(w => w.Elements(Pc + "TextEquiv").FirstOrDefault()?.Element(Pc + "Unicode")?.Value)
                        .Where(v => !string.IsNullOrEmpty(v)).ToList();
                    if (words.Count > 0)
                    {
                        lineText = string.Join(" ", words);
                        assemblyNote = "assembled-from-words";
                    }
                }

                var lineEntityId = new EntityId(EntityKind.Line, lineId);
                sourceIds.Add(lineEntityId, sourceLineId);
                TextRevision? revision = null;
                if (lineText is not null && (lineText.Length != 0 || ocrAuthor is not null))
                {
                    revision = new TextRevision
                    {
                        Id = new EntityId(EntityKind.TranscriptionRevision, ExternalIds.Sanitize($"pg-{lineId}")),
                        ScopeId = lineEntityId,
                        Layer = ocrAuthor is null ? TextLayer.L1Diplomatic : TextLayer.L0RawRecognition,
                        Author = ocrAuthor ?? new AgentRef
                        {
                            Id = assemblyNote is null ? "page-import" : $"page-import({assemblyNote})",
                            IsModel = false,
                        },
                        CreatedAt = DateTimeOffset.UtcNow,
                        Text = lineText,
                    };
                    revisions.Add(revision);
                }

                lines.Add(new NativeLine
                {
                    Id = lineEntityId,
                    RegionId = regionEntityId,
                    FrameRef = frameEntity,
                    Baseline = baseline,
                    Polygon = linePolygon,
                    DiplomaticRevisionId = ocrAuthor is null ? revision?.Id : null,
                    Direction = ReadDirection(line, lineId, unsupported),
                    Script = ReadScript(line),
                    Languages = lineMetadata.Languages,
                    Tags = lineMetadata.Tags,
                    Split = lineMetadata.Split,
                });

                foreach (var issue in UnsupportedChildren(line, ["Coords", "Baseline", "TextEquiv", "Word"]))
                    unsupported.Add(issue);
                foreach (var word in line.Elements(Pc + "Word"))
                    foreach (var issue in UnsupportedChildren(word, ["Coords", "TextEquiv"]))
                        unsupported.Add(issue);
            }
        }

        foreach (var element in page.Elements())
            if (element.Name != Pc + "TextRegion" && element.Name != Pc + "ReadingOrder")
                unsupported.Add(new ImportIssue(element.Name.LocalName, "unsupported PAGE element is preserved in the source attachment, not flattened"));

        return new PageImportResult(regions, lines, revisions, unsupported, (string?)page.Attribute("imageFilename"))
        {
            WidthPx = PositiveInt((string?)page.Attribute("imageWidth")),
            HeightPx = PositiveInt((string?)page.Attribute("imageHeight")),
            ReadingOrders = readingOrders,
            SourceIds = sourceIds,
        };
    }

    /// <summary>Export a surface's regions/lines (geometry + text via TextEquiv) as a bounded PAGE document (pinned 2019-07-15).</summary>
    public static string Export(NativeSurface surface, NativeCapture capture, IReadOnlyList<TextRevision> revisions)
        => Write(surface, capture, revisions, null);

    /// <summary>Export PAGE 2019 layout and diplomatic readings for a new receiving document.</summary>
    public static string ExportStandardLayout(NativeSurface surface, NativeCapture capture,
        IReadOnlyList<TextRevision> revisions, string imageFilename)
    {
        if (string.IsNullOrWhiteSpace(imageFilename) || imageFilename is "." or ".."
            || imageFilename.IndexOfAny(['/', '\\']) >= 0 || imageFilename.Any(char.IsControl))
            throw new ArgumentException("Use the image filename registered in the receiving document, without a directory.", nameof(imageFilename));
        if (capture.WidthPx is not > 0 || capture.HeightPx is not > 0)
            throw new InvalidDataException("PAGE layout export requires the source image dimensions.");

        var regionIds = surface.Regions.Select(region => region.Id).ToHashSet();
        if (regionIds.Count != surface.Regions.Count || surface.Lines.Select(line => line.Id).Distinct().Count() != surface.Lines.Count
            || surface.Lines.Any(line => !regionIds.Contains(line.RegionId)))
            throw new InvalidDataException("PAGE layout export requires unique regions and lines assigned to those regions.");
        if (surface.Regions.Any(region => region.FrameRef != capture.Frame.ImageRef) ||
            surface.Lines.Any(line => line.FrameRef != capture.Frame.ImageRef))
            throw new InvalidDataException("PAGE layout export requires geometry in the source capture frame.");

        return Write(surface, capture with { ImageLocation = imageFilename }, revisions, null, standardLayout: true);
    }

    public static string ExportRecognition(NativeSurface surface, NativeCapture capture, RawRecognitionText recognition)
        => Write(surface, capture, [], recognition);

    /// <summary>Export machine readings under the original PAGE IDs and the recipient's registered image filename.</summary>
    public static string ExportRecognition(NativeSurface surface, NativeCapture capture, RawRecognitionText recognition,
        string imageFilename, IReadOnlyDictionary<EntityId, string> sourceIds)
        => Write(surface, capture with { ImageLocation = imageFilename }, [], recognition, sourceIds);

    private static string Write(NativeSurface surface, NativeCapture capture, IReadOnlyList<TextRevision> revisions,
        RawRecognitionText? recognition, IReadOnlyDictionary<EntityId, string>? sourceIds = null, bool standardLayout = false)
    {
        var Pc = XNamespace.Get("http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15");
        var diplomatic = new PositionedDiplomaticText(revisions);
        string XmlId(EntityId id) => standardLayout
            ? $"{id.Prefix}-{Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(id.ToString())))}"
            : sourceIds is null ? id.Suffix : sourceIds[id];
        string XmlPoints(IReadOnlyList<PointD> points, EntityId id, bool baseline = false) => standardLayout
            ? StandardPoints(points, capture.WidthPx!.Value, capture.HeightPx!.Value, id, baseline)
            : Points(points);

        IEnumerable<XElement> LinesOf(NativeRegion region) =>
            surface.Lines.Where(l => l.RegionId == region.Id).Select(line =>
            {
                XElement? textEquiv = null;
                var reading = recognition is null ? diplomatic.Resolve(line)?.Text
                    : sourceIds is null ? recognition.Lines[line.Id] : recognition.Lines.GetValueOrDefault(line.Id);
                if (reading is not null)
                    textEquiv = new XElement(Pc + "TextEquiv", new XElement(Pc + "Unicode", reading));

                var lineAttributes = new List<XAttribute> { new("id", XmlId(line.Id)) };
                if (sourceIds is null)
                {
                    if (DirectionAttribute("readingDirection", line.Direction) is { } lineDirection)
                        lineAttributes.Add(lineDirection);
                    if (ScriptAttribute("primaryScript", standardLayout ? StandardScript(line.Script) : line.Script) is { } lineScript)
                        lineAttributes.Add(lineScript);
                    if (MetadataAttribute(line.Languages, line.Tags, line.Split, standardLayout ? line.Script : null) is { } lineMetadata)
                        lineAttributes.Add(lineMetadata);
                }

                var polygon = standardLayout || line.Polygon.Count > 0 ? line.Polygon : line.Baseline;
                return new XElement(Pc + "TextLine", lineAttributes,
                    new XElement(Pc + "Coords", new XAttribute("points", XmlPoints(polygon, line.Id))),
                    standardLayout && line.Baseline.Count == 0 ? null :
                        new XElement(Pc + "Baseline", new XAttribute("points", XmlPoints(line.Baseline, line.Id, baseline: true))),
                    textEquiv);
            });

        var orderedRegions = (standardLayout
            ? surface.Regions.OrderBy(r => r.ReadingOrderIndex is null).ThenBy(r => r.ReadingOrderIndex)
            : surface.Regions.OrderBy(r => r.ReadingOrderIndex)).ToArray();
        var orderReferences = orderedRegions.Select((region, index) => new XElement(Pc + "RegionRefIndexed",
            new XAttribute("index", index), new XAttribute("regionRef", XmlId(region.Id))));
        var readingOrder = sourceIds is not null || (standardLayout && orderedRegions.Length == 0) ? null
            : standardLayout ? new XElement(Pc + "ReadingOrder",
                new XElement(Pc + "OrderedGroup", new XAttribute("id", "region-order"), orderReferences))
            : new XElement(Pc + "ReadingOrder", orderReferences);
        var regions = orderedRegions.Select(region =>
        {
            var regionAttributes = new List<XAttribute> { new("id", XmlId(region.Id)) };
            // The receiver keeps its existing metadata and typology during a text handoff.
            if (sourceIds is null)
            {
                if (DirectionAttribute("readingDirection", region.Direction) is { } regionDirection)
                    regionAttributes.Add(regionDirection);
                if (ScriptAttribute("primaryScript", standardLayout ? StandardScript(region.Script) : region.Script) is { } regionScript)
                    regionAttributes.Add(regionScript);
                if (MetadataAttribute(region.Languages, region.Tags, region.Split, standardLayout ? region.Script : null) is { } regionMetadata)
                    regionAttributes.Add(regionMetadata);
            }

            return new XElement(Pc + "TextRegion", regionAttributes,
                new XElement(Pc + "Coords", new XAttribute("points", XmlPoints(region.Polygon, region.Id))),
                LinesOf(region));
        });

        var page = new XElement(Pc + "Page",
            new XAttribute("imageFilename", capture.ImageLocation),
            capture.WidthPx is { } width ? new XAttribute("imageWidth", width) : null!,
            capture.HeightPx is { } height ? new XAttribute("imageHeight", height) : null!,
            readingOrder,
            regions);
        var now = DateTime.UtcNow;
        var metadata = recognition is null && !standardLayout ? null : new XElement(Pc + "Metadata",
            new XElement(Pc + "Creator", recognition?.Credit ?? "LeviathanText"),
            new XElement(Pc + "Created", now),
            new XElement(Pc + "LastChange", now),
            recognition is null ? null : new XElement(Pc + "MetadataItem", new XAttribute("name", RawRecognitionText.MetadataId),
                new XAttribute("value", recognition.ModelIdentity)));
        var pcGts = new XElement(Pc + "PcGts",
            standardLayout ? new XAttribute("xmlns", Pc.NamespaceName) : null,
            new XAttribute(XNamespace.Xmlns + "xsi", Xsi),
            sourceIds is not null || standardLayout ? new XAttribute(Xsi + "schemaLocation", $"{Pc} {Pc}/pagecontent.xsd") : null,
            metadata, page);

        diplomatic.AddLoss(pcGts);
        return new XDocument(new XDeclaration("1.0", "UTF-8", null), pcGts).ToString();
    }

    private sealed record Metadata(IReadOnlyList<string> Languages, IReadOnlyDictionary<string, IReadOnlyList<string>> Tags, string? Split)
    {
        public Metadata Merge(Metadata other) => new(
            Languages.Concat(other.Languages).Distinct(StringComparer.Ordinal).ToArray(),
            Tags.Concat(other.Tags).GroupBy(p => p.Key)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.SelectMany(p => p.Value).Distinct(StringComparer.Ordinal).ToArray()),
            other.Split ?? Split);
    }

    private static Metadata MetadataOf(XElement element)
    {
        var custom = DecodeUnicodeEscapes((string?)element.Attribute("custom") ?? "");
        var languages = System.Text.RegularExpressions.Regex.Matches(custom, @"language \{type:\s*([^;]+);\}")
            .Select(m => m.Groups[1].Value.Trim()).ToList();
        var primary = (string?)element.Attribute("primaryLanguage");
        if (!string.IsNullOrWhiteSpace(primary)) languages.AddRange(primary.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var split = System.Text.RegularExpressions.Regex.Match(custom, @"split \{type:\s*([^;]+);\}")
            .Groups[1].Value.Trim();
        var tags = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(custom, @"structure \{type:\s*([^;]+);\}"))
        {
            var value = match.Groups[1].Value.Trim();
            if (value.Length > 0)
            {
                if (!tags.TryGetValue("type", out var list)) tags["type"] = list = [];
                list.Add(value);
            }
        }
        return new Metadata(languages.Distinct(StringComparer.Ordinal).ToArray(),
            tags.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value.ToArray()), string.IsNullOrWhiteSpace(split) ? null : split);
    }

    private static string DecodeUnicodeEscapes(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value, @"\\u([0-9a-fA-F]{4})",
            m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());

    private static XAttribute? MetadataAttribute(IReadOnlyList<string> languages,
        IReadOnlyDictionary<string, IReadOnlyList<string>> tags, string? split, string? sourceScript = null)
    {
        var parts = new List<string>();
        foreach (var language in languages) parts.Add($"language {{type: {language};}}");
        if (!string.IsNullOrWhiteSpace(split)) parts.Add($"split {{type: {split};}}");
        foreach (var (key, values) in tags)
            if (key == "type")
                foreach (var value in values) parts.Add($"structure {{type: {value};}}");
        if (!string.IsNullOrWhiteSpace(sourceScript))
            parts.Add($"leviathanScript {{value: {Base64Url.EncodeToString(Encoding.UTF8.GetBytes(sourceScript.Trim()))};}}");
        return parts.Count == 0 ? null : new XAttribute("custom", string.Join(' ', parts));
    }

    private static string Points(IReadOnlyList<PointD> points) =>
        string.Join(" ", points.Select(p => FormattableString.Invariant($"{p.X:0.###},{p.Y:0.###}")));

    private static string StandardPoints(IReadOnlyList<PointD> points, int width, int height, EntityId id, bool baseline)
    {
        var projected = new (int X, int Y)[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) ||
                point.X < 0 || point.X > width || point.Y < 0 || point.Y > height)
                throw new InvalidDataException($"The geometry for {id} extends beyond the source image.");
            projected[i] = ((int)Math.Round(point.X, MidpointRounding.AwayFromZero),
                (int)Math.Round(point.Y, MidpointRounding.AwayFromZero));
        }
        if (projected.Distinct().Count() < (baseline ? 2 : 3))
            throw new InvalidDataException($"The geometry for {id} needs more distinct points in integer pixels.");
        if (!baseline)
        {
            double area = 0;
            for (int i = 0; i < projected.Length; i++)
            {
                var (x, y) = projected[i];
                var (nextX, nextY) = projected[(i + 1) % projected.Length];
                area += (double)x * nextY - (double)y * nextX;
            }
            if (area == 0)
                throw new InvalidDataException($"The polygon for {id} has no area in integer pixels.");
        }
        return string.Join(' ', projected.Select(p => FormattableString.Invariant($"{p.X},{p.Y}")));
    }

    private static TextDirection? ReadDirection(XElement element, string id, List<ImportIssue> unsupported)
    {
        var declared = element.Attribute("readingDirection");
        var direction = ParseDirection(declared?.Value);
        if (declared is not null && direction is null)
            unsupported.Add(new ImportIssue("readingDirection",
                $"Unsupported readingDirection on {element.Name.LocalName} '{id}' was omitted."));
        return direction;
    }

    private static TextDirection? ParseDirection(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "left-to-right" or "ltr" => TextDirection.Ltr,
        "right-to-left" or "rtl" => TextDirection.Rtl,
        "top-to-bottom" or "ttb" => TextDirection.VerticalTopToBottom,
        "bottom-to-top" or "btt" => TextDirection.VerticalBottomToTop,
        _ => null,
    };

    private static string PageDirection(TextDirection direction) => direction switch
    {
        TextDirection.Ltr => "left-to-right",
        TextDirection.Rtl => "right-to-left",
        TextDirection.VerticalTopToBottom => "top-to-bottom",
        TextDirection.VerticalBottomToTop => "bottom-to-top",
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };

    private static XAttribute? DirectionAttribute(string name, TextDirection? direction) =>
        direction is { } value ? new XAttribute(name, PageDirection(value)) : null;

    private static XAttribute? ScriptAttribute(string name, string? script) =>
        string.IsNullOrWhiteSpace(script) ? null : new XAttribute(name, script.Trim());

    private static string? StandardScript(string? script) => CleanScript(script) switch
    {
        "Grek" or "Grek - Greek" => "Grek - Greek",
        "Latn" or "Latn - Latin" => "Latn - Latin",
        "Copt" or "Copt - Coptic" => "Copt - Coptic",
        _ => null,
    };

    private static string? ReadScript(XElement element)
    {
        var declared = (string?)element.Attribute("primaryScript");
        var custom = (string?)element.Attribute("custom");
        var encoded = System.Text.RegularExpressions.Regex.Match(custom ?? "", @"(?:^| )leviathanScript \{value: (?<script>[A-Za-z0-9_-]+);\}");
        if (!encoded.Success) return CleanScript(declared);
        try
        {
            return CleanScript(new UTF8Encoding(false, true).GetString(Base64Url.DecodeFromChars(encoded.Groups["script"].ValueSpan)))
                ?? CleanScript(declared);
        }
        catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
        {
            return CleanScript(declared);
        }
    }

    private static string? CleanScript(string? script) =>
        string.IsNullOrWhiteSpace(script) ? null : script.Trim();

    private static IReadOnlyList<PointD> ParsePoints(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        return value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split(','))
            .Where(parts => parts.Length == 2
                            && double.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out _)
                            && double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out _))
            .Select(parts => new PointD(
                double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)))
            .ToList();
    }

    private static IEnumerable<ImportIssue> UnsupportedChildren(XElement element, HashSet<string> supported)
    {
        foreach (var child in element.Elements())
            if (!supported.Contains(child.Name.LocalName))
                yield return new ImportIssue(child.Name.LocalName, $"child of {element.Name.LocalName} is outside the supported PAGE subset");
    }

    private static string RequireId(XElement element, string kind)
    {
        var id = (string?)element.Attribute("id");
        if (string.IsNullOrEmpty(id)) throw new InvalidDataException($"{kind} is missing an id.");
        return id;
    }

    /// <summary>PAGE `custom="readingOrder {index:N;}"` attribute (Transkribus convention).</summary>
    private static string UniqueId(HashSet<string> seen, string id, string element)
    {
        if (!seen.Add(id))
            throw new InvalidDataException($"Duplicate {element} id '{id}' is not allowed.");
        return id;
    }

    private static IReadOnlyList<ReadingOrderGroup> ParseReadingOrders(XElement page, XNamespace pc)
    {
        var groups = new List<ReadingOrderGroup>();
        foreach (var readingOrder in page.Elements(pc + "ReadingOrder"))
        {
            foreach (var child in readingOrder.Elements())
            {
                if (child.Name == pc + "OrderedGroup")
                    AddGroup(child, isTotal: true);
                else if (child.Name == pc + "UnorderedGroup")
                    foreach (var ordered in child.Elements(pc + "OrderedGroup"))
                        AddGroup(ordered, isTotal: false);
            }
        }
        return groups;

        void AddGroup(XElement group, bool isTotal)
        {
            var refs = group.Descendants(pc + "RegionRefIndexed")
                .Select((reference, fallback) => (Reference: reference, Fallback: fallback))
                .OrderBy(pair => (int?)pair.Reference.Attribute("index") ?? pair.Fallback)
                .Select(pair => ExternalIds.Sanitize((string?)pair.Reference.Attribute("regionRef") ?? ""))
                .Where(id => id.Length > 0)
                .ToArray();
            groups.Add(new ReadingOrderGroup(
                ExternalIds.Sanitize((string?)group.Attribute("id") ?? $"ro{groups.Count}"),
                (string?)group.Attribute("caption"),
                isTotal,
                refs));
        }
    }

    private static int? PositiveInt(string? value)
    {
        if (value is null) return null;
        if (!int.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
            throw new InvalidDataException($"Declared page dimension '{value}' is not a non-negative integer.");
        return parsed > 0 ? parsed : null;
    }

    private static int? TryParseCustomIndex(XElement element)
    {
        var custom = (string?)element.Attribute("custom");
        if (custom is null) return null;
        var m = System.Text.RegularExpressions.Regex.Match(custom, @"readingOrder \{index:(\d+);?\}");
        return m.Success && int.TryParse(m.Groups[1].Value, out var index) ? index : null;
    }
}
