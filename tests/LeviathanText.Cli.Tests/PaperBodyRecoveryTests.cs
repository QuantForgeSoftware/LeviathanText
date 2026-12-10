using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class PaperBodyRecoveryTests
{
    [Fact]
    public void Emits_source_polygons_and_bound_baselines_without_overwriting_sources()
    {
        using var f = new Fixture();
        string original = File.ReadAllText(f.Page);
        Assert.Equal(0, Program.Main(f.Args));
        var decision = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Output, "decision.json")))!;
        Assert.Equal("adopted", decision["status"]!.GetValue<string>());
        Assert.Equal(28, decision["outputLines"]!.GetValue<int>());
        Assert.Equal("paper-supported-source-geometry-v4", decision["method"]!.GetValue<string>());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(f.Image))), decision["sourceImageSha256"]!.GetValue<string>());
        var xml = XDocument.Load(Path.Combine(f.Output, "layout.page.xml"));
        Assert.Equal(28, xml.Descendants().Count(e => e.Name.LocalName == "Baseline"));
        Assert.True(File.Exists(Path.Combine(f.Output, "baselines.json")));
        Assert.Equal(original, File.ReadAllText(f.Page));
        Assert.Equal(1, Program.Main(f.Args));
    }

    [Fact]
    public void Rejects_wrong_frame_and_records_blank_abstention()
    {
        using var f = new Fixture();
        string original = File.ReadAllText(f.Page);
        File.WriteAllText(f.Page, original.Replace("imageWidth=\"600\"", "imageWidth=\"599\""));
        Assert.Equal(1, Program.Main(f.Args)); Assert.False(Directory.Exists(f.Output));
        File.WriteAllText(f.Page, original);
        using var blank = new SKBitmap(600, 800); blank.Erase(SKColors.White);
        using var png = blank.Encode(SKEncodedImageFormat.Png, 100); File.WriteAllBytes(f.Image, png.ToArray());
        Assert.Equal(0, Program.Main(f.Args));
        var decision = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Output, "decision.json")))!;
        Assert.Equal("abstained", decision["status"]!.GetValue<string>());
        Assert.False(File.Exists(Path.Combine(f.Output, "layout.page.xml")));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "paper-cli-" + Guid.NewGuid().ToString("N"));
        public string Page => Path.Combine(_root, "source.page.xml");
        public string Image => Path.Combine(_root, "source.png");
        public string Output => Path.Combine(_root, "recovered");
        public string[] Args => ["--store", Path.Combine(_root, "unused.db"), "image", "recover-paper-body", Page, Output, "--image", Image];
        public Fixture()
        {
            Directory.CreateDirectory(_root);
            using var bitmap = new SKBitmap(600, 800);
            using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.AntiqueWhite);
            using var ink = new SKPaint { Color = SKColors.Black, StrokeWidth = 6 };
            for (int row = 0; row < 28; row++)
                for (int x = 75; x < 515; x += 22)
                    canvas.DrawLine(x, 96 + 22 * row - .078f * (x - 300), x + 17, 96 + 22 * row - .078f * (x + 17 - 300), ink);
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100); File.WriteAllBytes(Image, png.ToArray());
            var rectangles = Enumerable.Range(0, 28).Where(i => i % 2 == 0 || i == 3)
                .Select(i => new SKRectI(45, 86 + 22 * i, 552, 106 + 22 * i)).Append(new SKRectI(45, 150, 552, 260));
            string rows = string.Concat(rectangles.Select((r, i) => $"<TextLine id=\"old{i}\"><Coords points=\"{r.Left},{r.Top} {r.Right},{r.Top} {r.Right},{r.Bottom} {r.Left},{r.Bottom}\"/></TextLine>"));
            File.WriteAllText(Page, $"<PcGts xmlns=\"http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15\"><Page imageFilename=\"source.png\" imageWidth=\"600\" imageHeight=\"800\"><TextRegion id=\"body\"><Coords points=\"45,70 552,70 552,730 45,730\"/>{rows}</TextRegion></Page></PcGts>");
        }
        public void Dispose() => Directory.Delete(_root, true);
    }
}
