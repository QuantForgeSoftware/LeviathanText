using System.Text;
using LeviathanText.Application;

namespace LeviathanText.Application.Tests;

public sealed class NewTestamentPassageFinderTests
{
    private const string JohnOne = "Ἐν ἀρχῇ ἦν ὁ Λόγος, καὶ ὁ Λόγος ἦν πρὸς τὸν Θεόν, καὶ Θεὸς ἦν ὁ Λόγος.";
    private const string JohnTwo = "Οὗτος ἦν ἐν ἀρχῇ πρὸς τὸν Θεόν.";
    private const string JohnThree = "πάντα δι᾽ αὐτοῦ ἐγένετο, καὶ χωρὶς αὐτοῦ ἐγένετο οὐδὲ ἓν ὃ γέγονεν.";
    private const string JohnEighteen = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";

    [Fact]
    public void Locates_a_verse_range_from_unspaced_uppercase_and_decomposed_Greek()
    {
        string text = $"{JohnOne[..43]}\n{JohnOne[43..]} {JohnTwo}".Replace(" ", "").ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var result = NewTestamentPassageFinder.Identify(text, "raw");
        var match = Assert.IsType<NewTestamentMatch>(result.Match);
        Assert.Equal("John 1:1", match.Start);
        Assert.Equal("John 1:2", match.End);
        Assert.Equal(1, match.Similarity);
        Assert.Empty(match.Variants);
    }

    [Fact]
    public void Retains_the_whole_observed_reading_of_a_Johannine_variant()
    {
        string text = JohnEighteen.Normalize(NormalizationForm.FormD);
        var match = Assert.IsType<NewTestamentMatch>(NewTestamentPassageFinder.Identify(text, "diplomatic").Match);
        Assert.Equal("John 1:18", match.Start);
        var variant = Assert.Single(match.Variants);
        Assert.Equal("substitution", variant.Kind);
        Assert.Equal("θεὸς".Normalize(NormalizationForm.FormD), variant.Observed);
        Assert.Equal("υἱὸς", variant.Reference);
        Assert.Equal(variant.Observed, text[variant.ObservedStart..variant.ObservedEnd]);
    }

    [Fact]
    public void Reports_additions_and_omissions_in_the_direction_of_the_manuscript()
    {
        string text = JohnThree.Replace("χωρὶς αὐτοῦ", "χωρὶς δὲ αὐτοῦ").Replace("οὐδὲ ἓν", "ἓν");
        var match = Assert.IsType<NewTestamentMatch>(NewTestamentPassageFinder.Identify(text, "raw").Match);
        Assert.Equal("John 1:3", match.Start);
        var added = Assert.Single(match.Variants, variant => variant.Kind == "addition");
        Assert.Equal("δὲ", added.Observed);
        Assert.Empty(added.Reference);
        var missing = Assert.Single(match.Variants, variant => variant.Kind == "omission");
        Assert.Empty(missing.Observed);
        Assert.Equal("οὐδὲ", missing.Reference);
        Assert.Equal(missing.ObservedStart, missing.ObservedEnd);
    }

    [Theory]
    [InlineData("τίς δὲ ἐξ ὑμῶν μεριμνῶν δύναται προσθεῖναι ἐπὶ τὴν ἡλικίαν αὐτοῦ πῆχυν ἕνα;")]
    [InlineData("Μῆνιν ἄειδε, θεά, Πηληϊάδεω Ἀχιλῆος οὐλομένην, ἣ μυρί᾿ Ἀχαιοῖς ἄλγε᾿ ἔθηκε, πολλὰς δ᾿ ἰφθίμους ψυχὰς Ἄϊδι προΐαψεν.")]
    [InlineData("Κύριε·")]
    public void Abstains_from_parallel_passages_unrelated_Greek_and_short_fragments(string text)
    {
        var result = NewTestamentPassageFinder.Identify(text, "supplied");
        Assert.True(result.HasText);
        Assert.Null(result.Match);
    }

    [Fact]
    public void Distinguishes_an_empty_reading_from_nonblank_text_without_a_match()
    {
        var result = NewTestamentPassageFinder.Identify("\n  ", "raw");
        Assert.False(result.HasText);
        Assert.Null(result.Match);
    }
}
