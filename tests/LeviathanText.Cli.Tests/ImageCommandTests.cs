using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using LeviathanText.Layout;
using LeviathanText.Recognition;
using LeviathanText.Training;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

/// <summary>
/// Process-level contracts for the image-only CLI commands. These exercise the same
/// entry point as the installed wrapper and assert file output, not just helper methods.
/// </summary>
public sealed class ImageCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lt-cli-tests", Guid.NewGuid().ToString("N"));

    private readonly string? _originalNeonDirectory = Environment.GetEnvironmentVariable("LEVIATHAN_NEON_CONFIG_DIR");

    public ImageCommandTests()
    {
        Directory.CreateDirectory(_root);
        Environment.SetEnvironmentVariable("LEVIATHAN_NEON_CONFIG_DIR", PathOf("neon"));
    }

    private string PathOf(string name) => Path.Combine(_root, name);

    private int Run(params string[] args) =>
        LeviathanText.Cli.Program.Main(["--store", PathOf("store.db"), .. args]);

    [Fact]
    public void Binarize_color_writes_black_and_white_png()
    {
        var input = PathOf("color.png");
        var output = PathOf("bw.png");
        using (var bitmap = new SKBitmap(48, 24))
        {
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(new SKColor(160, 30, 30));
            using var paint = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(new SKRect(4, 8, 44, 16), paint);
            SavePng(bitmap, input);
        }

        Assert.Equal(0, Run("image", "binarize", input, output));

        using var result = SKBitmap.Decode(output);
        Assert.NotNull(result);
        foreach (var pixel in result.Pixels)
            Assert.True(pixel.Red is 0 or 255 && pixel.Green is 0 or 255 && pixel.Blue is 0 or 255,
                $"non-B/W pixel {pixel}");
    }

    [Fact]
    public void Binarize_already_bw_image_keeps_dimensions_and_values()
    {
        var input = PathOf("bw-input.png");
        var output = PathOf("bw-output.png");
        using (var bitmap = new SKBitmap(20, 10))
        {
            bitmap.Erase(SKColors.White);
            for (int y = 3; y < 7; y++)
                for (int x = 2; x < 18; x++)
                    bitmap.SetPixel(x, y, SKColors.Black);
            SavePng(bitmap, input);
        }

        Assert.Equal(0, Run("image", "binarize", input, output));

        using var source = SKBitmap.Decode(input);
        using var result = SKBitmap.Decode(output);
        Assert.Equal(source.Width, result.Width);
        Assert.Equal(source.Height, result.Height);
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                Assert.Equal(source.GetPixel(x, y), result.GetPixel(x, y));
    }

    [Fact]
    public void Segment_json_reports_baselines_and_requested_direction()
    {
        var input = PathOf("page.png");
        var output = PathOf("lines.json");
        WritePageWithBars(input);

        Assert.Equal(0, Run("image", "segment", input, output, "--format", "json", "--direction", "horizontal-rl"));

        using var json = JsonDocument.Parse(File.ReadAllText(output));
        var root = json.RootElement;
        Assert.Equal("bbox", root.GetProperty("type").GetString());
        Assert.Equal("horizontal-rl", root.GetProperty("text_direction").GetString());
        Assert.True(root.GetProperty("lines").GetArrayLength() > 0);
        Assert.Equal(input, Path.Combine(_root, root.GetProperty("image").GetString()!));
    }

    [Fact]
    public void Segment_page_and_alto_write_parseable_output()
    {
        var input = PathOf("page-formats.png");
        var page = PathOf("lines.page.xml");
        var alto = PathOf("lines.alto.xml");
        WritePageWithBars(input);

        Assert.Equal(0, Run("image", "segment", input, page, "--format", "page"));
        Assert.Equal(0, Run("image", "segment", input, alto, "--format", "alto"));

        var pageText = File.ReadAllText(page);
        Assert.Contains("PcGts", pageText);
        Assert.Contains("TextLine", pageText);
        var altoText = File.ReadAllText(alto);
        Assert.Contains("alto", altoText.ToLowerInvariant());
        Assert.Contains("TextLine", altoText);
    }

    [Fact]
    public void Segment_rejects_a_color_page_unless_it_is_binarized_first()
    {
        var input = PathOf("color-page.png");
        using (var bitmap = new SKBitmap(48, 24))
        {
            bitmap.Erase(new SKColor(180, 30, 30));
            SavePng(bitmap, input);
        }

        Assert.NotEqual(0, Run("image", "segment", input, PathOf("color-lines.json")));
    }

    [Fact]
    public void Image_commands_refuse_to_overwrite_the_source()
    {
        var input = PathOf("overwrite.png");
        WritePageWithBars(input);

        Assert.Equal(1, Run("image", "binarize", input, input));
        Assert.Equal(1, Run("image", "segment", input, input));
    }

    [Fact]
    public void Dewarp_writes_target_height_and_rejects_color()
    {
        var input = PathOf("dewarp.png");
        var output = PathOf("dewarped.png");
        using (var bitmap = new SKBitmap(100, 40))
        {
            bitmap.Erase(SKColors.White);
            for (int x = 0; x < 100; x++)
            {
                int center = 10 + x * 20 / 99;
                for (int y = center - 2; y <= center + 2; y++) bitmap.SetPixel(x, y, SKColors.Black);
            }
            SavePng(bitmap, input);
        }

        Assert.Equal(0, Run("image", "dewarp", input, output, "--height", "48"));
        using var result = SKBitmap.Decode(output);
        Assert.Equal(48, result.Height);

        var color = PathOf("dewarp-color.png");
        using (var bitmap = new SKBitmap(20, 20))
        {
            bitmap.Erase(new SKColor(180, 20, 20));
            SavePng(bitmap, color);
        }
        Assert.NotEqual(0, Run("image", "dewarp", color, PathOf("dewarp-color-out.png")));
    }

    [Fact]
    public void Missing_image_is_reported_as_a_nonzero_cli_failure()
    {
        Assert.NotEqual(0, Run("image", "binarize", PathOf("missing.png"), PathOf("out.png")));
    }

    [Fact]
    public void Ocr_line_mode_writes_text_from_a_verified_package()
    {
        var input = PathOf("ocr-line.png");
        var output = PathOf("ocr-line.txt");
        var package = CreatePackage();
        WritePageWithBars(input);

        Assert.Equal(0, Run("image", "ocr", input, output, "--package", package, "--mode", "line", "--format", "text"));
        Assert.True(File.Exists(output));
    }

    [Fact]
    public void Segment_layout_uses_guarded_writing_area_isolation_for_dark_surround()
    {
        using var bitmap = new SKBitmap(400, 300);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(20, 20, 20));
            using var paper = new SKPaint { Color = new SKColor(235, 232, 225) };
            using var ink = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(new SKRect(80, 10, 320, 290), paper);
            for (int i = 0; i < 5; i++)
                canvas.DrawRect(new SKRect(100, 40 + i * 50, 300, 50 + i * 50), ink);
        }

        var layout = Program.DetectSegmentLayout(bitmap);

        Assert.Contains(BodyProfileLineRecovery.WritingAreaIsolationMethod, layout.Method);
        Assert.Equal(5, layout.Lines.Count);
        Assert.All(layout.Lines, line => Assert.True(line.Left >= 80 && line.Right <= 320));
    }

    [Fact]
    public void Ocr_segment_mode_emits_line_records_and_page_formats()
    {
        var input = PathOf("ocr-segment.png");
        var jsonPath = PathOf("ocr.json");
        var pagePath = PathOf("ocr.page.xml");
        var altoPath = PathOf("ocr.alto.xml");
        var package = CreatePackage();
        WritePageWithBars(input);

        Assert.Equal(0, Run("image", "ocr", input, jsonPath, "--package", package, "--mode", "segment", "--format", "json"));
        using var json = JsonDocument.Parse(File.ReadAllText(jsonPath));
        Assert.Equal("ocr", json.RootElement.GetProperty("type").GetString());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(input))),
            json.RootElement.GetProperty("imageSha256").GetString());
        Assert.True(json.RootElement.GetProperty("lines").GetArrayLength() > 0);

        Assert.Equal(0, Run("image", "ocr", input, pagePath, "--package", package, "--mode", "segment", "--format", "page"));
        Assert.Equal(0, Run("image", "ocr", input, altoPath, "--package", package, "--mode", "segment", "--format", "alto"));
        var readings = json.RootElement.GetProperty("lines").EnumerateArray().Select(line => line.GetProperty("text").GetString()).ToArray();
        var page = XDocument.Load(pagePath);
        var alto = XDocument.Load(altoPath);
        Assert.Equal(readings, page.Descendants(page.Root!.Name.Namespace + "Unicode").Select(element => element.Value));
        Assert.Equal(readings, alto.Descendants(alto.Root!.Name.Namespace + "String").Select(element => (string?)element.Attribute("CONTENT")));
        var capture = new EntityId(EntityKind.Capture, "ocr");
        var checksum = new Checksum { Algorithm = "test", Digest = "image" };
        var pageImport = PageXml.Import(File.ReadAllText(pagePath), capture, checksum);
        var altoImport = AltoXml.Import(File.ReadAllText(altoPath), capture, checksum);
        foreach (var revisions in new[] { pageImport.Revisions, altoImport.Revisions })
        {
            Assert.Equal(readings.Length, revisions.Count);
            Assert.All(revisions, revision =>
            {
                Assert.Equal(TextLayer.L0RawRecognition, revision.Layer);
                Assert.True(revision.Author.IsModel);
                Assert.NotEmpty(revision.Author.ModelIdentity!);
            });
        }
        Assert.All(pageImport.Lines.Concat(altoImport.Lines), line => Assert.Null(line.DiplomaticRevisionId));
    }

    [Fact]
    public void Ocr_accepts_page_xml_input_and_honours_linetype()
    {
        var image = PathOf("xml-page.png");
        WritePageWithBars(image);
        var xml = PathOf("input.page.xml");
        File.WriteAllText(xml, """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="xml-page.png" imageWidth="180" imageHeight="100">
                <TextRegion id="r1"><Coords points="0,0 180,0 180,100 0,100"/>
                  <TextLine id="l1"><Coords points="15,15 165,15 165,23 15,23"/><Baseline points="15,23 165,23"/></TextLine>
                  <TextLine id="l2"><Coords points="15,40 165,40 165,48 15,48"/><Baseline points="15,48 165,48"/></TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """);
        var output = PathOf("xml-ocr.json");
        var package = CreatePackage();

        Assert.Equal(0, Run("image", "ocr", xml, output, "--package", package,
            "--linetype", "auto", "--format", "json"));
        using var json = JsonDocument.Parse(File.ReadAllText(output));
        Assert.Equal(2, json.RootElement.GetProperty("lines").GetArrayLength());
        Assert.Equal("auto", json.RootElement.GetProperty("linetype").GetString());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(image))),
            json.RootElement.GetProperty("imageSha256").GetString());

        Assert.Equal(0, Run("image", "ocr", xml, output, "--package", package,
            "--linetype", "baselines", "--format", "json"));
        using var baselineJson = JsonDocument.Parse(File.ReadAllText(output));
        Assert.Equal(2, baselineJson.RootElement.GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public void Segment_ocr_convenience_uses_detected_lines()
    {
        var input = PathOf("segment-ocr.png");
        var output = PathOf("segment-ocr.json");
        WritePageWithBars(input);

        Assert.Equal(0, Run("image", "segment-ocr", input, output,
            "--package", CreatePackage(), "--format", "json"));
        using var json = JsonDocument.Parse(File.ReadAllText(output));
        Assert.True(json.RootElement.GetProperty("lines").GetArrayLength() > 0);
        Assert.Equal("ocr", json.RootElement.GetProperty("type").GetString());
    }

    [Theory]
    [InlineData("--max-pixels")]
    [InlineData("--model")]
    [InlineData("--alternate-model")]
    [InlineData("--max-pixels -1")]
    [InlineData("--max-pixels 20000 --max-pixels 30000")]
    [InlineData("--model --isolate-writing-area")]
    [InlineData("--alternate-on-fused-slope")]
    [InlineData("--model missing-package --alternate-on-fused-slope")]
    public void Incomplete_or_invalid_layout_values_leave_the_fresh_surface_available(string options)
    {
        var image = PathOf("layout-input.png");
        WritePageWithBars(image);
        var capture = new EntityId(EntityKind.Capture, "generated");
        var surface = new EntityId(EntityKind.Surface, "generated");
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Layout flag test",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = surface,
                    Kind = "page",
                    Regions = [],
                    Lines = [],
                    Captures = [new NativeCapture
                    {
                        Id = capture,
                        Frame = new CoordinateFrame
                        {
                            ImageRef = capture,
                            ImageChecksum = new Checksum
                            {
                                Algorithm = "sha256",
                                Digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(image))),
                            },
                        },
                        ImageLocation = image,
                    }],
                }],
            }],
        };
        using var store = new LocalStore(PathOf("store.db"));
        var version = store.SaveProject(project);

        Assert.Equal(1, Run(["layout", "detect", project.Id.ToString(), surface.ToString(),
            "--isolate-writing-area", .. options.Split(' ')]));

        var unchanged = Assert.IsType<NativeProject>(store.LoadProject(project.Id));
        Assert.Equal(version, unchanged.Version);
        var unchangedSurface = Assert.Single(Assert.Single(unchanged.Objects).Surfaces);
        Assert.Empty(unchangedSurface.Regions);
        Assert.Empty(unchangedSurface.Lines);
    }

    [Fact]
    public void Page_ocr_layout_controls_preserve_retained_crops_and_promote_headers_stably()
    {
        WritePageWithBars(PathOf("leaf.png"));
        var input = PathOf("layout.page.xml");
        File.WriteAllText(input, """
            <?xml version="1.0" encoding="UTF-8"?>
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="leaf.png" imageWidth="180" imageHeight="100">
                <TextRegion id="r1"><Coords points="0,0 180,0 180,100 0,100"/>
                  <TextLine id="body"><Coords points="20,50 115,50 115,58 20,58"/><Baseline points="20,57 115,57"/></TextLine>
                  <TextLine id="header"><Coords points="22,5 45,5 45,13 22,13"/><Baseline points="22,12 45,12"/></TextLine>
                  <TextLine id="edge"><Coords points="144,63 175,63 175,71 144,71"/><Baseline points="144,70 175,70"/></TextLine>
                  <TextLine id="marginal-header"><Coords points="30,14 65,14 65,22 30,22"/><Baseline points="30,21 65,21"/></TextLine>
                  <TextLine id="crossing"><Coords points="120,21 177,21 177,29 120,29"/><Baseline points="120,28 177,28"/></TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """);
        var package = CreatePackage();
        var baseline = PathOf("original-layout.json");
        var selected = PathOf("selected-layout.json");
        Assert.Equal(0, Run("image", "ocr", input, baseline, "--package", package, "--format", "json"));
        Assert.Equal(0, Run("image", "ocr", input, selected, "--package", package, "--format", "json",
            "--target-leaf-right", ".8", "--header-top", ".25"));

        using var original = JsonDocument.Parse(File.ReadAllText(baseline));
        using var filtered = JsonDocument.Parse(File.ReadAllText(selected));
        Assert.False(original.RootElement.TryGetProperty("layoutSelection", out _));
        var before = original.RootElement.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal([20, 22, 144, 30, 120], before.Select(line => line.GetProperty("bbox")[0].GetInt32()));
        var after = filtered.RootElement.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal(new[] { before[1], before[3], before[0], before[4] }.Select(line => line.GetRawText()),
            after.Select(line => line.GetRawText()));
        var receipt = filtered.RootElement.GetProperty("layoutSelection");
        Assert.Equal(5, receipt.GetProperty("inputLines").GetInt32());
        Assert.Equal(4, receipt.GetProperty("selectedLines").GetInt32());
    }

    [Fact]
    public void Segment_ocr_layout_controls_report_selection_and_require_explicit_valid_fractions()
    {
        var input = PathOf("projection-leaf.png");
        WritePageWithBars(input);
        var selected = PathOf("projection-leaf.json");
        var rejected = PathOf("projection-rejected.json");
        var package = CreatePackage();
        Assert.Equal(0, Run("image", "segment-ocr", input, selected, "--package", package, "--format", "json",
            "--target-leaf-right", ".04", "--header-top", ".15"));
        using var result = JsonDocument.Parse(File.ReadAllText(selected));
        var receipt = result.RootElement.GetProperty("layoutSelection");
        Assert.True(receipt.GetProperty("inputLines").GetInt32() > 0);
        Assert.Equal(0, receipt.GetProperty("selectedLines").GetInt32());
        Assert.Equal(0, result.RootElement.GetProperty("lines").GetArrayLength());

        Assert.Equal(1, Run("image", "ocr", input, rejected, "--mode", "line", "--header-top", ".25"));
        Assert.Equal(1, Run("image", "segment-ocr", input, rejected, "--target-leaf-right", "NaN"));
        Assert.Equal(1, Run("image", "segment-ocr", input, rejected, "--target-leaf-right", ".2", "--target-leaf-right", ".3"));
        Assert.Equal(1, Run("image", "segment-ocr", input, rejected, "--header-top=0.2"));
        Assert.False(File.Exists(rejected));
    }

    [Fact]
    public void Guarded_segment_ocr_logs_candidate_confidence_selection()
    {
        var input = PathOf("guarded-segment.png");
        var output = PathOf("guarded-segment.json");
        WritePageWithBars(input);
        var package = CreatePackage();

        Assert.Equal(0, Run("image", "ocr", input, output, "--mode", "segment", "--format", "json",
            "--package", package, "--guarded-layout-recovery"));

        using var json = JsonDocument.Parse(File.ReadAllText(output));
        Assert.True(json.RootElement.GetProperty("lines").GetArrayLength() > 0);
        var receipt = json.RootElement.GetProperty("recoverySelection");
        Assert.Equal("guarded-layout-choice-v1", receipt.GetProperty("method").GetString());
        Assert.NotEmpty(receipt.GetProperty("chosen").GetString()!);
        Assert.True(receipt.GetProperty("confidenceGainThreshold").GetDouble() > 0);
        Assert.True(receipt.GetProperty("candidates").GetArrayLength() >= 1);
        Assert.True(receipt.GetProperty("candidates")[0].GetProperty("evaluated").GetBoolean());
        Assert.False(json.RootElement.TryGetProperty("layoutSelection", out _));
    }

    [Fact]
    public void Project_ocr_matches_cli_guarded_selection_geometry_order_text_and_crops()
    {
        var input = PathOf("project-guarded.png");
        var direct = PathOf("direct-guarded.json");
        WritePageWithBars(input);
        var package = CreatePackage();
        var imageSha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(input)));
        var captureId = new EntityId(EntityKind.Capture, "guard-cap");
        var surfaceId = new EntityId(EntityKind.Surface, "guard-surf");
        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "guard-col"),
            Name = "Guarded project comparison",
            Objects = [new NativeObject
            {
                Id = new EntityId(EntityKind.PhysicalObject, "guard-obj"),
                Surfaces = [new NativeSurface
                {
                    Id = surfaceId,
                    Kind = "page",
                    Regions = [],
                    Lines = [],
                    Captures = [new NativeCapture
                    {
                        Id = captureId,
                        Frame = new CoordinateFrame
                        {
                            ImageRef = captureId,
                            ImageChecksum = new Checksum { Algorithm = "sha256", Digest = imageSha },
                        },
                        ImageLocation = input,
                    }],
                }],
            }],
        };
        using (var store = new LocalStore(PathOf("store.db")))
            store.SaveProject(project);

        Assert.Equal(0, Run("image", "ocr", input, direct, "--mode", "segment", "--format", "json",
            "--package", package, "--guarded-layout-recovery"));
        Assert.Equal(0, Run("layout", "detect", project.Id.ToString(), surfaceId.ToString(), "--guarded-layout-recovery"));
        Assert.Equal(0, Run("recognize", "surface", project.Id.ToString(), surfaceId.ToString(),
            "--package", package, "--guarded-layout-recovery"));

        using var json = JsonDocument.Parse(File.ReadAllText(direct));
        using var storeAfter = new LocalStore(PathOf("store.db"));
        var savedSurface = storeAfter.LoadProject(project.Id)!.Objects[0].Surfaces[0];
        var directLines = json.RootElement.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal(directLines.Length, savedSurface.Lines.Count);
        using var cropSource = SKBitmap.Decode(input);
        for (int i = 0; i < directLines.Length; i++)
        {
            var bbox = directLines[i].GetProperty("bbox").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var line = savedSurface.Lines[i];
            Assert.Equal(new[] { (double)bbox[0], (double)bbox[1], (double)bbox[2], (double)bbox[3] },
                new[] { line.Polygon[0].X, line.Polygon[0].Y, line.Polygon[2].X, line.Polygon[2].Y });
            var revision = Assert.Single(savedSurface.Revisions,
                item => item.ScopeId == line.Id && item.Layer == TextLayer.L0RawRecognition);
            Assert.Equal(directLines[i].GetProperty("text").GetString(), revision.Text);
            var extracted = LeviathanText.Imaging.LineCropper.Extract(cropSource, [
                new SKPoint((float)bbox[0], bbox[1]), new SKPoint((float)bbox[2], bbox[1]),
                new SKPoint((float)bbox[2], bbox[3]), new SKPoint((float)bbox[0], bbox[3])]);
            Assert.Equal(64, extracted.DerivativeChecksum.Digest.Length);
        }
        Assert.Single(savedSurface.Regions);
        Assert.Equal(LayoutSource.Automatic, savedSurface.Regions[0].LayoutSource);
    }

    [Fact]
    public void Project_ocr_preserves_multi_region_column_layout_with_guarded_flag()
    {
        var input = PathOf("project-columns.png");
        WritePageWithBars(input);
        var package = CreatePackage();
        var imageSha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(input)));
        var captureId = new EntityId(EntityKind.Capture, "column-cap");
        var surfaceId = new EntityId(EntityKind.Surface, "column-surf");
        var left = new EntityId(EntityKind.Region, "left-col");
        var right = new EntityId(EntityKind.Region, "right-col");
        var frame = new CoordinateFrame
        {
            ImageRef = captureId,
            ImageChecksum = new Checksum { Algorithm = "sha256", Digest = imageSha },
        };
        NativeRegion ColumnRegion(EntityId id, double leftX, double rightX, int order) => new()
        {
            Id = id,
            FrameRef = captureId,
            LayoutSource = LayoutSource.Automatic,
            ReadingOrderIndex = order,
            Polygon = [new(leftX, 0), new(rightX, 0), new(rightX, 100), new(leftX, 100)],
        };
        NativeLine ColumnLine(string id, EntityId region, double leftX, double rightX) => new()
        {
            Id = new EntityId(EntityKind.Line, id),
            RegionId = region,
            FrameRef = captureId,
            Polygon = [new(leftX, 20), new(rightX, 20), new(rightX, 30), new(leftX, 30)],
            Baseline = [new(leftX, 30), new(rightX, 30)],
        };
        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "column-col"),
            Name = "Column route",
            Objects = [new NativeObject
            {
                Id = new EntityId(EntityKind.PhysicalObject, "column-obj"),
                Surfaces = [new NativeSurface
                {
                    Id = surfaceId,
                    Kind = "page",
                    Regions = [ColumnRegion(left, 0, 90, 0), ColumnRegion(right, 90, 180, 1)],
                    Lines = [ColumnLine("left-line", left, 5, 85), ColumnLine("right-line", right, 95, 175)],
                    Captures = [new NativeCapture
                    {
                        Id = captureId,
                        Frame = frame,
                        ImageLocation = input,
                    }],
                }],
            }],
        };
        string before;
        using (var store = new LocalStore(PathOf("store.db")))
        {
            store.SaveProject(project);
            before = NativeJson.Save(store.LoadProject(project.Id)!);
        }

        Assert.Equal(0, Run("recognize", "surface", project.Id.ToString(), surfaceId.ToString(),
            "--package", package, "--guarded-layout-recovery"));

        using var verify = new LocalStore(PathOf("store.db"));
        var saved = verify.LoadProject(project.Id)!;
        var savedSurface = saved.Objects[0].Surfaces[0];
        Assert.Equal(2, savedSurface.Regions.Count);
        Assert.Equal([left, right], savedSurface.Regions.Select(region => region.Id).ToArray());
        Assert.Equal(["left-line", "right-line"], savedSurface.Lines.Select(line => line.Id.Suffix).ToArray());
        Assert.Equal(2, savedSurface.Lines.Count(line => line.Polygon.Count == 4));
        Assert.Equal(2, savedSurface.Revisions.Count(revision => revision.Layer == TextLayer.L0RawRecognition));
        Assert.NotEqual(before, NativeJson.Save(saved));
    }

    [Fact]
    public void Ocr_without_a_package_or_configured_default_fails_clearly()
    {
        var input = PathOf("ocr-missing-package.png");
        WritePageWithBars(input);

        Assert.NotEqual(0, Run("image", "ocr", input, PathOf("ocr.txt"), "--mode", "line"));
    }

    [Fact]
    public void Configured_hosted_default_allows_an_explicit_local_package()
    {
        Assert.Equal(0, Run("models", "configure-neon", "--provider", "opencode", "--default"));
        Assert.Equal(new GeminiNeonSettings("opencode", true), GeminiNeonSettings.Read());
        var input = PathOf("ocr-local.png");
        WritePageWithBars(input);
        var package = CreatePackage();
        var output = PathOf("local.json");
        Assert.Equal(0, Run("image", "ocr", input, output, "--mode", "line", "--format", "json", "--package", package));
        Assert.True(File.Exists(output));
        Assert.NotEqual(0, Run("image", "ocr", input, output, "--mode", "line", "--model", "gemini-4-neon", "--package", package));
        Assert.Equal(0, Run("models", "configure-neon", "--provider", "opencode"));
        Assert.Equal(new GeminiNeonSettings("opencode", false), GeminiNeonSettings.Read());
    }

    private string CreatePackage()
    {
        var directory = PathOf("package");
        Directory.CreateDirectory(directory);
        var labels = new LabelSet(["α", "β"]);
        var model = new CrnnModel(labels.NumClasses, hiddenSize: 8);
        model.save(CheckpointStore.ModelPath(directory, "tiny", ".best"));
        CheckpointStore.WriteMetadata(directory, "tiny", new CheckpointMetadata
        {
            Epoch = 1,
            GlobalStep = 1,
            BestValidationCer = 1.0,
            LabelSetHash = CheckpointStore.LabelSetHash(labels),
            Labels = labels.Labels,
            ConfigHash = "test",
            HiddenSize = 8,
            InputHeightPixels = CrnnModel.InputHeight,
            WidthDownsampleFactor = CrnnModel.DefaultWidthDownsampleFactor,
            TorchVersion = "test",
            CreatedAt = DateTimeOffset.UtcNow,
        }, ".best");
        return directory;
    }

    private static void WritePageWithBars(string path)
    {
        using var bitmap = new SKBitmap(180, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        for (int i = 0; i < 3; i++)
            canvas.DrawRect(new SKRect(15, 15 + i * 25, 165, 23 + i * 25), paint);
        SavePng(bitmap, path);
    }

    private static void SavePng(SKBitmap bitmap, string path)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        data.SaveTo(stream);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("LEVIATHAN_NEON_CONFIG_DIR", _originalNeonDirectory);
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
