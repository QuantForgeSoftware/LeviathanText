using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.AI;

namespace LeviathanText.Cli.Tests;

public sealed class EditionDraftCommandTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Edition_preserves_the_explicit_capture_digest_from_raw_or_historical_receipts(bool fromReceipt)
    {
        var directory = Directory.CreateTempSubdirectory("lt-edition-capture-");
        try
        {
            const string sha256 = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            var input = Path.Combine(directory.FullName, "ocr.json");
            var output = Path.Combine(directory.FullName, "draft.json");
            var raw = new JsonObject
            {
                ["type"] = "ocr",
                ["lines"] = new JsonArray(new JsonObject { ["text"] = "λόγος" }),
            };
            if (fromReceipt)
                raw["neonArchive"] = new JsonObject { ["imageSha256"] = sha256 };
            else
                raw["imageSha256"] = sha256;
            File.WriteAllText(input, raw.ToJsonString());

            Assert.Equal(0, Program.Main(["image", "edition-draft", input, output, "--lowercase"]));

            using var draft = JsonDocument.Parse(File.ReadAllText(output));
            Assert.Equal(sha256, draft.RootElement.GetProperty("imageSha256").GetString());
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Lowercase_export_keeps_geometry_and_source_and_refuses_an_existing_output()
    {
        var directory = Directory.CreateTempSubdirectory("lt-edition-");
        try
        {
            var input = Path.Combine(directory.FullName, "ocr.json");
            var output = Path.Combine(directory.FullName, "draft.json");
            const string source = """{"type":"ocr","lines":[{"bbox":[1,2,3,4],"text":"ΟΣ ΣΟΣ Ϊ"},{"bbox":[2,3,4,5],"text":""}]}""";
            File.WriteAllText(input, source);
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, output, "--lowercase"]));
            var exported = File.ReadAllText(output);
            using var document = JsonDocument.Parse(exported);
            var root = document.RootElement;
            Assert.Equal("edition-draft", root.GetProperty("type").GetString());
            Assert.Equal("greek-lowercase-edition-v1", root.GetProperty("editionDraft").GetProperty("profile").GetString());
            var lines = root.GetProperty("lines");
            Assert.Equal("ΟΣ ΣΟΣ Ϊ", lines[0].GetProperty("sourceText").GetString());
            Assert.Equal("ος σος ϊ", lines[0].GetProperty("text").GetString());
            Assert.Equal("[1,2,3,4]", string.Concat(lines[0].GetProperty("bbox").GetRawText().Where(c => !char.IsWhiteSpace(c))));
            Assert.Equal("", lines[1].GetProperty("text").GetString());
            Assert.Equal(1, Program.Main(["image", "edition-draft", input, output, "--lowercase"]));
            Assert.Equal(exported, File.ReadAllText(output));
            Assert.Equal(source, File.ReadAllText(input));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Local_spacing_changes_only_single_spaces_and_keeps_raw_case_accents_and_source_bytes()
    {
        var directory = Directory.CreateTempSubdirectory("lt-local-spacing-");
        try
        {
            var input = Path.Combine(directory.FullName, "ocr.json");
            var output = Path.Combine(directory.FullName, "draft.json");
            var model = Path.Combine(directory.FullName, "model.json");
            const string raw = """
                {"type":"ocr","imageSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                "lines":[{"bbox":[1,2,3,4],"text":"𐅀Άβ γδ;  Ζ  η"},{"text":"ιν̅α"},{"text":""}]}
                """;
            File.WriteAllText(input, raw);
            const string config = """
                {"formatVersion":1,"additionThreshold":0.7,"removalThreshold":0.25,"lexicon":{},
                 "features":{"bias":0,"L1:α":1},"weights":[-5,10]}
                """;
            File.WriteAllText(model, config);
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, output, "--local-word-division", model]));
            using var document = JsonDocument.Parse(File.ReadAllText(output));
            var draft = document.RootElement.GetProperty("editionDraft");
            Assert.Equal("local-word-spacing", draft.GetProperty("provider").GetString());
            Assert.Equal(GreekWordSpacingModel.Profile, draft.GetProperty("profile").GetString());
            Assert.Equal("preserve", draft.GetProperty("casePolicy").GetString());
            Assert.Equal(64, draft.GetProperty("wordDivisionModelSha256").GetString()!.Length);
            Assert.Empty(draft.GetProperty("batches").EnumerateArray());
            var lines = document.RootElement.GetProperty("lines");
            Assert.Equal("𐅀Ά βγδ;  Ζ  η", lines[0].GetProperty("text").GetString());
            Assert.Equal("𐅀Άβ γδ;  Ζ  η", lines[0].GetProperty("sourceText").GetString());
            Assert.Equal([3], lines[0].GetProperty("insertedWordBoundaries").EnumerateArray().Select(item => item.GetInt32()));
            Assert.Equal([4], lines[0].GetProperty("removedWordSpaces").EnumerateArray().Select(item => item.GetInt32()));
            Assert.Equal("ιν̅α", lines[1].GetProperty("text").GetString());
            Assert.Equal("blank-source", lines[2].GetProperty("wordDivisionStatus").GetString());
            Assert.Equal(raw, File.ReadAllText(input));

            var conflict = Path.Combine(directory.FullName, "conflict.json");
            Assert.Equal(1, Program.Main(["image", "edition-draft", input, conflict, "--local-word-division", model, "--word-division"]));
            Assert.False(File.Exists(conflict));
            File.WriteAllText(model, config.Replace("0.25", "0.9", StringComparison.Ordinal));
            Assert.Equal(1, Program.Main(["image", "edition-draft", input, conflict, "--local-word-division", model]));
            Assert.False(File.Exists(conflict));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void External_proposals_are_validated_and_attributed()
    {
        var directory = Directory.CreateTempSubdirectory("lt-edition-external-");
        try
        {
            var input = Path.Combine(directory.FullName, "ocr.json");
            var proposed = Path.Combine(directory.FullName, "proposal.json");
            var output = Path.Combine(directory.FullName, "draft.json");
            File.WriteAllText(input, """{"type":"ocr","lines":[{"text":"ΟΣΑ"},{"text":"ΣΥΜ"},{"text":""}]}""");
            File.WriteAllText(proposed, """["ΟΣ Α","ΣΥ Ω"]""");
            string[] args = ["image", "edition-draft", input, output, "--lowercase", "--word-division-file", proposed];
            Assert.Equal(1, Program.Main(args));
            Assert.False(File.Exists(output));

            File.WriteAllText(proposed, """["ΟΣ Α","ΣΥ Ω",""]""");
            Assert.Equal(0, Program.Main(args));
            using var document = JsonDocument.Parse(File.ReadAllText(output));
            var metadata = document.RootElement.GetProperty("editionDraft");
            Assert.Equal("external-file", metadata.GetProperty("provider").GetString());
            Assert.Equal(JsonValueKind.Null, metadata.GetProperty("wordDivisionModel").ValueKind);
            Assert.Equal(64, metadata.GetProperty("proposalFileSha256").GetString()!.Length);
            var lines = document.RootElement.GetProperty("lines");
            Assert.Equal("ος α", lines[0].GetProperty("text").GetString());
            Assert.Equal("[2]", JsonSerializer.Serialize(lines[0].GetProperty("insertedWordBoundaries")));
            Assert.Equal("validated", lines[0].GetProperty("wordDivisionStatus").GetString());
            Assert.Equal("συμ", lines[1].GetProperty("text").GetString());
            Assert.Equal("invalid-edit-fallback", lines[1].GetProperty("wordDivisionStatus").GetString());
            Assert.Equal("", lines[2].GetProperty("text").GetString());
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("ΟΣΑ", "ΟΣ Α", true)]
    [InlineData("ΟΣΑ", "ΟΣ  Α", false)]
    [InlineData("ΟΣΑ", "ΟΣ Α ", false)]
    [InlineData("ΟΣΑ", "ΟΣ Α", false)]
    [InlineData("ΟΣΑ", "ΟΣ Ω", false)]
    [InlineData("ΟΣ Α", "ΟΣΑ", false)]
    [InlineData("ΟΫΑ", "Ο ΫΑ", false)]
    [InlineData("ΟΫΑ", "ΟΥ ̈Α", false)]
    [InlineData("Ο·ΣΑ", "Ο ΣΑ", false)]
    public void Division_only_inserts_one_space_at_real_character_boundaries(string source, string proposal, bool valid)
    {
        Assert.Equal(valid, EditionDraftText.TryInsertedSpaces(source, proposal, out var positions));
        Assert.Equal(valid ? [2] : Array.Empty<int>(), positions);
    }

    [Fact]
    public void Divisions_are_anchored_by_scalars_and_lowercase_respects_boundaries()
    {
        Assert.True(EditionDraftText.TryInsertedSpaces("𐅀ΟΣΑ", "𐅀ΟΣ Α", out var positions));
        Assert.Equal([3], positions);
        Assert.Equal("𐅀ος α", EditionDraftText.Lowercase("𐅀ΟΣ Α"));
        Assert.True(EditionDraftText.TryRender("𐅀ΟΣΑ", positions, out var rendered));
        Assert.Equal("𐅀ος α", rendered);
        Assert.False(EditionDraftText.TryRender("𐅀ΟΣΑ", [3, 3], out _));
        Assert.False(EditionDraftText.TryRender("ΟΫΑ", [2], out _));
    }

    [Theory]
    [InlineData("θές·", "θεσ")]
    [InlineData("ὁ πν̅α·", "ο πν̅α")]
    [InlineData("ὡς: ῥῆμᾰ", "ωσ ρημᾰ")]
    [InlineData("ᾅϊς [ι̅η̅ς]", "ᾳϊσ [ι̅η̅σ]")]
    [InlineData("Ἀπ’ ἀν- ῥῆμα (é)\nΠΝ̅Α", "Απ αν- ρημα (é)\nΠΝ̅Α")]
    [InlineData("άé ϣ́ ᵦ́ ꭥ́", "αé ϣ́ ᵦ ꭥ")]
    [InlineData("Α.,;:!?'\"…··;’‘“”ς", "Ασ")]
    public void Welsby_style_changes_only_documented_Greek_marks_sigma_and_punctuation(string source, string expected)
    {
        Assert.Equal(expected, WelsbyJohnEditionText.Render(source));
        Assert.Equal(expected, WelsbyJohnEditionText.Render(expected));
    }

    [Fact]
    public void Welsby_profile_is_explicit_and_composes_with_case_and_validated_word_spaces()
    {
        var directory = Directory.CreateTempSubdirectory("lt-welsby-edition-");
        try
        {
            var input = Path.Combine(directory.FullName, "ocr.json");
            var direct = Path.Combine(directory.FullName, "profile.json");
            var composed = Path.Combine(directory.FullName, "composed.json");
            var original = Path.Combine(directory.FullName, "default.json");
            var rejected = Path.Combine(directory.FullName, "rejected.json");
            var proposal = Path.Combine(directory.FullName, "proposal.json");
            const string source = """{"type":"ocr","lines":[{"bbox":[10,20,30,40],"text":"ἌΝ-ῬΩΣ·"}]}""";
            File.WriteAllText(input, source);
            File.WriteAllText(proposal, """["ἌΝ-ῬΩΣ ·"]""");
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, direct, "--edition-profile", "welsby-john"]));
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, composed, "--lowercase", "--edition-profile", "welsby-john",
                "--word-division-file", proposal]));
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, original, "--lowercase"]));
            Assert.Equal(1, Program.Main(["image", "edition-draft", input, rejected, "--edition-profile", "unknown"]));
            Assert.False(File.Exists(rejected));

            using var named = JsonDocument.Parse(File.ReadAllText(direct));
            using var combined = JsonDocument.Parse(File.ReadAllText(composed));
            using var control = JsonDocument.Parse(File.ReadAllText(original));
            var namedRow = named.RootElement.GetProperty("lines")[0];
            Assert.Equal("ΑΝ-ΡΩΣ", namedRow.GetProperty("text").GetString());
            Assert.Equal("ἌΝ-ῬΩΣ·", namedRow.GetProperty("sourceText").GetString());
            Assert.Equal("preserve", named.RootElement.GetProperty("editionDraft").GetProperty("casePolicy").GetString());
            Assert.Equal("welsby-john-v1", named.RootElement.GetProperty("editionDraft").GetProperty("profile").GetString());
            var combinedRow = combined.RootElement.GetProperty("lines")[0];
            Assert.Equal("αν-ρωσ ", combinedRow.GetProperty("text").GetString());
            Assert.Equal(6, combinedRow.GetProperty("insertedWordBoundaries")[0].GetInt32());
            Assert.Equal("validated", combinedRow.GetProperty("wordDivisionStatus").GetString());
            Assert.Equal("lowercase", combined.RootElement.GetProperty("editionDraft").GetProperty("casePolicy").GetString());
            Assert.Equal("ἄν-ῥως·", control.RootElement.GetProperty("lines")[0].GetProperty("text").GetString());
            Assert.False(control.RootElement.GetProperty("editionDraft").TryGetProperty("casePolicy", out _));
            Assert.Equal(source, File.ReadAllText(input));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("bezae-sigma", "οc λόγος· marcus rεc c δc̅")]
    [InlineData("bezae-sigma-latin-c", "ος λόγος· marcus rεc c δς̅")]
    public void Bezae_profiles_require_lowercase_and_keep_source_and_word_boundary_offsets(string profile, string expected)
    {
        var directory = Directory.CreateTempSubdirectory("lt-bezae-edition-");
        try
        {
            var input = Path.Combine(directory.FullName, "ocr.json");
            var proposal = Path.Combine(directory.FullName, "proposal.json");
            var output = Path.Combine(directory.FullName, "draft.json");
            const string source = """{"type":"ocr","lines":[{"bbox":[1,2,3,4],"text":"ΟCΛΌΓΟϹ· MARCUS RΕC C ΔC̅"}]}""";
            File.WriteAllText(input, source);
            File.WriteAllText(proposal, """["ΟC ΛΌΓΟϹ· MARCUS RΕC C ΔC̅"]""");

            Assert.Equal(1, Program.Main(["image", "edition-draft", input, output, "--edition-profile", profile]));
            Assert.False(File.Exists(output));
            Assert.Equal(0, Program.Main(["image", "edition-draft", input, output, "--lowercase", "--edition-profile", profile,
                "--word-division-file", proposal]));

            using var document = JsonDocument.Parse(File.ReadAllText(output));
            var metadata = document.RootElement.GetProperty("editionDraft");
            Assert.Equal(profile + "-v1", metadata.GetProperty("profile").GetString());
            Assert.Equal("lowercase", metadata.GetProperty("casePolicy").GetString());
            var row = document.RootElement.GetProperty("lines")[0];
            Assert.Equal("ΟCΛΌΓΟϹ· MARCUS RΕC C ΔC̅", row.GetProperty("sourceText").GetString());
            Assert.Equal(expected, row.GetProperty("text").GetString());
            Assert.Equal([1, 2, 3, 4], row.GetProperty("bbox").EnumerateArray().Select(x => x.GetInt32()).ToArray());
            Assert.Equal([2], row.GetProperty("insertedWordBoundaries").EnumerateArray().Select(x => x.GetInt32()).ToArray());
            Assert.Equal(source, File.ReadAllText(input));
        }
        finally { directory.Delete(recursive: true); }
    }
}
