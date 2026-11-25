using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public sealed class PageReadingDirectionLossTests
{
    [Theory]
    [InlineData("readingDirection=\"unknown-direction\"", "readingDirection=\"right-to-left\"", null, TextDirection.Rtl, "TextRegion", "r1")]
    [InlineData("readingDirection=\"top-to-bottom\"", "readingDirection=\"\"", TextDirection.VerticalTopToBottom, null, "TextLine", "l1")]
    [InlineData("", "", null, null, null, null)]
    public void Import_reports_only_declared_unmapped_direction(string regionAttribute, string lineAttribute,
        TextDirection? regionDirection, TextDirection? lineDirection, string? element, string? id)
    {
        var xml = $$"""
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="fixture.png" imageWidth="30" imageHeight="20">
                <TextRegion id="r1" {{regionAttribute}}>
                  <Coords points="1,1 28,1 28,18 1,18"/>
                  <TextLine id="l1" {{lineAttribute}}>
                    <Coords points="2,3 26,3 26,12 2,12"/>
                    <Baseline points="2,10 26,10"/>
                    <TextEquiv><Unicode>αβ</Unicode></TextEquiv>
                  </TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """;
        var imported = PageXml.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);

        var region = Assert.Single(imported.Regions);
        Assert.Equal(regionDirection, region.Direction);
        Assert.Equal(new PointD[] { new(1, 1), new(28, 1), new(28, 18), new(1, 18) }, region.Polygon);
        var line = Assert.Single(imported.Lines);
        Assert.Equal(lineDirection, line.Direction);
        Assert.Equal(new PointD[] { new(2, 3), new(26, 3), new(26, 12), new(2, 12) }, line.Polygon);
        Assert.Equal(new PointD[] { new(2, 10), new(26, 10) }, line.Baseline);
        var revision = Assert.Single(imported.Revisions);
        Assert.Equal("αβ", revision.Text);
        Assert.Equal(revision.Id, line.DiplomaticRevisionId);

        if (element is null)
            Assert.Empty(imported.Unsupported);
        else
            Assert.Equal(new PageXml.ImportIssue("readingDirection",
                $"Unsupported readingDirection on {element} '{id}' was omitted.", PageXml.IssueSeverity.Loss),
                Assert.Single(imported.Unsupported));
    }
}
