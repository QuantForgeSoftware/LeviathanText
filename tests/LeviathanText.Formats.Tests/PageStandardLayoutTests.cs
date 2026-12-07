using System.Xml;
using System.Xml.Linq;
using LeviathanText.Contracts;

namespace LeviathanText.Formats.Tests;

public sealed class PageStandardLayoutTests
{
    private static readonly EntityId CaptureId = new(EntityKind.Capture, "image");
    private static readonly XNamespace Page = "http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15";

    [Fact]
    public void Standard_layout_uses_valid_ids_matched_region_order_and_rounded_source_geometry()
    {
        var surface = Fixture();
        var capture = surface.Captures[0];
        string original = PageXml.Export(surface, capture, surface.Revisions);
        string xml = PageXml.ExportStandardLayout(surface, capture, surface.Revisions, "registered.png");
        var root = XDocument.Parse(xml).Root!;
        Assert.Equal(Page, root.GetDefaultNamespace());
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        Assert.Equal($"{Page} {Page}/pagecontent.xsd", (string?)root.Attribute(xsi + "schemaLocation"));
        Assert.Equal("LeviathanText", root.Element(Page + "Metadata")?.Element(Page + "Creator")?.Value);
        var page = root.Element(Page + "Page")!;
        Assert.Equal("registered.png", (string?)page.Attribute("imageFilename"));
        var regionOrder = page.Element(Page + "ReadingOrder")!.Element(Page + "OrderedGroup")!;
        Assert.Equal(page.Elements(Page + "TextRegion").Select(region => (string?)region.Attribute("id")),
            regionOrder.Elements(Page + "RegionRefIndexed").Select(reference => (string?)reference.Attribute("regionRef")));
        var names = root.Descendants().Attributes("id").Select(x => x.Value).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
        Assert.All(names, name => Assert.Equal(name, XmlConvert.VerifyNCName(name)));
        Assert.All(names, name => Assert.InRange(name.Length, 1, 63));

        var lines = page.Descendants(Page + "TextLine").ToArray();
        Assert.Equal("11,2 17,2 17,6 11,6", (string?)lines[0].Element(Page + "Coords")?.Attribute("points"));
        Assert.Null(lines[0].Element(Page + "Baseline"));
        Assert.Null(lines[0].Attribute("primaryScript"));
        Assert.Equal("Grek - Greek", (string?)lines[1].Attribute("primaryScript"));
        Assert.Equal("1,7 8,7", (string?)lines[1].Element(Page + "Baseline")?.Attribute("points"));
        var imported = PageXml.Import(xml, CaptureId, SampleProject.Sum);
        Assert.Equal([0, 1], imported.Regions.Select(region => region.ReadingOrderIndex));
        Assert.Equal(["ἄν,", "Λ"], imported.Revisions.Select(revision => revision.Text));
        Assert.Equal(["editor’s mixed-script note", "Grek"], imported.Lines.Select(line => line.Script));
        Assert.Equal(original, PageXml.Export(surface, capture, surface.Revisions));
        Assert.Contains("10.5,1.6", original);
    }

    [Theory]
    [InlineData("../image.jpg")]
    [InlineData("/path/image.jpg")]
    [InlineData("some\\image.jpg")]
    [InlineData(".")]
    [InlineData("")]
    public void Standard_layout_requires_the_receiving_image_basename(string filename)
    {
        var surface = Fixture();
        Assert.Throws<ArgumentException>(() => PageXml.ExportStandardLayout(surface, surface.Captures[0], [], filename));
    }

    [Fact]
    public void Standard_layout_refuses_unplaced_or_degenerate_geometry()
    {
        var surface = Fixture();
        var capture = surface.Captures[0];
        var line = surface.Lines[0];
        var variants = new[]
        {
            line with { Polygon = [] },
            line with { Polygon = [new(.1, .1), new(.2, .3), new(.3, .4)] },
            line with { Polygon = [new(-.1, 0), new(10, 0), new(10, 10)] },
            line with { RegionId = new(EntityKind.Region, "unknown") },
            line with { FrameRef = new(EntityKind.Capture, "different") },
        };
        foreach (var candidate in variants)
            Assert.Throws<InvalidDataException>(() => PageXml.ExportStandardLayout(
                surface with { Lines = [candidate] }, capture, [], "source.png"));
    }

    [Fact]
    public void Standard_layout_refuses_overlapping_edges_introduced_by_fractional_projection()
    {
        var surface = Fixture();
        var line = surface.Lines[0];
        PointD[] fractional =
        [
            new(1, 1), new(9, 1), new(9, 8), new(5.4, 8),
            new(5.4, 3), new(5.2, 3), new(5.2, 8), new(1, 8),
        ];
        var edited = surface with { Lines = [line with { Polygon = fractional }] };
        var error = Assert.Throws<InvalidDataException>(() =>
            PageXml.ExportStandardLayout(edited, edited.Captures[0], [], "source.png"));
        Assert.Contains("gains overlapping edges in integer pixels", error.Message);
        Assert.Contains("5.4,8 5.4,3 5.2,3 5.2,8", PageXml.Export(edited, edited.Captures[0], []));

        PointD[] existingIntegral =
        [
            new(1, 1), new(9, 1), new(9, 8), new(5, 8),
            new(5, 3), new(5, 3), new(5, 8), new(1, 8),
        ];
        var unchangedIntegral = surface with { Lines = [line with { Polygon = existingIntegral }] };
        string xml = PageXml.ExportStandardLayout(unchangedIntegral, unchangedIntegral.Captures[0], [], "source.png");
        var coordinates = XDocument.Parse(xml).Descendants(Page + "TextLine").Single().Element(Page + "Coords");
        Assert.Equal("1,1 9,1 9,8 5,8 5,3 5,3 5,8 1,8", coordinates?.Attribute("points")?.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Standard_layout_refuses_new_opposed_collinear_overlap_with_distinct_subdivisions(bool diagonal)
    {
        var native = Fixture();
        var capture = native.Captures[0] with { WidthPx = 120, HeightPx = 200 };
        var region = native.Regions[0] with { Polygon = [new(0, 0), new(120, 0), new(120, 200), new(0, 200)] };
        var surface = native with { Captures = [capture], Regions = [region] };
        PointD[] split =
        [
            new(10, 10), new(70, 10), new(70, 40.25), new(98, 40.25), new(110, 40.25),
            new(110, 40.375), new(90, 40.375), new(70, 40.375), new(70, 80), new(10, 80),
        ];
        var alreadyRetraced = split.Select(point => point.Y == 40.375 ? point with { Y = 40.25 } : point).ToArray();
        if (diagonal)
        {
            split = split.Select(point => new PointD(point.X, point.X + point.Y)).ToArray();
            alreadyRetraced = alreadyRetraced.Select(point => new PointD(point.X, point.X + point.Y)).ToArray();
        }

        var newOverlap = surface with { Lines = [native.Lines[0] with { Polygon = split }] };
        var error = Assert.Throws<InvalidDataException>(() => PageXml.ExportStandardLayout(newOverlap, capture, [], "source.png"));
        Assert.Contains("gains overlapping edges in integer pixels", error.Message);
        var accepted = surface with { Lines = [native.Lines[0] with { Polygon = alreadyRetraced }] };
        string xml = PageXml.ExportStandardLayout(accepted, capture, [], "source.png");
        var coord = XDocument.Parse(xml).Descendants(Page + "TextLine").Single().Element(Page + "Coords");
        string projected = diagonal
            ? "10,20 70,80 70,110 98,138 110,150 110,150 90,130 70,110 70,150 10,90"
            : "10,10 70,10 70,40 98,40 110,40 110,40 90,40 70,40 70,80 10,80";
        Assert.Equal(projected, coord?.Attribute("points")?.Value);
    }

    private static NativeSurface Fixture()
    {
        string suffix = "1:" + new string(':', 61);
        var capture = new NativeCapture
        {
            Id = CaptureId, ImageLocation = "/fixture/source.png", WidthPx = 20, HeightPx = 10,
            Frame = new CoordinateFrame { ImageRef = CaptureId, ImageChecksum = SampleProject.Sum },
        };
        var left = new NativeRegion
        {
            Id = new(EntityKind.Region, suffix), FrameRef = CaptureId,
            Polygon = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)],
        };
        var right = left with
        {
            Id = new(EntityKind.Region, "second"), ReadingOrderIndex = 0,
            Polygon = [new(10, 0), new(20, 0), new(20, 10), new(10, 10)],
        };
        var lineLeft = new NativeLine
        {
            Id = new(EntityKind.Line, suffix), RegionId = left.Id, FrameRef = CaptureId,
            Polygon = [new(1.1, 2.4), new(8, 2.4), new(8, 8), new(1.1, 8)],
            Baseline = [new(1.1, 7), new(8, 7)], Script = "Grek", DiplomaticRevisionId = new(EntityKind.TranscriptionRevision, "left"),
        };
        var lineRight = lineLeft with
        {
            Id = new(EntityKind.Line, suffix[..^1] + "."), RegionId = right.Id,
            Polygon = [new(10.5, 1.6), new(17.3, 1.8), new(17.3, 6.2), new(10.5, 6.2)],
            Baseline = [], Script = "editor’s mixed-script note", DiplomaticRevisionId = new(EntityKind.TranscriptionRevision, "right"),
        };
        return new NativeSurface
        {
            Id = new(EntityKind.Surface, "page"), Kind = "codex-page", Captures = [capture],
            Regions = [left, right], Lines = [lineLeft, lineRight],
            Revisions = [Revision(lineLeft, "Λ"), Revision(lineRight, "ἄν,")],
        };

        static TextRevision Revision(NativeLine line, string text) => new()
        {
            Id = line.DiplomaticRevisionId!.Value, ScopeId = line.Id,
            Layer = TextLayer.L1Diplomatic, Text = text, Author = SampleProject.Agent,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
    }
}
