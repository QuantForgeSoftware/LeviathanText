using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public sealed class AltoPageBindingTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Single_capture_alto_rejects_multiple_pages_and_retains_empty_compatibility(int count)
    {
        var pages = Enumerable.Range(1, count).Select(index => $"""
            <Page ID="p{index}" WIDTH="100" HEIGHT="50"><PrintSpace>
              <TextBlock ID="b{index}"><TextLine ID="l{index}"><String CONTENT="Page {index}"/></TextLine></TextBlock>
            </PrintSpace></Page>
            """);
        var xml = $"""
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#"><Layout>{string.Concat(pages)}</Layout></alto>
            """;
        var capture = new EntityId(EntityKind.Capture, "generated");
        if (count == 2)
        {
            var error = Assert.Throws<InvalidDataException>(() => AltoXml.Import(xml, capture, SampleProject.Sum));
            Assert.Contains("one page and one capture", error.Message);
            return;
        }

        var result = AltoXml.Import(xml, capture, SampleProject.Sum);
        Assert.Equal(count, result.Lines.Count);
        if (count == 0)
        {
            Assert.Empty(result.Revisions);
            Assert.Null(result.WidthPx);
        }
        else
        {
            Assert.Equal("Page 1", Assert.Single(result.Revisions).Text);
            Assert.Equal(capture, Assert.Single(result.Lines).FrameRef);
            Assert.Equal(100, result.WidthPx);
        }
    }
}
