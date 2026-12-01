using LeviathanText.AI;
using Xunit;

namespace LeviathanText.AI.Tests;

public sealed class NemotronParseTests
{
    [Fact]
    public void Empty_generation_is_a_blank_page()
    {
        var page = Assert.IsType<NemotronPage>(NemotronParse.Parse(""));
        Assert.Empty(page.Blocks);
        Assert.Equal("", page.Text);
    }

    [Fact]
    public void Picture_text_keeps_markup_combining_marks_and_whitespace()
    {
        const string content = "<b>ἄ</b>\n  β ";
        var page = Assert.IsType<NemotronPage>(NemotronParse.Parse(" <x_0><y_0>" + content + "<x_1><y_1><class_Picture>\n"));
        Assert.Equal(" " + content + "\n", page.Text);
        Assert.Equal(new NemotronBlock(0, 0, 1, 1, "Picture", content), Assert.Single(page.Blocks));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("bare text")]
    [InlineData("<x_0><y_0>α")]
    [InlineData("<x_0><y_0>α<x_1><y_1>")]
    [InlineData("<x_0><y_0>α<x_1.2><y_1><class_Text>")]
    [InlineData("<x_1><y_0>α<x_0><y_1><class_Text>")]
    [InlineData("<x_0.1.2><y_0>α<x_1><y_1><class_Text>")]
    [InlineData("<x_0><y_0>α<class_Text>β<x_1><y_1><class_Text>")]
    [InlineData("<x_0><y_0>α<x_1><y_1><class_Text>trailing prose")]
    public void Malformed_or_partial_markup_cannot_become_a_successful_page(string raw) =>
        Assert.Null(NemotronParse.Parse(raw));
}
