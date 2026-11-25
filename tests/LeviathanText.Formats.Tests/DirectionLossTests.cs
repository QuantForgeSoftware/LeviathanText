using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public class DirectionLossTests
{
    [Fact]
    public void Alto_explicit_unknown_declarations_report_each_scope_and_preserve_inheritance()
    {
        const string xml = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#"><Layout>
              <Page ID="p1" BASEDIRECTION="unmapped-page"><PrintSpace>
                <TextBlock ID="b1" BASEDIRECTION="rtl">
                  <TextLine ID="l1" BASEDIRECTION="unmapped-line"><String CONTENT="ἀ"/></TextLine>
                </TextBlock>
                <TextBlock ID="b2" BASEDIRECTION="unmapped-block">
                  <TextLine ID="l2" BASEDIRECTION="ttb"><String CONTENT="β"/></TextLine>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """;
        var result = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);
        Assert.Equal(new[]
        {
            new PageXml.ImportIssue("BASEDIRECTION", "Unsupported BASEDIRECTION on Page 'p1' was omitted."),
            new PageXml.ImportIssue("BASEDIRECTION", "Unsupported BASEDIRECTION on TextLine 'l1' was omitted."),
            new PageXml.ImportIssue("BASEDIRECTION", "Unsupported BASEDIRECTION on TextBlock 'b2' was omitted."),
        }, result.Unsupported.Where(issue => issue.Element == "BASEDIRECTION"));
        Assert.Equal(TextDirection.Rtl, result.Regions[0].Direction);
        Assert.Null(result.Regions[1].Direction);
        Assert.Equal(TextDirection.Rtl, result.Lines[0].Direction);
        Assert.Equal(TextDirection.VerticalTopToBottom, result.Lines[1].Direction);
        Assert.Equal(new[] { "ἀ", "β" }, result.Revisions.Select(revision => revision.Text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ltr")]
    [InlineData("rtl")]
    [InlineData("ttb")]
    [InlineData("btt")]
    [InlineData(" RTL ")]
    public void Alto_valid_or_absent_declaration_preserves_existing_normalization_without_loss(string? direction)
    {
        var attribute = direction is null ? "" : $" BASEDIRECTION=\"{direction}\"";
        var xml = $"""
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#"><Layout><Page{attribute}><PrintSpace>
            <TextBlock ID="b"><TextLine ID="l"><String CONTENT="α"/></TextLine></TextBlock>
            </PrintSpace></Page></Layout></alto>
            """;
        var result = AltoXml.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);
        Assert.DoesNotContain(result.Unsupported, issue => issue.Element == "BASEDIRECTION");
        var expected = direction?.Trim().ToLowerInvariant() switch
        {
            "ltr" => TextDirection.Ltr,
            "rtl" => TextDirection.Rtl,
            "ttb" => TextDirection.VerticalTopToBottom,
            "btt" => TextDirection.VerticalBottomToTop,
            _ => (TextDirection?)null,
        };
        Assert.Equal(expected, Assert.Single(result.Regions).Direction);
        Assert.Equal(expected, Assert.Single(result.Lines).Direction);
    }

    [Theory]
    [InlineData(false, "unknown")]
    [InlineData(false, "")]
    [InlineData(false, " RTL ")]
    [InlineData(true, "unknown")]
    public void Hocr_unknown_explicit_dir_reports_without_altering_vertical_or_horizontal_parsing(bool vertical, string declaration)
    {
        var classes = vertical ? "ocr_line ocr_vertical" : "ocr_line";
        var xml = $"""
            <html xmlns="http://www.w3.org/1999/xhtml"><body><div class="ocr_page">
            <span class="{classes}" id="l" dir="{declaration}" title="bbox 1 2 5 6; textangle -90">ἀ</span>
            </div></body></html>
            """;
        var result = HocrFormat.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);
        Assert.Contains(new PageXml.ImportIssue("dir", "Unsupported dir on ocr_line 'l' was omitted."), result.Unsupported);
        var line = Assert.Single(result.Lines);
        Assert.Equal(vertical ? TextDirection.VerticalBottomToTop : (TextDirection?)null, line.Direction);
        Assert.Equal("ἀ", Assert.Single(result.Revisions).Text);
        Assert.Equal(new[] { new PointD(1, 2), new PointD(5, 2), new PointD(5, 6), new PointD(1, 6) }, line.Polygon);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public void Hocr_valid_or_absent_dir_produces_no_direction_loss(string? direction)
    {
        var attribute = direction is null ? "" : $" dir=\"{direction}\"";
        var xml = $"""
            <html xmlns="http://www.w3.org/1999/xhtml"><body><div class="ocr_page">
            <span class="ocr_line" id="l"{attribute} title="bbox 1 2 5 6">α</span>
            </div></body></html>
            """;
        var result = HocrFormat.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);
        Assert.DoesNotContain(result.Unsupported, issue => issue.Element == "dir");
    }
}
