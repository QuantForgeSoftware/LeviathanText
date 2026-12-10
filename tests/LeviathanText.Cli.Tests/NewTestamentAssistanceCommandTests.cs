using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using LeviathanText.Cli;

namespace LeviathanText.Cli.Tests;

public sealed class NewTestamentAssistanceCommandTests
{
    private const string Witness = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";

    [Fact]
    public void Cli_review_and_apply_keep_original_ocr_metadata_bytes_and_unreviewed_variant()
    {
        var directory = Directory.CreateTempSubdirectory("nt-assistance-");
        try
        {
            string input = Path.Combine(directory.FullName, "raw.json");
            string plan = Path.Combine(directory.FullName, "review.json");
            string output = Path.Combine(directory.FullName, "assisted.json");
            string store = Path.Combine(directory.FullName, "unused.db");
            string raw = new JsonObject
            {
                ["type"] = "ocr", ["image"] = "manuscript.png", ["imageSha256"] = new string('a', 64),
                ["model"] = "generated-test", ["unknownMetadata"] = "preserved",
                ["lines"] = new JsonArray(new JsonObject
                {
                    ["text"] = Witness.Replace("ἑώρακε", "ἑώραχε"), ["bbox"] = new JsonArray(1, 2, 100, 30),
                }),
            }.ToJsonString();
            File.WriteAllText(input, raw);
            Assert.Equal(0, Program.Main(["--store", store, "new-testament", "assist", input, plan]));
            var review = JsonNode.Parse(File.ReadAllText(plan))!;
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw))), review["sourceSha256"]!.GetValue<string>());
            review["review"]!["reviewedBy"] = "generated-test-review";
            var error = review["review"]!["differences"]!.AsArray().Single(node => node!["observed"]!.GetValue<string>() == "ἑώραχε")!;
            error["decision"] = "correct";
            error["replacement"] = "ἑώρακε";
            error["imageEvidence"] = "Simulated review for the controlled OCR error.";
            File.WriteAllText(plan, review.ToJsonString());
            Assert.Equal(0, Program.Main(["--store", store, "new-testament", "apply", input, plan, output]));
            var assisted = JsonNode.Parse(File.ReadAllText(output))!;
            Assert.Equal("reference-assisted-ocr", assisted["type"]!.GetValue<string>());
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(raw), assisted["rawOcr"]));
            Assert.Equal(Witness, assisted["assisted"]!["lines"]![0]!["text"]!.GetValue<string>());
            Assert.Equal(1, assisted["assisted"]!["corrected"]!.GetValue<int>());
            Assert.Equal(1, assisted["assisted"]!["unreviewed"]!.GetValue<int>());
            Assert.Equal(raw, File.ReadAllText(input));
            Assert.False(File.Exists(store));

            string savedOutput = File.ReadAllText(output);
            Assert.Equal(1, Program.Main(["new-testament", "apply", input, plan, output]));
            Assert.Equal(savedOutput, File.ReadAllText(output));
            Assert.Equal(1, Program.Main(["new-testament", "assist", input, input]));
            Assert.Equal(raw, File.ReadAllText(input));

            File.AppendAllText(input, "\n");
            string stale = Path.Combine(directory.FullName, "stale.json");
            Assert.Equal(1, Program.Main(["new-testament", "apply", input, plan, stale]));
            Assert.False(File.Exists(stale));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Custom_reference_is_used_for_prepare_and_apply_and_mismatched_reference_is_refused()
    {
        var work = Directory.CreateTempSubdirectory("nt-custom-");
        try
        {
            string source = Path.Combine(work.FullName, "raw.json"), reference = Path.Combine(work.FullName, "gnt.tsv");
            string review = Path.Combine(work.FullName, "review.json"), output = Path.Combine(work.FullName, "assisted.json");
            File.WriteAllText(source, new JsonObject { ["type"] = "ocr", ["lines"] = new JsonArray(new JsonObject { ["text"] = Witness }) }.ToJsonString());
            File.WriteAllText(reference, "John\t1\t18\t" + Witness + "\n");
            string[] options = ["--reference", reference, "--reference-name", "Controlled reference"];
            Assert.Equal(0, Program.Main(["new-testament", "assist", source, review, .. options]));
            var record = JsonNode.Parse(File.ReadAllText(review))!;
            Assert.Equal("Controlled reference", record["review"]!["reference"]!.GetValue<string>());
            Assert.Empty(record["review"]!["differences"]!.AsArray());
            Assert.Equal(1, Program.Main(["new-testament", "apply", source, review, output]));
            Assert.False(File.Exists(output));
            Assert.Equal(0, Program.Main(["new-testament", "apply", source, review, output, .. options]));
            var assisted = JsonNode.Parse(File.ReadAllText(output))!;
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(source)), assisted["rawOcr"]));
            Assert.Equal(Witness, assisted["assisted"]!["lines"]![0]!["text"]!.GetValue<string>());
            File.AppendAllText(reference, "John\t1\t18\t" + Witness + "\n");
            Assert.Equal(1, Program.Main(["new-testament", "assist", source, Path.Combine(work.FullName, "bad.json"), .. options]));
        }
        finally { work.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("edition-draft")]
    [InlineData("reference-assisted-ocr")]
    public void Does_not_mislabel_derived_text_as_raw_ocr(string type)
    {
        var directory = Directory.CreateTempSubdirectory("nt-assistance-derived-");
        try
        {
            string input = Path.Combine(directory.FullName, "input.json");
            string output = Path.Combine(directory.FullName, "review.json");
            File.WriteAllText(input, new JsonObject { ["type"] = type, ["lines"] = new JsonArray() }.ToJsonString());
            Assert.Equal(1, Program.Main(["new-testament", "assist", input, output]));
            Assert.False(File.Exists(output));
        }
        finally { directory.Delete(recursive: true); }
    }
}
