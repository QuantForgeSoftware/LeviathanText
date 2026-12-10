using System.Text;
using LeviathanText.Application;
using LeviathanText.Evaluation;

namespace LeviathanText.Application.Tests;

public sealed class NewTestamentAssistanceTests
{
    // A controlled development example: preserve the θεός reading while correcting an injected κ→χ OCR error.
    private const string Witness = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";
    private const string JohnThree = "πάντα δι᾽ αὐτοῦ ἐγένετο, καὶ χωρὶς αὐτοῦ ἐγένετο οὐδὲ ἓν ὃ γέγονεν.";

    [Fact]
    public void Reviewed_correction_removes_the_injected_error_without_erasing_the_variant()
    {
        string raw = Witness.Replace("ἑώρακε", "ἑώραχε");
        var review = NewTestamentAssistance.Prepare([raw]);
        Assert.Equal("John 1:18", Assert.Single(review.Passages).Start);
        var error = Assert.Single(review.Differences, difference => difference.Observed == "ἑώραχε");
        var variant = Assert.Single(review.Differences, difference => difference.Observed == "θεὸς");
        Assert.Equal("υἱὸς", variant.Reference);
        Assert.Equal(raw, Assert.Single(NewTestamentAssistance.Apply([raw], review).Lines));
        review = review with
        {
            ReviewedBy = "generated-test-review",
            Differences = review.Differences.Select(difference => difference == error
                ? difference with { Decision = "correct", Replacement = "ἑώρακε", ImageEvidence = "Simulated review of injected error; no manuscript accuracy claim." }
                : difference with { Decision = "keep" }).ToArray(),
        };
        var result = NewTestamentAssistance.Apply([raw], review);
        Assert.Equal(Witness, Assert.Single(result.Lines));
        Assert.Equal(1, result.Corrected);
        Assert.Equal(1, result.Kept);
        Assert.Equal(0, result.Unreviewed);
        Assert.Equal(1, EditScript.MeasureDistance(Witness.ToCharArray(), raw.ToCharArray()));
        Assert.Equal(0, EditScript.MeasureDistance(Witness.ToCharArray(), result.Lines[0].ToCharArray()));
        Assert.Contains("θεὸς", result.Lines[0]);
        Assert.Contains("ἑώραχε", raw);
    }

    [Fact]
    public void All_unreviewed_readings_including_additions_and_omissions_survive_exactly()
    {
        string text = JohnThree.Replace("χωρὶς αὐτοῦ", "χωρὶς δὲ αὐτοῦ").Replace("οὐδὲ ἓν", "ἓν");
        string[] lines = ["𐅀" + Witness.Normalize(NormalizationForm.FormD), "", text, "\t", "Μῆνιν ἄειδε, θεά", ""];
        var review = NewTestamentAssistance.Prepare(lines);
        Assert.Contains(review.Differences, difference => difference.Kind == "addition");
        Assert.Contains(review.Differences, difference => difference.Kind == "omission");
        Assert.Equal(lines, NewTestamentAssistance.Apply(lines, review).Lines);
        Assert.All(review.Differences, difference => Assert.Equal(difference.Observed,
            string.Join('\n', lines)[difference.ObservedStart..difference.ObservedEnd]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Κύριε·")]
    [InlineData("τίς δὲ ἐξ ὑμῶν μεριμνῶν δύναται προσθεῖναι ἐπὶ τὴν ἡλικίαν αὐτοῦ πῆχυν ἕνα;")]
    [InlineData("Μῆνιν ἄειδε, θεά, Πηληϊάδεω Ἀχιλῆος οὐλομένην, ἣ μυρί᾿ Ἀχαιοῖς ἄλγε᾿ ἔθηκε, πολλὰς δ᾿ ἰφθίμους ψυχὰς Ἄϊδι προΐαψεν.")]
    public void Abstention_produces_no_corrections(string text)
    {
        var review = NewTestamentAssistance.Prepare([text]);
        Assert.Empty(review.Differences);
        Assert.All(review.Passages, passage => Assert.Null(passage.Start));
        Assert.Equal(text, Assert.Single(NewTestamentAssistance.Apply([text], review).Lines));
    }

    [Fact]
    public void A_blank_line_separates_passages_and_never_becomes_an_omission()
    {
        var review = NewTestamentAssistance.Prepare([Witness, "", JohnThree]);
        Assert.Equal(2, review.Passages.Count);
        Assert.Equal([0, 2], review.Passages.Select(passage => passage.FirstLine));
        Assert.All(review.Differences, difference => Assert.Equal(difference.FirstLine, difference.LastLine));
    }

    [Fact]
    public void Changed_source_reference_locations_and_removed_differences_are_rejected()
    {
        var review = NewTestamentAssistance.Prepare([Witness]);
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness + " "], review));
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review with { ReferenceSha256 = "wrong" }));
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review with { Differences = [] }));
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review with
        {
            Differences = [review.Differences[0] with { ObservedStart = 0 }],
        }));
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review with
        {
            Differences = [review.Differences[0] with { Reference = "altered" }],
        }));
    }

    [Theory]
    [InlineData(null, "image checked", "υἱὸς")]
    [InlineData("reviewer", null, "υἱὸς")]
    [InlineData("reviewer", "image checked", null)]
    [InlineData("reviewer", "image checked", "υἱ\nὸς")]
    public void Correction_requires_explicit_review_and_keeps_line_geometry(string? author, string? evidence, string? replacement)
    {
        var review = NewTestamentAssistance.Prepare([Witness]);
        review = review with
        {
            ReviewedBy = author,
            Differences = [review.Differences[0] with { Decision = "correct", Replacement = replacement, ImageEvidence = evidence }],
        };
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review));
    }

    [Fact]
    public void Explicit_correction_may_retain_a_reading_that_differs_from_the_reference()
    {
        var raw = Witness.Replace("θεὸς", "θεὸχ");
        var review = NewTestamentAssistance.Prepare([raw]);
        review = review with
        {
            ReviewedBy = "generated-test-review",
            Differences = review.Differences.Select(difference => difference with
            {
                Decision = "correct", Replacement = "θεὸς", ImageEvidence = "Simulated review confirms the variant, not the edition.",
            }).ToArray(),
        };
        Assert.Equal(Witness, Assert.Single(NewTestamentAssistance.Apply([raw], review).Lines));
    }

    [Fact]
    public void Corrections_keep_decomposed_marks_supplementary_characters_and_original_row_boundaries()
    {
        string[] expected = ["𐅀" + Witness[..22].Normalize(NormalizationForm.FormD), Witness[22..].Normalize(NormalizationForm.FormD), "", JohnThree];
        string[] raw = expected.Select(line => line.Replace("ἑώρακε".Normalize(NormalizationForm.FormD), "ἑώραχε".Normalize(NormalizationForm.FormD))).ToArray();
        var review = NewTestamentAssistance.Prepare(raw);
        var error = Assert.Single(review.Differences, difference => difference.Observed.Contains('χ'));
        var fixedReview = review with
        {
            ReviewedBy = "generated-test-review",
            Differences = review.Differences.Select(difference => difference == error ? difference with
            {
                Decision = "correct", Replacement = difference.Observed.Replace('χ', 'κ'), ImageEvidence = "Simulated injected error review.",
            } : difference).ToArray(),
        };
        Assert.Equal(expected, NewTestamentAssistance.Apply(raw, fixedReview).Lines);
        Assert.Equal(raw, NewTestamentAssistance.Apply(raw, review).Lines);
    }

    [Fact]
    public void A_reviewed_multiline_correction_recovers_a_variant_and_keeps_both_rows()
    {
        string text = string.Concat(Witness.Normalize(NormalizationForm.FormD).Where(char.IsLetter)).ToUpperInvariant();
        string[] expected = text.Replace("ΘΕΟΣ", "Θ\nΕΟΣ").Split('\n');
        string[] raw = text.Replace("ΘΕΟΣ", "Ξ\nΨΟΣ").Split('\n');
        var review = NewTestamentAssistance.Prepare(raw);
        var error = Assert.Single(review.Differences);
        Assert.Equal("Ξ\nΨ", error.Observed);
        Assert.Equal(0, error.FirstLine);
        Assert.Equal(1, error.LastLine);
        review = review with
        {
            ReviewedBy = "generated-test-review",
            Differences = [error with { Decision = "correct", Replacement = "Θ\nΕ", ImageEvidence = "Simulated two-line variant recovery." }],
        };
        Assert.Equal(expected, NewTestamentAssistance.Apply(raw, review).Lines);
    }

    [Fact]
    public void Reviewed_insertions_and_deletions_apply_at_their_original_offsets()
    {
        string raw = JohnThree.Replace("χωρὶς αὐτοῦ", "χωρὶς δὲ αὐτοῦ").Replace("οὐδὲ ἓν", "ἓν");
        var review = NewTestamentAssistance.Prepare([raw]);
        review = review with
        {
            ReviewedBy = "generated-test-review",
            Differences = review.Differences.Select(difference => difference with
            {
                Decision = "correct", Replacement = difference.Kind == "addition" ? "" : "οὐδὲ ",
                ImageEvidence = "Simulated insertion/deletion review.",
            }).ToArray(),
        };
        // Only the reviewed spans change; deleting δὲ does not silently collapse its surrounding spaces.
        Assert.Equal(JohnThree.Replace("χωρὶς αὐτοῦ", "χωρὶς  αὐτοῦ"),
            Assert.Single(NewTestamentAssistance.Apply([raw], review).Lines));
    }
}
