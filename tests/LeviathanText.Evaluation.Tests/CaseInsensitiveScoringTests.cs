using Xunit;
using System.Globalization;
using LeviathanText.Evaluation;

namespace LeviathanText.Evaluation.Tests;

public sealed class CaseInsensitiveScoringTests
{
    private const TextComparisonProfile Folded = TextComparisonProfile.CaseInsensitiveNfc;

    [Theory]
    [InlineData("ΣΟΣ", "σος")]
    [InlineData("Σσς", "σσσ")]
    [InlineData("ἌΝΘΡΩΠΟΣ", "α\u0313\u0301νθρωπος")]
    [InlineData("Ϲ", "ϲ")]
    [InlineData("ᾈ", "ἀι")]
    [InlineData("Straße", "STRASSE")]
    [InlineData("\U00010400", "\U00010428")]
    public void Removes_case_differences_including_full_and_astral_mappings(string reference, string hypothesis)
    {
        Assert.Equal(0, RecognitionScorer.Score(reference, hypothesis, Folded).ScalarDistance);
    }

    [Theory]
    [InlineData("Ά", "α")]
    [InlineData("Α Β", "αβ")]
    [InlineData("Α\nΒ", "αβ")]
    [InlineData("Α·", "α")]
    [InlineData("Ϲ", "σ")]
    public void Retains_non_case_distinctions(string reference, string hypothesis)
    {
        Assert.True(RecognitionScorer.Score(reference, hypothesis, Folded).ScalarDistance > 0);
    }

    [Fact]
    public void Counts_expanded_reference_scalars_and_defaults_to_fold_with_explicit_strict_option()
    {
        var folded = RecognitionScorer.Score("ß", "s", Folded);
        Assert.Equal(2, folded.ReferenceScalarLength);
        Assert.Equal(1, folded.ScalarDistance);
        Assert.Equal(.5, folded.ScalarCer);
        Assert.Equal(0, RecognitionScorer.Score("Α", "α").ScalarDistance);
        Assert.Equal(1, RecognitionScorer.Score("Α", "α", TextComparisonProfile.StrictNfc).ScalarDistance);
        Assert.Equal(0, RecognitionScorer.Score("ά", "α\u0301").ScalarDistance);
    }

    [Fact]
    public void Page_missed_and_blank_regions_use_the_same_folded_lengths()
    {
        var score = PageScorer.Evaluate(new (LineTruth, LinePrediction?)[]
        {
            (new("case", "ΣΟΣ"), new("case", "σος")),
            (new("missed", "ß"), null),
            (new("blank", "", true), new("blank", "ß")),
        }, Folded);
        Assert.Equal(5, score.ReferenceScalarLength);
        Assert.Equal(2, score.BlankRegionInsertions);
        Assert.Equal(4, score.ScalarDistance);
        Assert.Equal(1, score.MissedLines);
    }

    [Fact]
    public void Default_fold_is_culture_independent_and_preserves_dotted_i()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            Assert.Equal("i", TextComparison.Normalize("I", Folded));
            Assert.Equal("i\u0307", TextComparison.Normalize("İ", Folded));
            Assert.NotEqual(TextComparison.Normalize("I", Folded), TextComparison.Normalize("ı", Folded));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Fact]
    public void Invalid_profile_is_rejected_even_for_an_empty_page()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecognitionScorer.Score("", "", (TextComparisonProfile)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageScorer.Evaluate([], (TextComparisonProfile)99));
    }
    [Fact]
    public void Page_and_confusion_analysis_default_to_ignoring_case()
    {
        var lines = new (LineTruth, LinePrediction?)[] { (new("x", "Α"), new("x", "α")) };
        Assert.Equal(0, PageScorer.Evaluate(lines).ScalarDistance);
        Assert.Equal(1, PageScorer.Evaluate(lines, TextComparisonProfile.StrictNfc).ScalarDistance);
        Assert.Equal(0, ErrorAnalysis.Analyze("Α", "α").TotalDistance);
        Assert.Equal(1, ErrorAnalysis.Analyze("Α", "α", TextComparisonProfile.StrictNfc).TotalDistance);
    }

    [Fact]
    public void Uncertainty_ranges_keep_original_coordinates_through_expansions()
    {
        var score = UncertaintyScorer.Score("ßΑ", "ssβ", [new(1, 2)]);
        Assert.Equal(3, score.TotalReferenceScalars);
        Assert.Equal(1, score.ExcludedScalars);
        Assert.Equal(0, score.ScalarDistance);
        var expansion = UncertaintyScorer.Score("ßΑ", "ssα", [new(0, 1)]);
        Assert.Equal(2, expansion.ExcludedScalars);
        Assert.Equal(0, expansion.ScalarDistance);
        var reordered = UncertaintyScorer.Score("Å\u0327", "å\u0327", [new(1, 2)]);
        Assert.Equal(1, reordered.ExcludedScalars);
        Assert.Equal(0, reordered.ScalarDistance);
        var recomposed = UncertaintyScorer.Score("J\u030cΑ", "ǰα", [new(1, 2)]);
        Assert.Equal(2, recomposed.TotalReferenceScalars);
        Assert.Equal(1, recomposed.ExcludedScalars);
        Assert.Equal(0, recomposed.ScalarDistance);
        Assert.Equal(1, UncertaintyScorer.Score("Α", "α", [], TextComparisonProfile.StrictNfc).ScalarDistance);
    }

    [Fact]
    public void Correction_accuracy_ignores_case_but_actual_edit_effort_stays_literal()
    {
        var score = CorrectionEffortScorer.Score("Α", "α", "Α");
        Assert.Equal(0, score.RawCer);
        Assert.Equal(1, score.ScalarEditsWithAssistance);
        Assert.Equal(1, CorrectionEffortScorer.Score("Α", "α", "Α", TextComparisonProfile.StrictNfc).RawCer);
    }

}
