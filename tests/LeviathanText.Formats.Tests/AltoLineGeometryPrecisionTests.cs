using System.Globalization;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public sealed class AltoLineGeometryPrecisionTests
{
    [Fact]
    public void Fractional_line_polygon_and_baseline_round_trip_without_quantization()
    {
        const string xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
                <TextBlock ID="block"><TextLine ID="line" BASELINE="1.125 20.375 90.625 20.875">
                  <Shape><Polygon POINTS="1.125,2.375 90.625,2.875 90.625,22.875 1.125,22.375"/></Shape>
                  <SP/>
                </TextLine></TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var imported = AltoXml.Import(xml, captureId, SampleProject.Sum);
        var expected = Assert.Single(imported.Lines);
        Assert.Equal([new PointD(1.125, 20.375), new PointD(90.625, 20.875)], expected.Baseline);
        Assert.Equal(new PointD(1.125, 2.375), expected.Polygon[0]);
        Assert.Equal(" ", Assert.Single(imported.Revisions).Text);
        var capture = new NativeCapture
        {
            Id = captureId, ImageLocation = "generated.png", WidthPx = 100, HeightPx = 50,
            Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = SampleProject.Sum },
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [capture],
            Regions = imported.Regions, Lines = imported.Lines, Revisions = imported.Revisions,
        };

        var originalCulture = CultureInfo.CurrentCulture;
        string exported;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            exported = AltoXml.Export(surface, capture, surface.Revisions);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        var reparsed = AltoXml.Import(exported, captureId, SampleProject.Sum);
        var actual = Assert.Single(reparsed.Lines);
        Assert.Equal(expected.Polygon, actual.Polygon);
        Assert.Equal(expected.Baseline, actual.Baseline);
        Assert.Equal(" ", Assert.Single(reparsed.Revisions).Text);
    }
}
