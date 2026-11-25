using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public class AltoExplicitSpaceTests
{
    private const string SpaceLoss = "Explicit SP was mapped to one U+0020 space; its geometry and attributes were omitted.";

    private static AltoXml.AltoImportResult Import(string contents)
    {
        var xml = $"""
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#"><Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
            <TextBlock ID="b"><TextLine ID="l" BASELINE="1 20 90 20">
            <Shape><Polygon POINTS="1,2 90,2 90,22 1,22"/></Shape>{contents}
            </TextLine></TextBlock></PrintSpace></Page></Layout></alto>
            """;
        return AltoXml.Import(xml, new EntityId(EntityKind.Capture, "capture"), SampleProject.Sum);
    }

    [Theory]
    [InlineData("<String CONTENT=\"ἀ😀\"/><SP WIDTH=\"0.25\"/><String CONTENT=\"β\"/>", "ἀ😀 β", 1)]
    [InlineData("<String CONTENT=\"α\"/><SP WIDTH=\"9999\"/><SP/><String CONTENT=\"β\"/>", "α  β", 2)]
    [InlineData("<SP/><String CONTENT=\"α\"/><SP/>", " α ", 2)]
    [InlineData("<String CONTENT=\"α\"/><String CONTENT=\"β\"/>", "αβ", 0)]
    [InlineData("<String CONTENT=\" α \"/><SP/><String CONTENT=\"β \"/>", " α  β ", 1)]
    [InlineData("<SP/>", " ", 1)]
    public void Direct_SP_contributes_one_scalar_in_exact_XML_order(string contents, string expected, int spaces)
    {
        var result = Import(contents);
        var revision = Assert.Single(result.Revisions);
        var line = Assert.Single(result.Lines);
        Assert.Equal(expected, revision.Text);
        Assert.Equal(revision.Id, line.DiplomaticRevisionId);
        Assert.Equal(line.Id, revision.ScopeId);
        Assert.Equal(Enumerable.Repeat(new PageXml.ImportIssue("SP", SpaceLoss), spaces),
            result.Unsupported.Where(issue => issue.Element == "SP"));
        Assert.Equal([new PointD(1, 2), new PointD(90, 2), new PointD(90, 22), new PointD(1, 22)], line.Polygon);
        Assert.Equal([new PointD(1, 20), new PointD(90, 20)], line.Baseline);
    }

    [Fact]
    public void HYP_and_nested_or_foreign_SP_do_not_invent_text()
    {
        var result = Import("""
            <String CONTENT="α"/><HYP CONTENT="-"/><SP/><String CONTENT="β"/>
            <Other><SP/></Other><SP xmlns="urn:foreign"/>
            """);
        Assert.Equal("α β", Assert.Single(result.Revisions).Text);
        Assert.Single(result.Unsupported, issue => issue == new PageXml.ImportIssue("SP", SpaceLoss));
        Assert.Contains(result.Unsupported, issue => issue.Element == "HYP");
        Assert.Contains(result.Unsupported, issue => issue.Element == "Other");
        Assert.Contains(result.Unsupported, issue => issue.Element == "SP" && issue.Description != SpaceLoss);
    }

    [Fact]
    public void Empty_String_without_SP_keeps_no_revision_behavior()
    {
        var result = Import("<String CONTENT=\"\"/>");
        Assert.Empty(result.Revisions);
        Assert.Null(Assert.Single(result.Lines).DiplomaticRevisionId);
        Assert.DoesNotContain(result.Unsupported, issue => issue.Element == "SP");
    }
}
