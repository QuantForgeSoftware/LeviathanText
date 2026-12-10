using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class DenseBodyRecoveryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Emits_bound_machine_geometry_with_expanded_region_and_preserves_sources(bool isolated)
    {
        using var f = new Fixture(isolated);
        string sourceHash = f.Hash(f.Page), imageHash = f.Hash(f.Image);
        Assert.Equal(0, Program.Main(f.Args));
        string layout = Path.Combine(f.Output, "layout.page.xml");
        string manifestPath = Path.Combine(f.Output, "baselines.json");
        var decision = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Output, "decision.json")))!;
        Assert.Equal("adopted", decision["status"]!.GetValue<string>());
        Assert.Equal(isolated ? 21 : 48, decision["outputLines"]!.GetValue<int>());
        Assert.Equal(sourceHash, decision["sourcePageSha256"]!.GetValue<string>());
        Assert.Equal(imageHash, decision["sourceImageSha256"]!.GetValue<string>());
        Assert.Equal(sourceHash, f.Hash(f.Page)); Assert.Equal(imageHash, f.Hash(f.Image));
        var xml = XDocument.Load(layout);
        XNamespace ns = xml.Root!.Name.Namespace;
        var region = xml.Descendants(ns + "TextRegion").Single();
        var regionPoints = Points(region.Element(ns + "Coords")!);
        var linePoints = region.Elements(ns + "TextLine").SelectMany(l => Points(l.Element(ns + "Coords")!));
        Assert.All(linePoints, p =>
        {
            Assert.InRange(p.X, regionPoints.Min(p => p.X), regionPoints.Max(p => p.X));
            Assert.InRange(p.Y, regionPoints.Min(p => p.Y), regionPoints.Max(p => p.Y));
        });
        var checksum = new Checksum { Algorithm = "sha256", Digest = imageHash };
        string text = File.ReadAllText(layout);
        var page = PageXml.Import(text, new EntityId(EntityKind.Capture, "test"), checksum);
        var manifest = SuppliedBaselineManifest.ReadOption(["image", "ocr", layout, "unused.json", "--package", "unused-package", "--format", "json", "--rectify-supplied-baselines", manifestPath])!;
        Assert.Equal(isolated ? "isolated-strong-ink-body-v2" : "dense-body-adjacent-stripes-v1", manifest.GeneratedBy);
        Assert.Equal(isolated ? 21 : 48, manifest.Bind(text, f.Hash(layout), checksum, 1280, isolated ? 1510 : 1930, page, page.Lines).Count);
        Assert.Equal(1, Program.Main(f.Args));
        Assert.Equal(sourceHash, f.Hash(f.Page));
        Assert.False(File.Exists(f.Store));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Refuses_mismatched_frame_without_creating_output(bool isolated)
    {
        using var f = new Fixture(isolated);
        File.WriteAllText(f.Page, File.ReadAllText(f.Page).Replace("imageWidth=\"1280\"", "imageWidth=\"1279\""));
        Assert.Equal(1, Program.Main(f.Args)); Assert.False(Directory.Exists(f.Output));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Records_abstention_for_multiple_regions_without_replacing_geometry(bool isolated)
    {
        using var f = new Fixture(isolated);
        File.WriteAllText(f.Page, File.ReadAllText(f.Page).Replace("</Page>", "<TextRegion id=\"other\"><Coords points=\"1,1 10,1 10,10 1,10\"/></TextRegion></Page>"));
        Assert.Equal(0, Program.Main(f.Args));
        var decision = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Output, "decision.json")))!;
        Assert.Equal("abstained", decision["status"]!.GetValue<string>());
        Assert.False(File.Exists(Path.Combine(f.Output, "layout.page.xml")));
        Assert.False(File.Exists(Path.Combine(f.Output, "baselines.json")));
    }

    private static PointD[] Points(XElement element) => element.Attribute("points")!.Value.Split(' ')
        .Select(p => p.Split(',')).Select(p => new PointD(int.Parse(p[0]), int.Parse(p[1]))).ToArray();

    private sealed class Fixture : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "dense-cli-" + Guid.NewGuid().ToString("N"));
        public string Page => Path.Combine(_root, "source.page.xml");
        public string Image => Path.Combine(_root, "source.png");
        public string Output => Path.Combine(_root, "recovered");
        public string Store => Path.Combine(_root, "unused.db");
        private readonly bool _isolated;
        public string[] Args => ["--store", Store, "image", _isolated ? "recover-isolated-body" : "recover-dense-body", Page, Output, "--image", Image];
        public Fixture(bool isolated = false)
        {
            _isolated = isolated;
            Directory.CreateDirectory(_root);
            using var bitmap = new SKBitmap(1280, 1930);
            using var canvas = new SKCanvas(bitmap); canvas.Clear(new SKColor(235, 225, 205));
            using var paint = new SKPaint { Color = new SKColor(70, 50, 30) };
            for (int row = 0; row < 48; row++)
                for (int x = 210; x < 1170; x += 11)
                    canvas.DrawRect(x, (float)(190 + 29 * row + 19 * Math.Sin((x - 210) / 960.0 * Math.PI) + .025 * (x - 690)) - 3, 8, 6, paint);
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Image, encoded.ToArray());
            File.WriteAllText(Page, """
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15"><Page imageFilename="source.png" imageWidth="1280" imageHeight="1930"><TextRegion id="body"><Coords points="210,180 1170,180 1170,220 210,220"/><TextLine id="old"><Coords points="210,180 1170,180 1170,220 210,220"/></TextLine></TextRegion></Page></PcGts>
                """);
            if (isolated)
            {
                using var body = new SKBitmap(1280, 1510);
                using var c = new SKCanvas(body); c.Clear(new SKColor(240, 240, 240));
                paint.Color = new SKColor(20, 20, 20);
                for (int row = 0; row < 21; row++)
                    for (int x = 440; x < 1100; x += 16)
                        c.DrawRect(x, (float)(230 + row * 46 + 5 * Math.Sin(x / 210.0)) - 9, 10, 18, paint);
                using var png = body.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Image, png.ToArray());
                string rows = string.Concat(Enumerable.Range(0, 20).Select(i =>
                    $"<TextLine id=\"old{i}\"><Coords points=\"10,{180 + 46 * i} 1240,{180 + 46 * i} 1240,{220 + 46 * i} 10,{220 + 46 * i}\"/></TextLine>"));
                File.WriteAllText(Page, $"<PcGts xmlns=\"http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15\"><Page imageFilename=\"source.png\" imageWidth=\"1280\" imageHeight=\"1510\"><TextRegion id=\"body\"><Coords points=\"10,180 1240,180 1240,220 10,220\"/>{rows}</TextRegion></Page></PcGts>");
            }
        }
        public string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
        public void Dispose() => Directory.Delete(_root, true);
    }
}
