using System.Text;

namespace LeviathanText.Application.Tests;

public sealed class NewTestamentReferenceTests
{
    private const string Witness = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";
    private const string Tsv = "John\t1\t18\t" + Witness + "\n";

    [Fact]
    public void Selecting_a_reference_changes_variant_comparison_without_changing_the_reading()
    {
        var bundled = NewTestamentPassageFinder.Identify(Witness, "raw");
        Assert.Single(bundled.Match!.Variants);
        Assert.Equal(7958, bundled.ReferenceVerses);
        Assert.Equal("2b4c19d9880b0af19130fb1c60cfdc3e69c52b682c8f72d453a0a2bac7d3bad0", bundled.ReferenceSha256);
        var custom = NewTestamentReference.FromTsv("Controlled comparison", Tsv);
        var selected = NewTestamentPassageFinder.Identify(Witness, "raw", reference: custom);
        Assert.Equal("Controlled comparison", selected.Reference);
        Assert.Equal(custom.Sha256, selected.ReferenceSha256);
        Assert.Equal(1, selected.ReferenceVerses);
        Assert.Equal("John 1:18", selected.Match!.Start);
        Assert.Empty(selected.Match.Variants);
        var review = NewTestamentAssistance.Prepare([Witness], reference: custom);
        Assert.Empty(review.Differences);
        Assert.Equal(Witness, NewTestamentAssistance.Apply([Witness], review, reference: custom).Lines.Single());
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review));
        Assert.Single(NewTestamentPassageFinder.Identify(Witness, "raw").Match!.Variants);
    }

    [Fact]
    public void Review_is_bound_to_exact_reference_bytes_and_name_even_when_matching_is_unchanged()
    {
        var original = NewTestamentReference.FromTsv("Test edition", Tsv);
        var otherBytes = NewTestamentReference.FromTsv("Test edition", Tsv.Replace("\n", "\r\n"));
        var otherName = NewTestamentReference.FromTsv("Different edition", Tsv);
        var review = NewTestamentAssistance.Prepare([Witness], reference: original);
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review, reference: otherBytes));
        Assert.Throws<InvalidDataException>(() => NewTestamentAssistance.Apply([Witness], review, reference: otherName));
        Assert.Equal(original.Sha256, otherName.Sha256);
        Assert.NotEqual(original.Sha256, otherBytes.Sha256);
    }

    [Fact]
    public void Incomplete_reference_abstains_outside_its_coverage_and_preserves_unresolved_differences()
    {
        var reference = NewTestamentReference.FromTsv("John subset", Tsv.Replace("θεὸς", "υἱὸς"));
        var review = NewTestamentAssistance.Prepare([Witness], reference: reference);
        var difference = Assert.Single(review.Differences);
        Assert.Equal("θεὸς", difference.Observed);
        Assert.Equal("unreviewed", difference.Decision);
        Assert.Equal(Witness, NewTestamentAssistance.Apply([Witness], review, reference: reference).Lines.Single());
        Assert.Null(NewTestamentPassageFinder.Identify("Ἐν ἀρχῇ ἦν ὁ Λόγος, καὶ ὁ Λόγος ἦν πρὸς τὸν Θεόν, καὶ Θεὸς ἦν ὁ Λόγος.", "raw", reference: reference).Match);
    }

    [Theory]
    [InlineData("")]
    [InlineData("book\tchapter\tverse\ttext\n")]
    [InlineData("John\t0\t1\tλόγος\n")]
    [InlineData("John\t1\t1\tLatin only\n")]
    [InlineData("Unknown\t1\t1\tλόγος\n")]
    [InlineData("John\t1\t1\tλόγος\textra\n")]
    [InlineData("John\t1\t1\tλόγος\nJohn\t1\t1\tθεός\n")]
    [InlineData("John\t1\t2\tλόγος\nJohn\t1\t1\tθεός\n")]
    [InlineData("John\t1\t1\tλόγος\nMatt\t1\t1\tλόγος\nJohn\t1\t2\tλόγος\n")]
    public void Rejects_ambiguous_or_malformed_reference_rows(string text) =>
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv("Invalid fixture", text));

    [Fact]
    public void Rejects_invalid_encoding_names_and_oversized_inputs()
    {
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromUtf8("Fixture", [0xff]));
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv("Fixture", Tsv + "\ud800"));
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv(" ", Tsv));
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv("Wrong\nname", Tsv));
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv(new string('x', 201), Tsv));
        Assert.Throws<InvalidDataException>(() => NewTestamentReference.FromTsv("Fixture", new string('α', NewTestamentReference.MaximumBytes)));
        var bom = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Tsv)).ToArray();
        Assert.Equal(1, NewTestamentReference.FromUtf8("BOM fixture", bom).VerseCount);
    }
}
