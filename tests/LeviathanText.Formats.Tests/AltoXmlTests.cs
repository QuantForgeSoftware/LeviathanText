using System.Globalization;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public class AltoXmlTests
{
    private static (NativeSurface Surface, NativeCapture Capture) Sample()
    {
        var captureId = new EntityId(EntityKind.Capture, "cap1");
        var regionId = new EntityId(EntityKind.Region, "reg1");
        var lineId = new EntityId(EntityKind.Line, "ln1");
        var revision = new TextRevision
        {
            Id = new EntityId(EntityKind.TranscriptionRevision, "r1"),
            ScopeId = lineId,
            Layer = TextLayer.L1Diplomatic,
            Author = SampleProject.Agent,
            CreatedAt = new DateTimeOffset(2026, 10, 19, 0, 0, 0, TimeSpan.Zero),
            Text = "α\u0305λ\u0305α\u0305νθρωπ",
        };

        return (
            new NativeSurface
            {
                Id = new EntityId(EntityKind.Surface, "s1"),
                Kind = "page",
                Captures = [],
                Regions =
                [
                    new NativeRegion
                    {
                        Id = regionId,
                        FrameRef = captureId,
                        Polygon = [new(0, 0), new(200, 0), new(200, 60), new(0, 60)],
                        LayoutSource = LayoutSource.Manual,
                        ReadingOrderIndex = 0,
                    },
                ],
                Lines =
                [
                    new NativeLine
                    {
                        Id = lineId,
                        RegionId = regionId,
                        FrameRef = captureId,
                        Polygon = [new(10, 10), new(190, 10), new(190, 40), new(10, 40)],
                        Baseline = [new(10, 38), new(190, 36)],
                        DiplomaticRevisionId = revision.Id,
                    },
                ],
                Revisions = [revision],
            },
            new NativeCapture
            {
                Id = captureId,
                Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = SampleProject.Sum },
                ImageLocation = "fixture.png",
                WidthPx = 200,
                HeightPx = 60,
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Page_and_alto_coordinates_roundtrip_in_decimal_comma_culture(bool altoFormat)
    {
        var (surface, capture) = Sample();
        var region = Assert.Single(surface.Regions) with
        {
            Polygon = [new(1.125, 2.25), new(20.375, 2.25), new(20.375, 18.125)],
        };
        var line = Assert.Single(surface.Lines) with
        {
            Polygon = [new(2.125, 3.26), new(16.375, 3.26), new(16.375, 9.625)],
            Baseline = [new(2.125, 8.625), new(16.375, 8.625)],
        };
        surface = surface with { Regions = [region], Lines = [line] };
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
            if (!altoFormat)
            {
                var pageXml = PageXml.Export(surface, capture, surface.Revisions);
                var page = PageXml.Import(pageXml, capture.Id, SampleProject.Sum);
                Assert.Equal(region.Polygon.ToArray(), Assert.Single(page.Regions).Polygon.ToArray());
                var pageLine = Assert.Single(page.Lines);
                Assert.Equal(line.Polygon.ToArray(), pageLine.Polygon.ToArray());
                Assert.Equal(line.Baseline.ToArray(), pageLine.Baseline.ToArray());
                return;
            }

            var altoXml = AltoXml.Export(surface, capture, surface.Revisions);
            var alto = AltoXml.Import(altoXml, capture.Id, SampleProject.Sum);
            Assert.Equal(region.Polygon.ToArray(), Assert.Single(alto.Regions).Polygon.ToArray());
            var altoLine = Assert.Single(alto.Lines);
            Assert.Equal(line.Polygon.ToArray(), altoLine.Polygon.ToArray());
            Assert.Equal(line.Baseline.ToArray(), altoLine.Baseline.ToArray());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Export_produces_alto_v4_with_polygons_and_text()
    {
        var (surface, capture) = Sample();
        var xml = AltoXml.Export(surface, capture, surface.Revisions);

        Assert.Contains("http://www.loc.gov/standards/alto/ns-v4#", xml);
        Assert.Contains("POINTS=\"10,10 190,10 190,40 10,40\"", xml);
        Assert.Contains("α\u0305λ\u0305α\u0305νθρωπ", xml);
    }

    [Fact]
    public void Export_import_roundtrip_preserves_text_and_geometry()
    {
        var (surface, capture) = Sample();
        var xml = AltoXml.Export(surface, capture, surface.Revisions);
        var imported = AltoXml.Import(xml, capture.Id, SampleProject.Sum);

        var revision = Assert.Single(imported.Revisions);
        Assert.Equal("α\u0305λ\u0305α\u0305νθρωπ", revision.Text);
        var line = Assert.Single(imported.Lines);
        Assert.Equal(4, line.Polygon.Count);
        Assert.Equal(new PointD(10, 10), line.Polygon[0]);
        Assert.Empty(imported.Unsupported);
    }

    [Fact]
    public void Import_reports_unsupported_inline_elements()
    {
        var xml = """
            <?xml version="1.0"?>
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
                <TextBlock ID="b1"><TextLine ID="l1">
                  <Shape><Polygon POINTS="0,0 90,0 90,20 0,20"/></Shape>
                  <Hyphenation/> 
                  <String CONTENT="abc"/>
                </TextLine></TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Single(imported.Revisions);
        Assert.Contains(imported.Unsupported, i => i.Element == "Hyphenation");
    }

    [Fact]
    public void Wrong_namespace_is_refused()
    {
        var xml = """<alto xmlns="http://example.test/alto"><Layout/></alto>""";
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(xml, new EntityId(EntityKind.Capture, "c1"), SampleProject.Sum));
    }

    [Fact]
    public void Language_tags_and_split_inherit_from_block_and_line()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Tags>
                <OtherTag ID="lang0" TYPE="language" LABEL="deu"/>
                <OtherTag ID="lang1" TYPE="language" LABEL="eng"/>
                <OtherTag ID="split0" TYPE="split" LABEL="train"/>
                <OtherTag ID="type0" TYPE="type" LABEL="heading"/>
              </Tags>
              <Layout><Page WIDTH="200" HEIGHT="60"><PrintSpace>
                <TextBlock ID="b1" LANG="hbo" TAGREFS="lang0 split0">
                  <TextLine ID="l1" LANG="heb" TAGREFS="lang1 type0">
                    <Shape><Polygon POINTS="10,10 190,10 190,40 10,40"/></Shape>
                    <String CONTENT="αβγ"/>
                  </TextLine>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        var region = Assert.Single(imported.Regions);
        Assert.Equal(["hbo", "deu"], region.Languages);
        Assert.Equal("train", region.Split);
        var line = Assert.Single(imported.Lines);
        Assert.Equal(["hbo", "deu", "heb", "eng"], line.Languages);
        Assert.Equal("train", line.Split);
        Assert.Contains("heading", line.Tags["type"]);

        var reparsed = AltoXml.Import(AltoXml.Export(
            new NativeSurface
            {
                Id = new EntityId(EntityKind.Surface, "s1"), Kind = "page", Captures = [],
                Regions = imported.Regions, Lines = imported.Lines, Revisions = imported.Revisions,
            },
            new NativeCapture
            {
                Id = new EntityId(EntityKind.Capture, "cap1"),
                Frame = new CoordinateFrame { ImageRef = new EntityId(EntityKind.Capture, "cap1"), ImageChecksum = SampleProject.Sum },
                ImageLocation = "x.png", WidthPx = 200, HeightPx = 60,
            }, imported.Revisions), new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Equal(["hbo", "deu"], Assert.Single(reparsed.Regions).Languages);
        Assert.Equal(["hbo", "deu", "heb", "eng"], Assert.Single(reparsed.Lines).Languages);
    }

    [Fact]
    public void Direction_baseline_and_declared_dimensions_inherit_and_roundtrip()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="200" HEIGHT="60" LANG="grc" BASEDIRECTION="rtl"><PrintSpace>
                <TextBlock ID="b1" BASEDIRECTION="ltr">
                  <TextLine ID="l1" BASELINE="10 50 190 48">
                    <Shape><Polygon POINTS="10,10 190,10 190,40 10,40"/></Shape>
                    <String CONTENT="αβγ"/>
                  </TextLine>
                  <TextLine ID="l2" BASEDIRECTION="ttb" BASELINE="12 58 188 56">
                    <Shape><Polygon POINTS="12,12 188,12 188,44 12,44"/></Shape>
                    <String CONTENT="δε"/>
                  </TextLine>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Equal(200, imported.WidthPx);
        Assert.Equal(60, imported.HeightPx);
        var region = Assert.Single(imported.Regions);
        Assert.Equal(TextDirection.Ltr, region.Direction);
        Assert.Equal(["grc"], region.Languages);
        Assert.Equal(TextDirection.Ltr, imported.Lines[0].Direction);
        Assert.Equal(TextDirection.VerticalTopToBottom, imported.Lines[1].Direction);
        Assert.Equal([new PointD(10, 50), new PointD(190, 48)], imported.Lines[0].Baseline);

        var surface = new NativeSurface
        {
            Id = new EntityId(EntityKind.Surface, "s1"), Kind = "page", Captures = [],
            Regions = imported.Regions, Lines = imported.Lines, Revisions = imported.Revisions,
        };
        var capture = new NativeCapture
        {
            Id = new EntityId(EntityKind.Capture, "cap1"),
            Frame = new CoordinateFrame { ImageRef = new EntityId(EntityKind.Capture, "cap1"), ImageChecksum = SampleProject.Sum },
            ImageLocation = "x.png", WidthPx = 200, HeightPx = 60,
        };
        var exported = AltoXml.Export(surface, capture, imported.Revisions);
        Assert.Contains("BASEDIRECTION=\"ltr\"", exported);
        Assert.Contains("BASEDIRECTION=\"ttb\"", exported);
        Assert.Contains("BASELINE=\"10 50 190 48\"", exported);

        var reparsed = AltoXml.Import(exported, capture.Id, SampleProject.Sum);
        Assert.Equal(TextDirection.Ltr, Assert.Single(reparsed.Regions).Direction);
        Assert.Equal(TextDirection.VerticalTopToBottom, reparsed.Lines[1].Direction);
        Assert.Equal(imported.Lines[0].Baseline, reparsed.Lines[0].Baseline);
    }

    [Fact]
    public void Zero_dimensions_are_reported_as_unavailable()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="0" HEIGHT="0"><PrintSpace>
                <TextBlock ID="b1"><TextLine ID="l1">
                  <Shape><Polygon POINTS="0,0 10,0 10,10 0,10"/></Shape>
                </TextLine></TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Null(imported.WidthPx);
        Assert.Null(imported.HeightPx);
    }

    [Fact]
    public void Explicit_reading_order_groups_are_preserved()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <ReadingOrder>
                <OrderedGroup ID="ro_total"><ElementRef REF="l1"/><ElementRef REF="l2"/></OrderedGroup>
                <UnorderedGroup ID="ug">
                  <OrderedGroup ID="ro_a"><ElementRef REF="l1"/></OrderedGroup>
                  <OrderedGroup ID="ro_b"><ElementRef REF="l2"/></OrderedGroup>
                </UnorderedGroup>
              </ReadingOrder>
              <Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
                <TextBlock ID="b1"><TextLine ID="l1"><Shape><Polygon POINTS="0,0 10,0 10,10 0,10"/></Shape></TextLine>
                  <TextLine ID="l2"><Shape><Polygon POINTS="0,20 10,20 10,30 0,30"/></Shape></TextLine></TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Equal(3, imported.ReadingOrders.Count);
        Assert.True(imported.ReadingOrders.Single(g => g.Id == "ro_total").IsTotal);
        Assert.False(imported.ReadingOrders.Single(g => g.Id == "ro_a").IsTotal);
        Assert.Equal(["l1"], imported.ReadingOrders.Single(g => g.Id == "ro_a").RegionRefs);
    }

    [Fact]
    public void Explicit_block_geometry_roundtrips_without_changing_line_geometry_or_text()
    {
        var imported = ImportBlockGeometry("""
            <TextBlock ID="polygon" HPOS="90" VPOS="90" WIDTH="4" HEIGHT="4" BASEDIRECTION="rtl">
              <Shape><Polygon POINTS="-0.125,1.25 8.123456789,2 6,9"/></Shape>
              <TextLine ID="line" BASELINE="2 7 6 7">
                <Shape><Polygon POINTS="2,3 6,3 6,8 2,8"/></Shape><String CONTENT="αβ"/>
              </TextLine>
            </TextBlock>
            <TextBlock ID="rect"><Shape><Rect HPOS="10" VPOS="12" WIDTH="5" HEIGHT="6"/></Shape></TextBlock>
            <TextBlock ID="bbox" HPOS="20" VPOS="22" WIDTH="5" HEIGHT="6"/>
            <TextBlock ID="absent"/>
            """);
        Assert.Empty(imported.Unsupported);
        Assert.Equal([new PointD(-0.125, 1.25), new PointD(8.123456789, 2), new PointD(6, 9)], imported.Regions[0].Polygon);
        Assert.Equal([new PointD(10, 12), new PointD(15, 12), new PointD(15, 18), new PointD(10, 18)], imported.Regions[1].Polygon);
        Assert.Equal([new PointD(20, 22), new PointD(25, 22), new PointD(25, 28), new PointD(20, 28)], imported.Regions[2].Polygon);
        Assert.Empty(imported.Regions[3].Polygon);
        Assert.Equal(TextDirection.Rtl, imported.Regions[0].Direction);
        var line = Assert.Single(imported.Lines);
        Assert.Equal([new PointD(2, 3), new PointD(6, 3), new PointD(6, 8), new PointD(2, 8)], line.Polygon);
        Assert.Equal([new PointD(2, 7), new PointD(6, 7)], line.Baseline);
        Assert.Equal("αβ", Assert.Single(imported.Revisions).Text);

        var (sample, capture) = Sample();
        var surface = sample with { Regions = imported.Regions, Lines = imported.Lines, Revisions = imported.Revisions };
        var roundtrip = AltoXml.Import(AltoXml.Export(surface, capture, surface.Revisions), capture.Id, SampleProject.Sum);
        Assert.Empty(roundtrip.Unsupported);
        Assert.Equal(imported.Regions.Count, roundtrip.Regions.Count);
        for (int i = 0; i < imported.Regions.Count; i++)
            Assert.Equal(imported.Regions[i].Polygon.ToArray(), roundtrip.Regions[i].Polygon.ToArray());
        Assert.Equal(imported.Regions[0].Direction, roundtrip.Regions[0].Direction);
        Assert.Equal(line.Polygon.ToArray(), Assert.Single(roundtrip.Lines).Polygon.ToArray());
        Assert.Equal(line.Baseline.ToArray(), Assert.Single(roundtrip.Lines).Baseline.ToArray());
        Assert.Equal("αβ", Assert.Single(roundtrip.Revisions).Text);
    }

    [Fact]
    public void Malformed_declared_block_geometry_reports_loss_without_substitution()
    {
        var imported = ImportBlockGeometry("""
            <TextBlock ID="polygon" HPOS="10" VPOS="10" WIDTH="20" HEIGHT="20">
              <Shape><Polygon POINTS="0,0 5,0 5,5 invalid"/></Shape>
            </TextBlock>
            <TextBlock ID="nonfinite"><Shape><Rect HPOS="NaN" VPOS="0" WIDTH="1" HEIGHT="1"/></Shape></TextBlock>
            <TextBlock ID="overflow" HPOS="1e308" VPOS="0" WIDTH="1e308" HEIGHT="1"/>
            <TextBlock ID="zero" HPOS="0" VPOS="0" WIDTH="0" HEIGHT="1"/>
            <TextBlock ID="incomplete" HPOS="0"/>
            <TextBlock ID="absent"/>
            """);
        Assert.All(imported.Regions, region => Assert.Empty(region.Polygon));
        Assert.Equal(new[] { "polygon", "nonfinite", "overflow", "zero", "incomplete" }
            .Select(id => new PageXml.ImportIssue("TextBlock-geometry",
                $"Malformed or unsupported geometry on TextBlock '{id}' was omitted.")), imported.Unsupported);
    }

    private static AltoXml.AltoImportResult ImportBlockGeometry(string blocks) =>
        AltoXml.Import($$"""
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="100" HEIGHT="100"><PrintSpace>{{blocks}}</PrintSpace></Page></Layout>
            </alto>
            """, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);

    [Fact]
    public void Rect_and_line_level_geometry_are_used_when_polygons_are_absent()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="200" HEIGHT="100"><PrintSpace>
                <TextBlock ID="b1">
                  <TextLine ID="rect"><Shape><Rect HPOS="10" VPOS="20" WIDTH="80" HEIGHT="20"/></Shape></TextLine>
                  <TextLine ID="attrs" HPOS="12" VPOS="60" WIDTH="60" HEIGHT="15"/>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var imported = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum);
        Assert.Equal(2, imported.Lines.Count);
        Assert.Equal([new PointD(10, 20), new PointD(90, 20), new PointD(90, 40), new PointD(10, 40)],
            imported.Lines[0].Polygon);
        Assert.Equal([new PointD(12, 60), new PointD(72, 60), new PointD(72, 75), new PointD(12, 75)],
            imported.Lines[1].Polygon);
        Assert.Equal(imported.Lines[0].Polygon[^1], imported.Lines[0].Baseline[0]);
        Assert.Equal(imported.Lines[0].Polygon[^2], imported.Lines[0].Baseline[1]);
    }

    [Fact]
    public void Duplicate_alto_element_ids_are_refused()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
                <TextBlock ID="b1">
                  <TextLine ID="same"><Shape><Polygon POINTS="0,0 10,0 10,10 0,10"/></Shape></TextLine>
                  <TextLine ID="same"><Shape><Polygon POINTS="0,20 10,20 10,30 0,30"/></Shape></TextLine>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum));
    }

    [Fact]
    public void Non_pixel_measurement_unit_and_empty_source_image_are_refused()
    {
        var badUnit = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Description><MeasurementUnit>mm</MeasurementUnit></Description>
              <Layout><Page WIDTH="100" HEIGHT="50"/></Layout>
            </alto>
            """;
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(badUnit, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum));

        var emptyImage = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Description><MeasurementUnit>pixel</MeasurementUnit>
                <sourceImageInformation><fileName></fileName></sourceImageInformation>
              </Description>
              <Layout><Page WIDTH="100" HEIGHT="50"/></Layout>
            </alto>
            """;
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(emptyImage, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum));
    }

    [Fact]
    public void Invalid_declared_dimensions_are_refused()
    {
        var xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="foo" HEIGHT="bar"/></Layout>
            </alto>
            """;
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(xml, new EntityId(EntityKind.Capture, "cap1"), SampleProject.Sum));
    }

    [Fact]
    public void External_entities_are_refused()
    {
        var xml = "<!DOCTYPE alto [<!ENTITY x SYSTEM \"file:///etc/passwd\">]>" +
                  "<alto xmlns=\"http://www.loc.gov/standards/alto/ns-v4#\"><Layout/></alto>";
        Assert.Throws<InvalidDataException>(() =>
            AltoXml.Import(xml, new EntityId(EntityKind.Capture, "c1"), SampleProject.Sum));
    }
}
