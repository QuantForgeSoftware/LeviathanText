using System.Security.Cryptography;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class LocalSlopeManifestTests
{
    private static readonly string PageDigest = new('b', 64);
    private static readonly Checksum ImageChecksum = new() { Algorithm = "sha256", Digest = new('a', 64) };

    private static readonly NativeLine Body = new()
    {
        Id = new(EntityKind.Line, "imported-body"),
        RegionId = new(EntityKind.Region, "text"),
        FrameRef = new(EntityKind.Capture, "page"),
        Polygon = [new(14, 26), new(66, 26), new(66, 53), new(14, 53)],
    };

    private static readonly IReadOnlyDictionary<EntityId, string> SourceIds =
        new Dictionary<EntityId, string> { [Body.Id] = "reviewed-line-2" };

    private const string Correction = """
        {"id":"reviewed-line-2","bbox":[14,26,66,53],"sourceBand":[10,25,70,54],
         "sampleMinX":18,"sampleMaxX":61,"anchorX":40.0,"verticalPixelsPerColumn":0.2}
        """;

    [Fact]
    public void Absent_option_preserves_the_ordinary_invocation()
    {
        Assert.Null(LocalSlopeManifest.ReadOption(["image", "ocr", "page.xml", "out.json"]));
    }

    [Fact]
    public void Verified_manifest_returns_only_the_explicitly_reviewed_source_line()
    {
        using var manifestFile = new TestManifest(Manifest(Correction));
        var manifest = Assert.IsType<LocalSlopeManifest>(manifestFile.Read());
        using var bytes = File.OpenRead(manifestFile.Path);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), manifest.Sha256);
        var ordinary = Body with { Id = new(EntityKind.Line, "ordinary-body") };
        var ids = new Dictionary<EntityId, string>(SourceIds) { [ordinary.Id] = "reviewed-line-1" };

        var corrections = manifest.Bind(PageDigest, ImageChecksum, 80, 90, [ordinary, Body], ids);

        Assert.Single(corrections);
        var correction = corrections[Body.Id];
        Assert.Equal(.2, correction.VerticalPixelsPerColumn);
        Assert.Equal(25, correction.SourceBand.Top);
        Assert.False(corrections.ContainsKey(ordinary.Id));
    }

    [Fact]
    public void Changed_capture_xml_dimensions_and_selected_lines_cannot_reuse_a_manifest()
    {
        using var manifestFile = new TestManifest(Manifest(Correction));
        var manifest = Assert.IsType<LocalSlopeManifest>(manifestFile.Read());

        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(new string('d', 64), ImageChecksum, 80, 90, [Body], SourceIds));
        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum with { Digest = new string('d', 64) }, 80, 90, [Body], SourceIds));
        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum, 79, 90, [Body], SourceIds));
        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum, 80, 90, [], SourceIds));
        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum, 80, 90, [Body],
                new Dictionary<EntityId, string> { [Body.Id] = "imported-body" }));
        var changed = Body with { Polygon = [new(14, 26), new(67, 26), new(67, 53), new(14, 53)] };
        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum, 80, 90, [changed], SourceIds));
    }

    [Theory]
    [InlineData("bbox")]
    [InlineData("duplicateId")]
    [InlineData("outOfBounds")]
    [InlineData("excessiveShift")]
    public void Corrections_are_all_validated_before_inference(string failure)
    {
        string rows = failure switch
        {
            "bbox" => Correction.Replace("[14,26,66,53]", "[14,26,67,53]", StringComparison.Ordinal),
            "duplicateId" => $"{Correction},{Correction}",
            "outOfBounds" => Correction.Replace("[10,25,70,54]", "[10,25,81,54]", StringComparison.Ordinal),
            "excessiveShift" => Correction.Replace(":0.2}", ":4.2}", StringComparison.Ordinal),
            _ => throw new ArgumentException(nameof(failure)),
        };
        using var manifestFile = new TestManifest(Manifest(rows));
        var manifest = Assert.IsType<LocalSlopeManifest>(manifestFile.Read());

        Assert.Throws<InvalidDataException>(() =>
            manifest.Bind(PageDigest, ImageChecksum, 80, 90, [Body], SourceIds));
    }

    [Fact]
    public void Unknown_and_duplicate_members_cannot_change_manifest_meaning()
    {
        using var unknown = new TestManifest(Manifest(Correction).Replace("""{"schemaVersion":1""",
            """{"schemaVersion":1,"debug":true""", StringComparison.Ordinal));
        using var duplicate = new TestManifest(Manifest(Correction).Replace("""{"schemaVersion":1""",
            """{"schemaVersion":1,"schemaVersion":1""", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(unknown.Read);
        Assert.Throws<InvalidDataException>(duplicate.Read);
    }

    [Fact]
    public void Hosted_and_non_xml_outputs_are_rejected_before_model_loading()
    {
        using var manifestFile = new TestManifest(Manifest(Correction));
        string[] option = [LocalSlopeManifest.Option, manifestFile.Path];
        Assert.Throws<ArgumentException>(() => LocalSlopeManifest.ReadOption(
            ["image", "ocr", "page.png", "out.json", "--package", "nomikos", .. option]));
        Assert.Throws<ArgumentException>(() => LocalSlopeManifest.ReadOption(
            ["image", "ocr", "page.xml", "out.json", "--model", "gemini-4-neon", .. option]));
        Assert.Throws<ArgumentException>(() => LocalSlopeManifest.ReadOption(
            ["image", "ocr", "page.xml", "out.json", "--package", "nomikos", "--linetype", "baselines", .. option]));

        using var neon = new GeminiNeonRecognizer(new GeminiNeonSettings(GeminiNeonSettings.Google));
        Assert.Throws<ArgumentException>(() => LocalSlopeManifest.RequireNomikos(neon));
    }

    [Fact]
    public void Body_slope_writer_preserves_existing_output_and_requires_recovered_geometry()
    {
        var directory = Directory.CreateTempSubdirectory("lt-body-slope-");
        try
        {
            string page = Path.Combine(directory.FullName, "page.xml");
            string image = Path.Combine(directory.FullName, "page.png");
            string output = Path.Combine(directory.FullName, "slope.json");
            File.WriteAllText(page, """
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="page.png" imageWidth="80" imageHeight="90">
                    <TextRegion id="region"><Coords points="0,0 80,0 80,90 0,90"/>
                      <TextLine id="line"><Coords points="14,26 66,26 66,53 14,53"/></TextLine>
                    </TextRegion>
                  </Page>
                </PcGts>
                """);
            using (var bitmap = new SKBitmap(80, 90))
            {
                bitmap.Erase(SKColors.White);
                using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
                using var stream = File.Create(image);
                encoded.SaveTo(stream);
            }
            string[] args = [page, output, "--image", image];

            Assert.Throws<InvalidDataException>(() => LocalSlopeManifest.WriteFromRecoveredBody(args));
            Assert.False(File.Exists(output));

            File.WriteAllText(output, "previous output");
            Assert.Throws<IOException>(() => LocalSlopeManifest.WriteFromRecoveredBody(args));
            Assert.Equal("previous output", File.ReadAllText(output));

            string alternate = Path.Combine(directory.FullName, "sloped-recovery");
            string[] command = ["image", "recover-sloped-body", page, alternate, "--image", image];
            Assert.Equal(0, Program.Main(command));
            Assert.False(Directory.Exists(alternate));
            Assert.Equal(0, Program.Main([.. command, "--trim-facing-leaf"]));
            Assert.False(Directory.Exists(alternate));
            Assert.Equal(1, Program.Main([.. command, "--trim-facing-leaf", "--trim-facing-leaf"]));

            string labeled = File.ReadAllText(page).Replace("</TextLine>",
                "<TextEquiv><Unicode>Review</Unicode></TextEquiv></TextLine>", StringComparison.Ordinal);
            File.WriteAllText(page, labeled);
            Assert.Equal(1, Program.Main(command));
            Assert.False(Directory.Exists(alternate));

            Directory.CreateDirectory(alternate);
            string marker = Path.Combine(alternate, "existing.txt");
            File.WriteAllText(marker, "existing layout");
            Assert.Equal(1, Program.Main(command));
            Assert.Equal("existing layout", File.ReadAllText(marker));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Facing_leaf_option_without_a_gutter_preserves_successful_recovery_artifacts()
    {
        var directory = Directory.CreateTempSubdirectory("lt-facing-leaf-");
        try
        {
            string image = Path.Combine(directory.FullName, "body.png");
            using (var bitmap = new SKBitmap(600, 800))
            {
                using var canvas = new SKCanvas(bitmap);
                canvas.Clear(SKColors.White);
                using var pen = new SKPaint { Color = SKColors.Black, StrokeWidth = 7 };
                for (int row = 0; row < 25; row++)
                {
                    int y = 85 + 24 * row;
                    canvas.DrawLine(50, y + 10, 550, y - 10, pen);
                }
                using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
                using var target = File.Create(image);
                encoded.SaveTo(target);
            }

            string page = Path.Combine(directory.FullName, "input.page.xml");
            (int Top, int Bottom)[] fused = [(120, 193), (252, 328), (605, 685)];
            var rows = Enumerable.Range(0, 12).Select(i => (Top: 76 + 48 * i, Bottom: 94 + 48 * i)).Concat(fused);
            string lines = string.Join('\n', rows.Select((row, i) =>
            {
                var (top, bottom) = row;
                return $"<TextLine id=\"row-{i}\"><Coords points=\"50,{top} 550,{top} 550,{bottom} 50,{bottom}\"/></TextLine>";
            }));
            string original = $$"""
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="body.png" imageWidth="600" imageHeight="800">
                    <TextRegion id="body"><Coords points="0,0 600,0 600,800 0,800"/>
                      {{lines}}
                    </TextRegion>
                  </Page>
                </PcGts>
                """;
            File.WriteAllText(page, original);
            string ordinary = Path.Combine(directory.FullName, "ordinary");
            string trim = Path.Combine(directory.FullName, "optional");

            Assert.Equal(0, Program.Main(["image", "recover-sloped-body", page, ordinary, "--image", image]));
            Assert.Equal(0, Program.Main(["image", "recover-sloped-body", page, trim, "--image", image, "--trim-facing-leaf"]));

            Assert.Equal(original, File.ReadAllText(page));
            Assert.Equal(["layout.page.xml", "slopes.json"], Directory.GetFiles(trim).Select(Path.GetFileName).Order());
            foreach (string file in new[] { "layout.page.xml", "slopes.json" })
                Assert.Equal(File.ReadAllBytes(Path.Combine(ordinary, file)), File.ReadAllBytes(Path.Combine(trim, file)));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static string Manifest(string rows) =>
        $"{{\"schemaVersion\":1,\"imageSha256\":\"{ImageChecksum.Digest}\",\"pageSha256\":\"{PageDigest}\"," +
        $"\"imageWidth\":80,\"imageHeight\":90,\"lines\":[{rows}]}}";

    private sealed class TestManifest : IDisposable
    {
        internal string Path { get; } = System.IO.Path.GetTempFileName();

        internal TestManifest(string json) => File.WriteAllText(Path, json);

        internal LocalSlopeManifest? Read() => LocalSlopeManifest.ReadOption(
            ["image", "ocr", "page.xml", "out.json", "--package", "nomikos", LocalSlopeManifest.Option, Path]);

        public void Dispose() => File.Delete(Path);
    }
}
