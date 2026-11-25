using System.IO.Compression;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;
using UglyToad.PdfPig;

namespace LeviathanText.Application.Tests;

public sealed class SearchablePdfFrameLocalTests
{
    private static readonly Checksum GeneratedUnknown = new() { Algorithm = "unavailable", Digest = "generated" };

    [Theory]
    [InlineData("surface", true, "ordinary")]
    [InlineData("surface", false, "ordinary")]
    [InlineData("project", true, "ordinary")]
    [InlineData("project", false, "ordinary")]
    [InlineData("bundle", true, "ordinary")]
    [InlineData("bundle", false, "ordinary")]
    [InlineData("project", false, "duplicate-secondary")]
    [InlineData("project", false, "carrier-collision")]
    public void Pdf_keeps_positioned_text_and_dimensions_local_to_its_primary_frame(
        string route, bool knownDimensions, string frameClaims)
    {
        var directory = Directory.CreateTempSubdirectory("lt-pdf-frame-");
        try
        {
            var image = Path.Combine(directory.FullName, "primary.png");
            using var raster = new SKBitmap(200, 120);
            raster.Erase(SKColors.White);
            using var encoded = raster.Encode(SKEncodedImageFormat.Png, 100);
            var pixels = encoded.ToArray();
            File.WriteAllBytes(image, pixels);

            var generated = Project(image, ImageDecoder.ChecksumOf(pixels), knownDimensions, frameClaims);
            var canonical = NativeJson.Save(generated);
            var surface = generated.Objects[0].Surfaces[0];
            var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));
            byte[] pdf;
            var expectedLoss = frameClaims == "carrier-collision" ? 2 : 1;
            bool exactOtherFrameLoss;
            if (route == "bundle")
            {
                var zip = Path.Combine(directory.FullName, "generated.zip");
                ProjectBundle.Export(generated, zip);
                using var archive = ZipFile.OpenRead(zip);
                var prefix = $"surfaces/{surface.Id}";
                using var stream = archive.GetEntry($"{prefix}/searchable.pdf")!.Open();
                using var output = new MemoryStream();
                stream.CopyTo(output);
                pdf = output.ToArray();
                using var loss = new StreamReader(archive.GetEntry($"{prefix}/searchable-pdf-loss.txt")!.Open());
                exactOtherFrameLoss = loss.ReadToEnd().Contains($"different-frame-lines={expectedLoss} (", StringComparison.Ordinal);
                using var native = new StreamReader(archive.GetEntry("project.json")!.Open());
                Assert.Equal(canonical, native.ReadToEnd());
            }
            else
            {
                var result = route == "surface" ? interchange.ExportSearchablePdf(generated, surface.Id)
                    : interchange.ExportSearchablePdfProject(generated, "Generated frames");
                pdf = result.Pdf;
                exactOtherFrameLoss = result.Report.Entries.Where(entry => entry.Category == "different-frame-lines")
                    .Select(entry => entry.Count).SequenceEqual([expectedLoss]);
            }

            using var document = PdfDocument.Open(pdf);
            Assert.Equal(1, document.NumberOfPages);
            var page = document.GetPage(1);
            var actual = (Width: (double)page.Width, Height: (double)page.Height,
                Primary: page.Text.Contains("PRIMARY", StringComparison.Ordinal),
                Secondary: page.Text.Contains("OTHER", StringComparison.Ordinal),
                Unknown: page.Text.Contains("LEGACY", StringComparison.Ordinal),
                Carrier: page.Text.Contains("CARRIER", StringComparison.Ordinal), Loss: exactOtherFrameLoss);
            Assert.Equal((knownDimensions ? 48d : 29d, knownDimensions ? 29d : 15d, true, false, true, frameClaims != "carrier-collision", true), actual);
            Assert.Equal(canonical, NativeJson.Save(generated));
            Assert.Equal(pixels, File.ReadAllBytes(image));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Project_text_only_keeps_existing_no_capture_geometry()
    {
        var generated = Project("", GeneratedUnknown, knownDimensions: false);
        var obj = generated.Objects[0];
        var surface = obj.Surfaces[0] with { Captures = [] };
        generated = generated with { Objects = [obj with { Surfaces = [surface] }] };
        var result = new InterchangeService(new ProjectService(new InMemoryStore()))
            .ExportSearchablePdfProject(generated, "Generated text only");
        using var document = PdfDocument.Open(result.Pdf);
        Assert.Equal(1, document.NumberOfPages);
        Assert.Contains("OTHER", document.GetPage(1).Text, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Report.Entries, entry => entry.Category == "different-frame-lines");
    }

    private static NativeProject Project(string image, Checksum digest, bool knownDimensions, string frameClaims = "ordinary")
    {
        var sample = SampleProjectBuilder.Build();
        var obj = sample.Objects[0];
        var surface = obj.Surfaces[0];
        var primary = surface.Captures[0] with
        {
            ImageLocation = image, WidthPx = knownDimensions ? 200 : null, HeightPx = knownDimensions ? 120 : null,
            Frame = new CoordinateFrame { ImageRef = new(EntityKind.Derivative, "primary"), ImageChecksum = digest },
        };
        var secondary = primary with
        {
            Id = new(EntityKind.Capture, "secondary"), ImageLocation = "",
            Frame = new CoordinateFrame { ImageRef = new(EntityKind.Derivative, "secondary"), ImageChecksum = GeneratedUnknown },
        };
        var region = surface.Regions[0] with { FrameRef = primary.Frame.ImageRef };
        (NativeLine Line, TextRevision Revision) Row(string name, EntityId frame, int left, int top, int right, int bottom)
        {
            var lineId = new EntityId(EntityKind.Line, name);
            var revisionId = new EntityId(EntityKind.TranscriptionRevision, name);
            return (
                new NativeLine
                {
                    Id = lineId, RegionId = region.Id, FrameRef = frame, DiplomaticRevisionId = revisionId,
                    Polygon = [new(left, top), new(right, top), new(right, bottom), new(left, bottom)],
                },
                new TextRevision
                {
                    Id = revisionId, ScopeId = lineId, Layer = TextLayer.L1Diplomatic,
                    Text = name.ToUpperInvariant(), CreatedAt = DateTimeOffset.UnixEpoch,
                    Author = new AgentRef { Id = "generated", IsModel = false },
                });
        }
        var rows = new[]
        {
            Row("primary", primary.Frame.ImageRef, 10, 10, 100, 35),
            Row("carrier", primary.Id, 45, 35, 120, 52),
            Row("legacy", new EntityId(EntityKind.Capture, "unresolved"), 10, 40, 120, 60),
            Row("other", secondary.Frame.ImageRef, 110, 65, 190, 100),
        };
        NativeCapture[] captures = frameClaims switch
        {
            "duplicate-secondary" => [primary, secondary, secondary with { Id = new(EntityKind.Capture, "duplicate") }],
            "carrier-collision" =>
            [
                primary, secondary, secondary with
                {
                    Id = new(EntityKind.Capture, "carrier-collision"),
                    Frame = secondary.Frame with { ImageRef = primary.Id },
                },
            ],
            _ => [primary, secondary],
        };
        surface = surface with
        {
            Captures = captures, Regions = [region],
            Lines = rows.Select(row => row.Line).ToArray(), Revisions = rows.Select(row => row.Revision).ToArray(),
            Annotations = [],
        };
        return sample with { Objects = [obj with { Surfaces = [surface] }] };
    }
}
