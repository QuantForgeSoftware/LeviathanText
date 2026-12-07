using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Layout;

namespace LeviathanText.Cli.Tests;

public sealed class RecoverImageLayoutTests
{
    private const string CaptureHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string OtherCaptureHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    [Fact]
    public void Recovery_keeps_the_healthy_prefix_and_copies_whole_projection_rows()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(20, 30), (31, 41), (42, 52), (53, 63), (60, 85), (79, 129)]);
        var projection = Write(folder, "projection", [(8, 31), (32, 42), (43, 52), (53, 72), (73, 91),
            (94, 110), (112, 133), (140, 160)]);
        var output = Path.Combine(folder.Path, "recovered.json");
        var original = File.ReadAllBytes(learned);

        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output]));

        using var doc = JsonDocument.Parse(File.ReadAllBytes(output));
        var root = doc.RootElement;
        Assert.Equal(new[] { "projection-0", "learned-1", "learned-2", "projection-3",
            "projection-4", "projection-5", "projection-6" },
            root.GetProperty("lines").EnumerateArray().Select(row => row.GetProperty("text").GetString()));
        Assert.Equal("original-projection-0", root.GetProperty("lines")[0].GetProperty("sourceText").GetString());
        Assert.Equal(0, root.GetProperty("editionDraft").GetProperty("batches").GetArrayLength());
        Assert.Equal(CaptureHash, root.GetProperty("imageSha256").GetString());
        var receipt = root.GetProperty("layoutRecovery");
        Assert.Equal("sha256-match", receipt.GetProperty("captureIdentity").GetString());
        Assert.True(receipt.GetProperty("recovered").GetBoolean());
        Assert.Equal(0, receipt.GetProperty("projectionHeadIndex").GetInt32());
        Assert.Equal(3, receipt.GetProperty("projectionStartIndex").GetInt32());
        Assert.Equal(7, receipt.GetProperty("projectionEndExclusiveIndex").GetInt32());
        Assert.Equal(original, File.ReadAllBytes(learned));
        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, projection, output]));
    }

    [Fact]
    public void Normal_or_non_separable_tails_keep_the_learned_rows()
    {
        PatchProjectionRecovery.Band[] normal = [new(10, 20), new(20, 30), new(30, 40), new(40, 50), new(50, 60)];
        PatchProjectionRecovery.Band[] fused = [.. normal, new(60, 100)];
        PatchProjectionRecovery.Band[] merged = [.. normal, new(61, 108)];
        Assert.Same(normal, PatchProjectionRecovery.Select(normal, merged).Apply(normal, merged));
        Assert.Same(fused, PatchProjectionRecovery.Select(fused, merged).Apply(fused, merged));
    }

    [Theory]
    [InlineData("single-copy", "confirmed-duplicate", true)]
    [InlineData("two-copies", "duplicate-not-preserved", false)]
    [InlineData("missing-copy", "duplicate-not-preserved", false)]
    [InlineData("different-readings", "no-overlap-duplicate", false)]
    public void Guarded_recovery_requires_preservation_of_an_overlapping_duplicate(
        string evidence, string reason, bool recovered)
    {
        using var folder = new ScratchFolder();
        const string duplicate = "Εἶπεν ὁ Ἰησοῦς πρὸς τοὺς μαθητάς αὐτοῦ";
        const string folded = "ειπεν ο ιησους προς τους μαθητασ αυτου";
        var learned = Write(folder, "learned", [(20, 30), (31, 41), (42, 52), (53, 63), (60, 85), (79, 129)],
            readings: ["α", "β", "γ", "δ", duplicate, evidence == "different-readings" ? "ε" : folded]);
        var proposal = evidence switch
        {
            "two-copies" => folded + " " + folded,
            "missing-copy" => "ε",
            _ => folded,
        };
        var projection = Write(folder, "projection", [(8, 31), (32, 42), (43, 52), (53, 72),
            (73, 91), (94, 110), (112, 133), (140, 160)],
            readings: ["η", "θ", "ι", "κ", proposal, "μ", "ν", "ξ"]);
        var output = Path.Combine(folder.Path, "guarded.json");

        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output, "--guarded"]));

        using var result = JsonDocument.Parse(File.ReadAllBytes(output));
        var receipt = result.RootElement.GetProperty("layoutRecovery");
        Assert.Equal(recovered, receipt.GetProperty("recovered").GetBoolean());
        Assert.Equal(reason, receipt.GetProperty("guard").GetProperty("reason").GetString());
        if (!recovered)
        {
            using var original = JsonDocument.Parse(File.ReadAllBytes(learned));
            Assert.True(JsonElement.DeepEquals(original.RootElement.GetProperty("lines"),
                result.RootElement.GetProperty("lines")));
        }
    }

    [Fact]
    public void Guarded_recovery_counts_gaps_across_the_whole_replaced_interval()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(20, 30), (31, 41), (42, 52), (53, 63), (60, 90), (80, 145)]);
        var projection = Write(folder, "projection", [(64, 74), (108, 120), (121, 145)]);
        var output = Path.Combine(folder.Path, "guarded.json");

        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output, "--guarded"]));

        using var result = JsonDocument.Parse(File.ReadAllBytes(output));
        var receipt = result.RootElement.GetProperty("layoutRecovery");
        Assert.False(receipt.GetProperty("recovered").GetBoolean());
        Assert.Equal("coverage-gap", receipt.GetProperty("guard").GetProperty("reason").GetString());
        Assert.Equal(34, receipt.GetProperty("guard").GetProperty("largestGapPx").GetInt32());
    }

    [Fact]
    public void Different_captures_with_the_same_filename_or_different_edition_profiles_cannot_be_combined()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)]);
        var unrelated = Write(folder, "unrelated", [(10, 20)], imageSha256: OtherCaptureHash);
        var wrongProfile = Write(folder, "wrong-profile", [(10, 20)], profile: "greek-lowercase-edition-v1");
        var output = Path.Combine(folder.Path, "recovered.json");
        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, unrelated, output]));
        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, unrelated, output,
            "--allow-legacy-unverified-capture"]));
        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, wrongProfile, output]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Local_word_spacing_provenance_survives_recovery_and_rejects_different_models()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(20, 30), (31, 41), (42, 52), (53, 63), (60, 85), (79, 129)]);
        var projection = Write(folder, "projection", [(8, 31), (32, 42), (43, 52), (53, 72), (73, 91),
            (94, 110), (112, 133), (140, 160)]);
        void SetModel(string path, string? checksum)
        {
            var document = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            var metadata = document["editionDraft"]!.AsObject();
            metadata["wordDivisionModel"] = "greek-local-word-spacing-v1";
            metadata["provider"] = "local-word-spacing";
            if (checksum is null) metadata.Remove("wordDivisionModelSha256");
            else metadata["wordDivisionModelSha256"] = checksum;
            File.WriteAllText(path, document.ToJsonString());
        }
        SetModel(learned, CaptureHash);
        var output = Path.Combine(folder.Path, "recovered.json");
        foreach (var wrongModel in new[] { null, OtherCaptureHash })
        {
            SetModel(projection, wrongModel);
            Assert.Equal(1, Program.Main(["image", "recover-layout", learned, projection, output]));
            Assert.False(File.Exists(output));
        }

        SetModel(projection, CaptureHash);
        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output]));

        var result = JsonNode.Parse(File.ReadAllBytes(output))!.AsObject();
        Assert.True(result["layoutRecovery"]!["recovered"]!.GetValue<bool>());
        Assert.Equal(CaptureHash, result["editionDraft"]!["wordDivisionModelSha256"]!.GetValue<string>());
        Assert.Equal("greek-local-word-spacing-v1", result["editionDraft"]!["wordDivisionModel"]!.GetValue<string>());
        Assert.Equal("local-word-spacing", result["editionDraft"]!["provider"]!.GetValue<string>());
        Assert.Equal("original-projection-0", result["lines"]![0]!["sourceText"]!.GetValue<string>());
    }

    [Fact]
    public void Historical_receipts_and_a_renamed_copy_can_share_a_verified_capture()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)], captureReceipt: "neonArchive");
        var projection = Write(folder, "projection", [(10, 20)], image: "renamed.jpg",
            imageSha256: CaptureHash.ToUpperInvariant(), captureReceipt: "neonReplay");
        var output = Path.Combine(folder.Path, "recovered.json");

        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output]));

        using var result = JsonDocument.Parse(File.ReadAllText(output));
        Assert.Equal(CaptureHash, result.RootElement.GetProperty("imageSha256").GetString());
        Assert.Equal("sha256-match", result.RootElement.GetProperty("layoutRecovery").GetProperty("captureIdentity").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Legacy_inputs_require_explicit_compatibility_and_do_not_attest_unverified_rows(bool oneDigestKnown)
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)], imageSha256: oneDigestKnown ? CaptureHash : null);
        var projection = Write(folder, "projection", [(10, 20)], imageSha256: null);
        var output = Path.Combine(folder.Path, "recovered.json");

        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, projection, output]));
        Assert.False(File.Exists(output));
        Assert.Equal(0, Program.Main(["image", "recover-layout", learned, projection, output,
            "--allow-legacy-unverified-capture", "--guarded"]));

        using var doc = JsonDocument.Parse(File.ReadAllText(output));
        Assert.False(doc.RootElement.TryGetProperty("imageSha256", out _));
        var receipt = doc.RootElement.GetProperty("layoutRecovery");
        Assert.Equal("legacy-unverified", receipt.GetProperty("captureIdentity").GetString());
        Assert.Equal(oneDigestKnown ? CaptureHash : null, receipt.GetProperty("learnedImageSha256").GetString());
        Assert.Equal(JsonValueKind.Null, receipt.GetProperty("projectionImageSha256").ValueKind);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("null", 1)]
    [InlineData("12", 1)]
    [InlineData("\"   \"", 1)]
    public void Legacy_inputs_can_omit_both_names_but_must_validate_declared_names(string? name, int expectedExitCode)
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)], imageSha256: null);
        var projection = Write(folder, "projection", [(10, 20)], imageSha256: null);
        foreach (string input in new[] { learned, projection })
        {
            var document = JsonNode.Parse(File.ReadAllText(input))!.AsObject();
            if (name is null)
                document.Remove("image");
            else
                document["image"] = JsonNode.Parse(name);
            File.WriteAllText(input, document.ToJsonString());
        }
        var output = Path.Combine(folder.Path, "recovered.json");

        Assert.Equal(expectedExitCode, Program.Main(["image", "recover-layout", learned, projection, output,
            "--allow-legacy-unverified-capture"]));
        Assert.Equal(expectedExitCode == 0, File.Exists(output));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("14")]
    [InlineData("\"not-a-digest\"")]
    public void Explicit_malformed_digest_is_rejected_even_in_legacy_mode(string malformed)
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)], imageSha256: null);
        var projection = Write(folder, "projection", [(10, 20)], imageSha256: null);
        var document = JsonNode.Parse(File.ReadAllText(projection))!.AsObject();
        document["imageSha256"] = JsonNode.Parse(malformed);
        File.WriteAllText(projection, document.ToJsonString());
        var output = Path.Combine(folder.Path, "recovered.json");

        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, projection, output,
            "--allow-legacy-unverified-capture"]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Conflicting_explicit_receipts_are_rejected_even_in_legacy_mode()
    {
        using var folder = new ScratchFolder();
        var learned = Write(folder, "learned", [(10, 20)], imageSha256: null);
        var projection = Write(folder, "projection", [(10, 20)], captureReceipt: "neonReplay");
        var document = JsonNode.Parse(File.ReadAllText(projection))!.AsObject();
        document["imageSha256"] = OtherCaptureHash;
        File.WriteAllText(projection, document.ToJsonString());
        var output = Path.Combine(folder.Path, "recovered.json");

        Assert.Equal(1, Program.Main(["image", "recover-layout", learned, projection, output,
            "--allow-legacy-unverified-capture"]));
        Assert.False(File.Exists(output));
    }

    private static string Write(ScratchFolder folder, string label, (int Top, int Bottom)[] bands,
        string image = "same.jpg", string profile = "welsby-john-v1", string[]? readings = null,
        string? imageSha256 = CaptureHash, string? captureReceipt = null)
    {
        var path = Path.Combine(folder.Path, label + ".json");
        var document = JsonSerializer.SerializeToNode(new
        {
            type = "edition-draft",
            image,
            editionDraft = new { profile, casePolicy = "preserve" },
            lines = bands.Select((band, i) => new
            {
                bbox = new[] { 1, band.Top, 10, band.Bottom },
                text = readings?[i] ?? $"{label}-{i}",
                sourceText = $"original-{label}-{i}",
            }),
        })!.AsObject();
        if (imageSha256 is not null)
        {
            if (captureReceipt is null)
                document["imageSha256"] = imageSha256;
            else
                document[captureReceipt] = new JsonObject { ["imageSha256"] = imageSha256 };
        }
        File.WriteAllText(path, document.ToJsonString());
        return path;
    }

    private sealed class ScratchFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("lt-layout-recovery-").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
