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
