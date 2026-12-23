using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class ImageOcrConfidenceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ocr-confidence-").FullName;
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static TheoryData<string, string> ConfidenceCases
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var route in new[] { "line", "segment", "page", "alto" })
                foreach (var confidence in new[] { "mixed", "unknown", "empty", "empty-text" })
                    cases.Add(route, confidence);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(ConfidenceCases))]
    public void Json_confidence_is_opt_in_and_averages_only_known_graphemes(string route, string confidence)
    {
        var args = CreateArgs(route, "json");
        var result = Reading(confidence);
        Assert.Equal(0, Program.ImageOcr(args, _ => new FixedReading(result)));
        var ordinary = File.ReadAllText(args[3]);
        using (var json = JsonDocument.Parse(ordinary))
        {
            var lines = json.RootElement.GetProperty("lines");
            Assert.NotEmpty(lines.EnumerateArray());
            foreach (var line in lines.EnumerateArray())
            {
                Assert.Equal(["bbox", "text"], line.EnumerateObject().Select(property => property.Name));
                Assert.Equal(result.Text, line.GetProperty("text").GetString());
                Assert.Equal(4, line.GetProperty("bbox").GetArrayLength());
            }
        }

        Assert.Equal(0, Program.ImageOcr([.. args, "--include-confidence"], _ => new FixedReading(result)));
        var enriched = JsonNode.Parse(File.ReadAllText(args[3]))!.AsObject();
        foreach (var node in enriched["lines"]!.AsArray())
        {
            var line = node!.AsObject();
            Assert.Equal(["bbox", "text", "confidence", "confidenceCount"], line.Select(property => property.Key));
            Assert.Equal(confidence == "mixed" ? 3 : 0, line["confidenceCount"]!.GetValue<int>());
            if (confidence == "mixed")
                Assert.Equal(0.5, line["confidence"]!.GetValue<double>(), 12);
            else
                Assert.Null(line["confidence"]); // Must be an explicit JSON null, not an omitted field.
            line.Remove("confidence");
            line.Remove("confidenceCount");
        }
        // Everything except the two opt-in fields must retain the byte-for-byte default contract.
        Assert.Equal(ordinary, enriched.ToJsonString(Indented));
        Assert.Equal(0, Program.ImageOcr(args, _ => new FixedReading(result)));
        Assert.Equal(ordinary, File.ReadAllText(args[3]));
    }

    [Theory]
    [InlineData("line", "text")]
    [InlineData("line", "page")]
    [InlineData("segment", "alto")]
    [InlineData("segment", "text")]
    [InlineData("page", "text")]
    [InlineData("alto", "text")]
    public void Non_json_confidence_is_rejected_before_opening_models_or_writing(string route, string format)
    {
        var args = CreateArgs(route, format);
        File.WriteAllText(args[3], "preserve existing output");
        var error = Assert.Throws<ArgumentException>(() => Program.ImageOcr(
            [.. args, "--include-confidence"],
            _ => throw new InvalidOperationException("No model should be loaded.")));
        Assert.Equal("--include-confidence requires --format json.", error.Message);
        Assert.Equal("preserve existing output", File.ReadAllText(args[3]));
    }

    [Theory]
    [InlineData("line")]
    [InlineData("page")]
    [InlineData("alto")]
    public void Default_text_output_stays_text_without_confidence(string route)
    {
        var args = CreateArgs(route, "text");
        Assert.Equal(0, Program.ImageOcr(args, _ => new FixedReading(Reading("mixed"))));
        Assert.Equal("αβγ" + Environment.NewLine, File.ReadAllText(args[3]));
        // JSON must be explicitly selected; the option must not silently change text defaults.
        var error = Assert.Throws<ArgumentException>(() => Program.ImageOcr(
            [.. args[..^2], "--include-confidence"], _ => new FixedReading(Reading("mixed"))));
        Assert.Contains("--format json", error.Message);
    }

    [Theory]
    [InlineData("segment")]
    [InlineData("page")]
    [InlineData("alto")]
    public void Empty_line_selection_serializes_an_empty_array(string route)
    {
        var args = CreateArgs(route, "json");
        Assert.Equal(0, Program.ImageOcr(
            [.. args, "--target-leaf-right", ".0001", "--include-confidence"],
            _ => new FixedReading(Reading("mixed"))));
        using var json = JsonDocument.Parse(File.ReadAllText(args[3]));
        Assert.Empty(json.RootElement.GetProperty("lines").EnumerateArray());
    }

    private string[] CreateArgs(string route, string format)
    {
        var image = Path.Combine(_root, "page.jpg");
        using (var bitmap = new SKBitmap(180, 100))
        {
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black };
            for (int i = 0; i < 3; i++)
                canvas.DrawRect(new SKRect(15, 15 + i * 25, 165, 23 + i * 25), paint);
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
            File.WriteAllBytes(image, encoded.ToArray());
        }
        var output = Path.Combine(_root, "output." + format);
        if (route is "line" or "segment")
            return ["image", "ocr", image, output, "--mode", route, "--format", format];

        var xml = Path.Combine(_root, route + ".xml");
        File.WriteAllText(xml, route == "page" ? """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="page.jpg" imageWidth="180" imageHeight="100">
                <TextRegion id="body"><Coords points="0,0 180,0 180,100 0,100"/>
                  <TextLine id="line"><Coords points="15,15 165,15 165,23 15,23"/></TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """ : """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="180" HEIGHT="100"><PrintSpace HPOS="0" VPOS="0" WIDTH="180" HEIGHT="100">
                <TextBlock ID="body" HPOS="0" VPOS="0" WIDTH="180" HEIGHT="100">
                  <TextLine ID="line" HPOS="15" VPOS="15" WIDTH="150" HEIGHT="8"/>
                </TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """);
        return ["image", "ocr", xml, output, "--image", image, "--format", format];
    }

    private static RecognitionResult Reading(string kind)
    {
        static GraphemeConfidence Known(int start, double value) =>
            new(start, start + 1, Confidence.Of(value, ConfidenceScale.RawModelProbability));
        return new(kind == "empty-text" ? "" : "αβγ", [], kind switch
        {
            "mixed" => [Known(0, 0), new(1, 2, Confidence.None), Known(2, 0.5), Known(3, 1)],
            "unknown" => [new(0, 1, Confidence.None), new(1, 2, Confidence.Of(double.NaN, ConfidenceScale.RawModelProbability))],
            _ => [],
        });
    }

    private sealed class FixedReading(RecognitionResult result) : IOcrLineModel, IOcrLineBatch
    {
        private int _count;
        public string ModelName => "generated";
        public string DeclaredName => ModelName;
        public string? Attribution => null;
        public string InputContractHash => "generated";
        public string TransformDescription => "generated";
        public string Version(string legacyFallback) => legacyFallback;
        public void RequireStandardGeometry() { }
        public void Dispose() { }
        public IOcrLineBatch StartBatch(CancellationToken cancellation = default) => this;
        public void Add(SKBitmap crop) => _count++;
        public IReadOnlyList<RecognitionResult> Complete() => Enumerable.Repeat(result, _count).ToArray();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
