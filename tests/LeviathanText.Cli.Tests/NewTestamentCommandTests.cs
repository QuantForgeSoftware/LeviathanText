using System.Text.Json;
using LeviathanText.Cli;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class NewTestamentCommandTests
{
    private const string Reading = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";

    [Fact]
    public void Standalone_lookup_returns_exact_supplied_text_without_opening_a_store()
    {
        var work = Directory.CreateTempSubdirectory("new-testament-");
        using var output = new StringWriter();
        var previous = Console.Out;
        try
        {
            string source = Path.Combine(work.FullName, "reading.txt");
            string store = Path.Combine(work.FullName, "workspace.db");
            File.WriteAllText(source, Reading + "\r\n");
            Console.SetOut(output);
            Assert.Equal(0, Program.Main(["--store", store, "new-testament", "identify", source]));
            using var json = JsonDocument.Parse(output.ToString());
            Assert.Equal(Reading + "\r\n", json.RootElement.GetProperty("text").GetString());
            var passage = json.RootElement.GetProperty("newTestament");
            Assert.Equal("supplied", passage.GetProperty("reading").GetString());
            Assert.Equal("John 1:18", passage.GetProperty("match").GetProperty("start").GetString());
            Assert.False(File.Exists(store));
            string reference = Path.Combine(work.FullName, "reference.tsv");
            File.WriteAllText(reference, "John\t1\t18\t" + Reading + "\n");
            output.GetStringBuilder().Clear();
            Assert.Equal(0, Program.Main(["new-testament", "identify", source, "--reference", reference, "--reference-name", "Custom fixture"]));
            using var custom = JsonDocument.Parse(output.ToString());
            Assert.Equal(Reading + "\r\n", custom.RootElement.GetProperty("text").GetString());
            Assert.Equal("Custom fixture", custom.RootElement.GetProperty("newTestament").GetProperty("reference").GetString());
            Assert.Empty(custom.RootElement.GetProperty("newTestament").GetProperty("match").GetProperty("variants").EnumerateArray());
            Assert.Equal(1, Program.Main(["new-testament", "identify", source, "--reference", reference]));

        }
        finally
        {
            Console.SetOut(previous);
            work.Delete(recursive: true);
        }
    }

    [Fact]
    public void Ocr_annotation_uses_the_selected_reference_and_requires_opt_in()
    {
        var reference = LeviathanText.Application.NewTestamentReference.FromTsv("Fixture", "John\t1\t18\t" + Reading + "\n");
        var result = NewTestamentCommand.AnnotateOcr([Reading], reference);
        Assert.Equal("Fixture", result.GetProperty("reference").GetString());
        Assert.Equal(reference.Sha256, result.GetProperty("referenceSha256").GetString());
        Assert.Empty(result.GetProperty("match").GetProperty("variants").EnumerateArray());
        Assert.Throws<ArgumentException>(() => NewTestamentCommand.ReadOcrOptions(["image", "ocr", "in.png", "out.json", "--reference", "base.tsv"], "json"));
    }

    [Fact]
    public void Page_OCR_only_adds_variant_metadata_when_requested()
    {
        var work = Directory.CreateTempSubdirectory("new-testament-ocr-");
        try
        {
            using var image = new SKBitmap(100, 30);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(work.FullName, "page.png"), png.ToArray());
            string page = Path.Combine(work.FullName, "page.xml");
            File.WriteAllText(page, """
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="page.png" imageWidth="100" imageHeight="30">
                    <TextRegion id="body"><Coords points="0,0 100,0 100,30 0,30"/>
                      <TextLine id="line"><Coords points="5,4 95,4 95,23 5,23"/></TextLine>
                    </TextRegion>
                  </Page>
                </PcGts>
                """);
            string output = Path.Combine(work.FullName, "output.json");
            string[] args = ["image", "ocr", page, output, "--format", "json"];
            Assert.Equal(0, Program.ImageOcrXml(args, _ => new FixedReading()));
            using var ordinary = JsonDocument.Parse(File.ReadAllText(output));
            Assert.False(ordinary.RootElement.TryGetProperty("newTestament", out _));

            Assert.Equal(0, Program.ImageOcrXml([.. args[..4], "--new-testament"], _ => new FixedReading()));
            using var contextual = JsonDocument.Parse(File.ReadAllText(output));
            Assert.Equal(ordinary.RootElement.GetProperty("lines").GetRawText(), contextual.RootElement.GetProperty("lines").GetRawText());
            var match = contextual.RootElement.GetProperty("newTestament").GetProperty("match");
            Assert.Equal("John 1:18", match.GetProperty("start").GetString());
            Assert.Equal("θεὸς", match.GetProperty("variants")[0].GetProperty("observed").GetString());
            Assert.Throws<ArgumentException>(() => Program.ImageOcrXml([.. args[..^1], "text", "--new-testament"],
                _ => throw new InvalidOperationException("OCR cannot start with an invalid output format.")));
        }
        finally { work.Delete(recursive: true); }
    }

    private sealed class FixedReading : IOcrLineModel, IOcrLineBatch
    {
        public string ModelName => "generated";
        public string DeclaredName => ModelName;
        public string? Attribution => null;
        public string InputContractHash => "generated";
        public string TransformDescription => "generated";
        public string Version(string legacyFallback) => legacyFallback;
        public void RequireStandardGeometry() { }
        public void Dispose() { }
        public IOcrLineBatch StartBatch(CancellationToken cancellation = default) => this;
        public void Add(SKBitmap crop) { }
        public IReadOnlyList<RecognitionResult> Complete() => [new(Reading, [], [])];
    }
}
