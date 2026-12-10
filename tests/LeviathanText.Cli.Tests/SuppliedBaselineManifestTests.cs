using System.Security.Cryptography;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class SuppliedBaselineManifestTests
{
    [Fact]
    public void Generated_PAGE_geometry_records_machine_provenance_without_claiming_review()
    {
        using var fixture = new SourceFixture();
        Assert.Equal(0, Program.Main(fixture.BuilderArgs("--generated-by", "Kraken 7.1.1 / blla", "--line", "author-supplied")));
        var document = JsonNode.Parse(File.ReadAllText(fixture.OutputPath))!;
        Assert.Equal("Kraken 7.1.1 / blla", document["generatedBy"]!.GetValue<string>());
        Assert.Equal(document["authoredBy"]!.GetValue<string>(), document["generatedBy"]!.GetValue<string>());
        Assert.Equal("author-supplied", Assert.Single(fixture.Bind(fixture.OutputPath)).Value.SourceLineId);
        var manifest = SuppliedBaselineManifest.ReadOption([.. fixture.Args[..^1], fixture.OutputPath])!;
        Assert.Equal("Kraken 7.1.1 / blla", manifest.GeneratedBy);
        document["generatedBy"] = "different generator";
        File.WriteAllText(fixture.OutputPath, document.ToJsonString());
        Assert.Throws<InvalidDataException>(() => SuppliedBaselineManifest.ReadOption([.. fixture.Args[..^1], fixture.OutputPath]));
    }

    [Fact]
    public void Generated_whole_page_requires_explicit_baselines_and_does_not_accept_review_flags()
    {
        using var fixture = new SourceFixture();
        Assert.Equal(1, Program.Main(fixture.BuilderArgs("--generated-by", "Kraken", "--reviewed-page")));
        Assert.Equal(1, Program.Main(fixture.BuilderArgs("--authored-by", "Editor", "--all-lines")));
        Assert.Equal(1, Program.Main(fixture.BuilderArgs("--generated-by", "Kraken", "--authored-by", "Editor", "--line", "author-supplied")));
        Assert.Equal(1, Program.Main(fixture.BuilderArgs("--generated-by", "Kraken", "--all-lines")));
        fixture.RewritePage("<Coords points=\"10,2 90,2 90,17 10,17\"/>",
            "<Coords points=\"10,2 90,2 90,17 10,17\"/><Baseline points=\"10,15 90,15\"/>");
        Assert.Equal(0, Program.Main(fixture.BuilderArgs("--generated-by", "Kraken", "--all-lines")));
        Assert.Equal(2, fixture.Bind(fixture.OutputPath).Count);
    }

    [Fact]
    public void Manifest_binds_only_the_reviewed_original_id_and_geometry()
    {
        using var fixture = new SourceFixture();
        var reviewed = fixture.Bind();

        var entry = Assert.Single(reviewed).Value;
        Assert.Equal("author-supplied", entry.SourceLineId);
        Assert.Equal(SuppliedBaselineCropper.Method.Linear, entry.Warp?.Kind);
    }

    [Fact]
    public void Builder_copies_the_explicit_original_ID_and_geometry_without_opening_a_store()
    {
        using var fixture = new SourceFixture();
        string imageBefore = SourceFixture.Sha(fixture.ImagePath);
        string pageBefore = SourceFixture.Sha(fixture.PagePath);
        Assert.Equal(0, Program.Main(fixture.BuilderArgs("--authored-by", "Test editor", "--line", "author-supplied")));

        Assert.False(File.Exists(fixture.StorePath));
        Assert.Equal(imageBefore, SourceFixture.Sha(fixture.ImagePath));
        Assert.Equal(pageBefore, SourceFixture.Sha(fixture.PagePath));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(fixture.ManifestPath)),
            JsonNode.Parse(File.ReadAllText(fixture.OutputPath))));
        var entry = Assert.Single(fixture.Bind(fixture.OutputPath)).Value;
        Assert.Equal("author-supplied", entry.SourceLineId);
        Assert.Equal(SuppliedBaselineCropper.Method.Linear, entry.Warp?.Kind);
    }

    [Fact]
    public void Whole_page_declaration_requires_all_lines_to_have_explicit_baselines()
    {
        using var fixture = new SourceFixture();
        string[] command = fixture.BuilderArgs("--authored-by", "Test editor", "--reviewed-page");
        Assert.Equal(1, Program.Main(command));
        Assert.False(File.Exists(fixture.OutputPath));

        fixture.RewritePage("<Coords points=\"10,2 90,2 90,17 10,17\"/>",
            "<Coords points=\"10,2 90,2 90,17 10,17\"/><Baseline points=\"10,15 90,15\"/>");
        Assert.Equal(0, Program.Main(command));
        var bound = fixture.Bind(fixture.OutputPath).Values.ToArray();
        Assert.Equal(new[] { "main", "author-supplied" }, bound.Select(line => line.SourceLineId));
        Assert.Null(bound[0].Warp);
        Assert.False(File.Exists(fixture.StorePath));
    }

    [Theory]
    [InlineData("missing author")]
    [InlineData("missing selection")]
    [InlineData("conflicting selection")]
    [InlineData("repeated line")]
    [InlineData("unknown line")]
    [InlineData("different frame")]
    public void Builder_rejects_implicit_review_unknown_ids_or_unbound_frames(string mistake)
    {
        using var fixture = new SourceFixture();
        string[] declaration = mistake switch
        {
            "missing author" => ["--line", "author-supplied"],
            "missing selection" => ["--authored-by", "Test editor"],
            "conflicting selection" => ["--authored-by", "Test editor", "--reviewed-page", "--line", "author-supplied"],
            "repeated line" => ["--authored-by", "Test editor", "--line", "author-supplied", "--line", "author-supplied"],
            "unknown line" => ["--authored-by", "Test editor", "--line", "missing"],
            "different frame" => ["--authored-by", "Test editor", "--line", "author-supplied"],
            _ => throw new ArgumentException(nameof(mistake)),
        };
        if (mistake == "different frame")
            fixture.RewritePage("imageWidth=\"100\"", "imageWidth=\"99\"");

        Assert.Equal(1, Program.Main(fixture.BuilderArgs(declaration)));
        Assert.False(File.Exists(fixture.OutputPath));
        Assert.False(File.Exists(fixture.StorePath));
    }

    [Theory]
    [InlineData("image hash")]
    [InlineData("layout hash")]
    [InlineData("frame width")]
    [InlineData("polygon")]
    [InlineData("baseline")]
    [InlineData("discarded vertex")]
    [InlineData("missing authored baseline")]
    [InlineData("duplicate declaration")]
    public void Unverified_source_or_geometry_is_rejected_before_model_open_or_output(string mismatch)
    {
        using var fixture = new SourceFixture();
        JsonObject manifest = JsonNode.Parse(File.ReadAllText(fixture.ManifestPath))!.AsObject();
        JsonObject row = manifest["lines"]![0]!.AsObject();
        switch (mismatch)
        {
            case "image hash": manifest["imageSha256"] = new string('0', 64); break;
            case "layout hash": manifest["pageSha256"] = new string('0', 64); break;
            case "frame width": manifest["imageWidth"] = 99; break;
            case "polygon": row["polygon"]![0]![0] = 11; break;
            case "baseline": row["authoredBaseline"]![0]![1] = 31; break;
            case "discarded vertex":
                fixture.RewritePage("10,30 90,38", "10,30 broken-vertex 90,38");
                manifest["pageSha256"] = SourceFixture.Sha(fixture.PagePath);
                break;
            case "missing authored baseline":
                fixture.RewritePage("<Baseline points=\"10,30 90,38\"/>", "");
                manifest["pageSha256"] = SourceFixture.Sha(fixture.PagePath);
                break;
            case "duplicate declaration": manifest["lines"]!.AsArray().Add(row.DeepClone()); break;
            default: throw new ArgumentException(nameof(mismatch));
        }
        File.WriteAllText(fixture.ManifestPath, manifest.ToJsonString());

        Assert.Throws<InvalidDataException>(() => Program.ImageOcrXml(fixture.Args, _ =>
            throw new InvalidOperationException("No recognizer should be opened.")));
        Assert.False(File.Exists(fixture.OutputPath));
    }

    [Fact]
    public void Incompatible_modes_and_existing_output_fail_before_recognition()
    {
        using var fixture = new SourceFixture();
        foreach (string[] incompatible in new string[][]
        {
            ["--model", "gemini-4-neon"], ["--neon-capture"], ["--linetype", "baselines"],
        })
            Assert.Throws<ArgumentException>(() => SuppliedBaselineManifest.ReadOption([.. fixture.Args, .. incompatible]));
        Assert.Throws<ArgumentException>(() => SuppliedBaselineManifest.ReadOption(
            ["image", "ocr", fixture.ImagePath, .. fixture.Args[3..]]));

        File.WriteAllText(fixture.OutputPath, "prior local reading");
        Assert.Throws<IOException>(() => Program.ImageOcrXml(fixture.Args, _ =>
            throw new InvalidOperationException("No recognizer should be opened.")));
        Assert.Equal(1, Program.Main(["--store", fixture.StorePath, .. fixture.Args]));
        Assert.Equal(1, Program.Main(fixture.BuilderArgs("--authored-by", "Test editor", "--line", "author-supplied")));
        Assert.False(File.Exists(fixture.StorePath));
        Assert.Equal("prior local reading", File.ReadAllText(fixture.OutputPath));
    }

    [Fact]
    public void Guarded_retry_requires_a_single_switch_and_a_reviewed_local_manifest()
    {
        using var fixture = new SourceFixture();
        const string retry = SuppliedBaselineManifest.RetryOption;

        Assert.Throws<ArgumentException>(() => SuppliedBaselineManifest.ReadOption([.. fixture.Args[..^2], retry]));
        Assert.Throws<ArgumentException>(() => SuppliedBaselineManifest.ReadOption([.. fixture.Args, retry, retry]));
        Assert.Throws<ArgumentException>(() => SuppliedBaselineManifest.ReadOption([.. fixture.Args, retry, "--model", "gemini-4-neon"]));
        Assert.True(SuppliedBaselineManifest.ReadOption([.. fixture.Args, retry])!.GuardedRetry);
        Assert.False(SuppliedBaselineManifest.ReadOption(fixture.Args)!.GuardedRetry);
        Assert.Equal(1, Program.Main(["--store", fixture.StorePath, .. fixture.Args[..^2], retry]));
        Assert.False(File.Exists(fixture.StorePath));
    }

    private sealed class SourceFixture : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("lt-authored-baseline-");
        public string PagePath => Path.Combine(_directory.FullName, "page.xml");
        public string ImagePath => Path.Combine(_directory.FullName, "page.png");
        public string ManifestPath => Path.Combine(_directory.FullName, "review.json");
        public string OutputPath => Path.Combine(_directory.FullName, "new.json");
        public string StorePath => Path.Combine(_directory.FullName, "untouched.sqlite");
        public string[] Args => ["image", "ocr", PagePath, OutputPath, "--package", "local-model",
            "--format", "json", SuppliedBaselineManifest.Option, ManifestPath];

        public SourceFixture()
        {
            using (var bitmap = new SKBitmap(100, 80))
            {
                bitmap.Erase(SKColors.White);
                using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
                using var output = File.Create(ImagePath);
                encoded.SaveTo(output);
            }
            File.WriteAllText(PagePath, """
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="page.png" imageWidth="100" imageHeight="80">
                    <TextRegion id="body"><Coords points="0,0 100,0 100,80 0,80"/>
                      <TextLine id="main"><Coords points="10,2 90,2 90,17 10,17"/></TextLine>
                      <TextLine id="author-supplied"><Coords points="10,23 90,31 90,43 10,35"/><Baseline points="10,30 90,38"/></TextLine>
                    </TextRegion>
                  </Page>
                </PcGts>
                """);
            File.WriteAllText(ManifestPath, $$"""
                {"schemaVersion":1,"imageSha256":"{{Sha(ImagePath)}}","pageSha256":"{{Sha(PagePath)}}",
                 "imageWidth":100,"imageHeight":80,"authoredBy":"Test editor","lines":[
                    {"sourceLineId":"author-supplied","polygon":[[10,23],[90,31],[90,43],[10,35]],"authoredBaseline":[[10,30],[90,38]]}
                 ]}
                """);
        }

        public string[] BuilderArgs(params string[] flags) => ["--store", StorePath, "image", "supplied-baseline-manifest",
            PagePath, OutputPath, .. flags];

        public IReadOnlyDictionary<EntityId, SuppliedBaselineManifest.ReviewedLine> Bind(string? manifestPath = null)
        {
            var manifest = SuppliedBaselineManifest.ReadOption([.. Args[..^1], manifestPath ?? ManifestPath])!;
            string xml = File.ReadAllText(PagePath);
            var checksum = new Checksum { Algorithm = "sha256", Digest = Sha(ImagePath) };
            var page = PageXml.Import(xml, new EntityId(EntityKind.Capture, "page"), checksum);
            return manifest.Bind(xml, Sha(PagePath), checksum, 100, 80, page, page.Lines);
        }

        public void RewritePage(string before, string after) =>
            File.WriteAllText(PagePath, File.ReadAllText(PagePath).Replace(before, after, StringComparison.Ordinal));

        public static string Sha(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
