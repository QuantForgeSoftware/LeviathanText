using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using UglyToad.PdfPig;

namespace LeviathanText.Application.Tests;

public sealed class PositionedMarkupFrameTests
{
    [Theory]
    [InlineData("page")]
    [InlineData("alto")]
    [InlineData("hocr")]
    [InlineData("abbyy")]
    public void Direct_export_refuses_to_rebind_known_secondary_geometry_to_primary(string format)
    {
        var project = Generated(regionOnly: false);
        var surface = project.Objects[0].Surfaces[0];
        var capture = surface.Captures[0];
        var native = NativeJson.Save(project);
        var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));
        string published;
        try
        {
            published = format switch
            {
                "page" => interchange.ExportPage(project, surface.Id),
                "alto" => interchange.ExportAlto(project, surface.Id),
                "hocr" => interchange.ExportHocr(project, surface.Id),
                "abbyy" => interchange.ExportAbbyy(project, surface.Id),
                _ => throw new InvalidOperationException("Unknown fixture format."),
            };
        }
        catch (LeviathanException error)
        {
            Assert.Equal(ErrorCode.FrameUnregistered, error.Error.Code);
            Assert.Equal(surface.Id.ToString(), error.Error.Scope);
            Assert.Equal(format, error.Error.Details!["format"]);
            Assert.Equal("1", error.Error.Details["lineCount"]);
            Assert.Equal("0", error.Error.Details["regionCount"]);
            Assert.Equal(native, NativeJson.Save(project));
            return;
        }

        var checksum = capture.Frame.ImageChecksum;
        var primaryFrame = capture.Frame.ImageRef;
        var parsed = Reimport(format, published, primaryFrame, checksum);
        // The baseline must prove the actual wrong round trip before this intentional failure.
        var reading = Assert.Single(parsed.Revisions, revision => revision.Text == "SECONDARY");
        var rebound = Assert.Single(parsed.Lines, line => line.Id == reading.ScopeId);
        var original = surface.Lines[1];
        Assert.NotEqual(primaryFrame, original.FrameRef);
        Assert.Equal(primaryFrame, rebound.FrameRef);
        Assert.Equal(original.Polygon.ToArray(), rebound.Polygon.ToArray());
        Assert.Fail($"{format} published SECONDARY with exact geometry rebound from {original.FrameRef} to {rebound.FrameRef}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bundle_preserves_native_and_only_omits_positioned_members_that_emit_incompatible_geometry(bool regionOnly)
    {
        var project = Generated(regionOnly);
        var native = NativeJson.Save(project);
        var affected = project.Objects[0].Surfaces[0];
        var clean = project.Objects[0].Surfaces[1];
        var directory = Directory.CreateTempSubdirectory("lt-positioned-markup-");
        try
        {
            var path = Path.Combine(directory.FullName, "generated.zip");
            ProjectBundle.Export(project, path);
            using var archive = ZipFile.OpenRead(path);
            Assert.Equal(native, Read(archive, "project.json"));
            Assert.Equal(native, NativeJson.Save(project));
            var prefix = $"surfaces/{affected.Id}";
            var cleanPrefix = $"surfaces/{clean.Id}";
            var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));
            var tei = interchange.ExportTei(project, affected.Id, $"LeviathanText export {affected.Id}");
            Assert.Contains("SECONDARY", tei, StringComparison.Ordinal);
            Assert.Equal(tei, Read(archive, $"{prefix}/tei.xml"));
            var standalonePdf = interchange.ExportSearchablePdf(project, affected.Id, includeCaptureImage: false);
            using var bundledPdfStream = archive.GetEntry($"{prefix}/searchable.pdf")!.Open();
            using var bundledPdfBytes = new MemoryStream();
            bundledPdfStream.CopyTo(bundledPdfBytes);
            using var bundledPdf = PdfDocument.Open(bundledPdfBytes.ToArray());
            using var standalone = PdfDocument.Open(standalonePdf.Pdf);
            var expectedPage = standalone.GetPage(1);
            var bundledPage = bundledPdf.GetPage(1);
            Assert.Equal(1, bundledPdf.NumberOfPages);
            Assert.Equal((expectedPage.Width, expectedPage.Height, expectedPage.Text),
                (bundledPage.Width, bundledPage.Height, bundledPage.Text));
            Assert.Equal(expectedPage.Letters.Select(letter => (letter.Value, letter.BoundingBox)),
                bundledPage.Letters.Select(letter => (letter.Value, letter.BoundingBox)));
            Assert.Equal(standalonePdf.Report.ToString(), Read(archive, $"{prefix}/searchable-pdf-loss.txt"));
            Assert.NotNull(archive.GetEntry($"{cleanPrefix}/alto.xml"));
            Assert.NotNull(archive.GetEntry($"{cleanPrefix}/hocr.html"));
            Assert.NotNull(archive.GetEntry($"{cleanPrefix}/abbyy.xml"));
            Assert.Null(archive.GetEntry($"{cleanPrefix}/positioned-exports-omitted.json"));
            var omissionPath = $"{prefix}/positioned-exports-omitted.json";
            var sidecar = archive.GetEntry(omissionPath);
            if (sidecar is null)
            {
                Assert.Contains("SECONDARY", Read(archive, $"{prefix}/alto.xml"), StringComparison.Ordinal);
                Assert.Fail("The bundle published positioned mixed-frame ALTO without an omission record.");
            }

            using var omissions = JsonDocument.Parse(Read(archive, omissionPath));
            var root = omissions.RootElement;
            Assert.Equal("leviathan.bundle-positioned-omissions.v1", root.GetProperty("schema").GetString());
            Assert.Equal(affected.Id.ToString(), root.GetProperty("surfaceId").GetString());
            var actual = root.GetProperty("omissions").EnumerateArray().ToArray();
            Assert.Equal(regionOnly ? new[] { "alto" } : ["alto", "hocr", "abbyy"],
                actual.Select(row => row.GetProperty("format").GetString()));
            foreach (var row in actual)
            {
                Assert.Equal("frameUnregistered", row.GetProperty("code").GetString());
                Assert.Null(archive.GetEntry(row.GetProperty("member").GetString()!));
                var identities = row.GetProperty(regionOnly ? "regionIds" : "lineIds").EnumerateArray();
                Assert.Equal(regionOnly ? affected.Regions[0].Id.ToString() : affected.Lines[1].Id.ToString(),
                    Assert.Single(identities).GetString());
            }
            if (regionOnly)
            {
                Assert.NotNull(archive.GetEntry($"{prefix}/hocr.html"));
                Assert.NotNull(archive.GetEntry($"{prefix}/abbyy.xml"));
            }
            using var manifest = JsonDocument.Parse(Read(archive, "manifest.json"));
            Assert.Contains(omissionPath, manifest.RootElement.GetProperty("files").EnumerateArray().Select(file => file.GetString()));
        }
        finally { directory.Delete(recursive: true); }
    }

    public static IEnumerable<object[]> CurrentBindingCases() =>
        from format in new[] { "page", "alto", "hocr", "abbyy" }
        from binding in new[] { "absent", "dangling", "wrong-scope", "wrong-layer", "duplicate", "unused-duplicate" }
        select new object[] { format, binding };

    [Theory]
    [MemberData(nameof(CurrentBindingCases))]
    public void Positioned_export_uses_exact_current_l1_and_preserves_emitted_geometry(string format, string binding)
    {
        var project = CurrentBindingProject(binding);
        var surface = project.Objects[0].Surfaces[1];
        var capture = surface.Captures[0];
        var native = NativeJson.Save(project);
        var output = Write(format, surface, capture);
        var absent = CurrentBindingProject("absent").Objects[0].Surfaces[1];
        var document = XDocument.Parse(output);
        var invalid = binding is not ("absent" or "unused-duplicate");
        var comments = document.DescendantNodes().OfType<XComment>().ToArray();
        if (invalid)
        {
            var comment = Assert.Single(comments);
            Assert.Equal("leviathan-loss invalid-current-l1-binding=1", comment.Value);
            comment.Remove();
        }
        else
        {
            Assert.Empty(comments);
        }
        var expected = XDocument.Parse(Write(format, absent, capture));
        Assert.True(XNode.DeepEquals(expected, document), output);
        var parsed = Reimport(format, output, capture.Frame.ImageRef, capture.Frame.ImageChecksum);
        Assert.Equal(2, parsed.Lines.Count);
        Assert.Equal("PRIMARY", Assert.Single(parsed.Revisions).Text);
        Assert.DoesNotContain("LATER-HISTORY", output, StringComparison.Ordinal);
        Assert.DoesNotContain("INDEPENDENT-EDITORIAL", output, StringComparison.Ordinal);
        Assert.DoesNotContain("ORPHAN-HISTORY", output, StringComparison.Ordinal);
        Assert.Equal(ServiceWrite(format, project, surface), output);
        Assert.Equal(native, NativeJson.Save(project));
    }

    [Theory]
    [InlineData("page", false)]
    [InlineData("alto", false)]
    [InlineData("abbyy", false)]
    [InlineData("hocr", true)]
    public void Positioned_loss_counts_only_emitted_lines(string format, bool emitted)
    {
        var surface = CurrentBindingProject("dangling").Objects[0].Surfaces[1];
        var orphan = surface.Lines[1] with { RegionId = new EntityId(EntityKind.Region, "missing-region") };
        surface = surface with { Lines = [surface.Lines[0], orphan] };
        var markup = Write(format, surface, surface.Captures[0]);
        Assert.Equal(emitted, markup.Contains("invalid-current-l1-binding=1", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Alto_frame_preflight_only_checks_single_baseline_origin_when_exact_l1_emits_it(bool invalid)
    {
        var project = Generated(regionOnly: false);
        var owner = project.Objects[0];
        var surface = owner.Surfaces[0];
        var line = surface.Lines[1];
        var replacement = surface with
        {
            Lines = [surface.Lines[0], line with
            {
                Polygon = [],
                Baseline = [new(75, 80)],
                DiplomaticRevisionId = invalid ? surface.Revisions[0].Id : line.DiplomaticRevisionId,
            }],
        };
        project = project with { Objects = [owner with { Surfaces = [replacement, owner.Surfaces[1]] }] };
        if (invalid)
        {
            var output = ServiceWrite("alto", project, replacement);
            Assert.Equal(Write("alto", replacement, replacement.Captures[0]), output);
            Assert.Contains("invalid-current-l1-binding=1", output, StringComparison.Ordinal);
            var document = XDocument.Parse(output);
            var second = Assert.Single(document.Descendants(), node =>
                node.Name.LocalName == "TextLine" && (string?)node.Attribute("ID") == line.Id.Suffix);
            Assert.Null(second.Attribute("BASELINE"));
            Assert.DoesNotContain(second.Descendants(), node => node.Name.LocalName == "String");
        }
        else
        {
            var error = Assert.Throws<LeviathanException>(() => ServiceWrite("alto", project, replacement));
            Assert.Equal(ErrorCode.FrameUnregistered, error.Error.Code);
            Assert.Equal("1", error.Error.Details!["lineCount"]);
        }
    }

    [Fact]
    public void Bundle_positioned_text_loss_preserves_frame_sidecar_and_independent_native_tei_pdf()
    {
        var project = CurrentBindingProject("wrong-layer");
        var owner = project.Objects[0];
        var mixed = owner.Surfaces[0];
        var clean = owner.Surfaces[1];
        var directory = Directory.CreateTempSubdirectory("lt-positioned-reading-");
        try
        {
            var native = NativeJson.Save(project);
            var archivePath = Path.Combine(directory.FullName, "generated.zip");
            ProjectBundle.Export(project, archivePath);
            using var archive = ZipFile.OpenRead(archivePath);
            var prefix = $"surfaces/{clean.Id}";
            foreach (var (format, name) in new[] { ("alto", "alto.xml"), ("hocr", "hocr.html"), ("abbyy", "abbyy.xml") })
            {
                var output = Read(archive, $"{prefix}/{name}");
                Assert.Equal(ServiceWrite(format, project, clean), output);
                Assert.Contains("invalid-current-l1-binding=1", output, StringComparison.Ordinal);
            }
            Assert.Null(archive.GetEntry($"{prefix}/page.xml"));
            Assert.Null(archive.GetEntry($"{prefix}/positioned-exports-omitted.json"));
            var mixedPrefix = $"surfaces/{mixed.Id}";
            using var sidecar = JsonDocument.Parse(Read(archive, $"{mixedPrefix}/positioned-exports-omitted.json"));
            Assert.Equal("leviathan.bundle-positioned-omissions.v1", sidecar.RootElement.GetProperty("schema").GetString());
            var omissions = sidecar.RootElement.GetProperty("omissions").EnumerateArray().ToArray();
            Assert.Equal(new[] { "alto", "hocr", "abbyy" }, omissions.Select(row => row.GetProperty("format").GetString()));
            Assert.All(omissions, row => Assert.Equal("frameUnregistered", row.GetProperty("code").GetString()));
            Assert.Equal(native, Read(archive, "project.json"));
            Assert.Equal(native, NativeJson.Save(project));
            var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));
            var tei = interchange.ExportTei(project, clean.Id, $"LeviathanText export {clean.Id}");
            Assert.Contains("INDEPENDENT-EDITORIAL", tei, StringComparison.Ordinal);
            Assert.Equal(tei, Read(archive, $"{prefix}/tei.xml"));
            var direct = interchange.ExportSearchablePdf(project, clean.Id, includeCaptureImage: false);
            Assert.Equal(direct.Report.ToString(), Read(archive, $"{prefix}/searchable-pdf-loss.txt"));
            using var pdfBytes = new MemoryStream();
            using var pdfStream = archive.GetEntry($"{prefix}/searchable.pdf")!.Open();
            pdfStream.CopyTo(pdfBytes);
            using var bundlePdf = PdfDocument.Open(pdfBytes.ToArray());
            using var directPdf = PdfDocument.Open(direct.Pdf);
            Assert.Equal(directPdf.GetPage(1).Text, bundlePdf.GetPage(1).Text);
            Assert.Equal(directPdf.GetPage(1).Letters.Select(letter => (letter.Value, letter.BoundingBox)),
                bundlePdf.GetPage(1).Letters.Select(letter => (letter.Value, letter.BoundingBox)));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static NativeProject CurrentBindingProject(string binding)
    {
        var project = Generated(regionOnly: false);
        var owner = project.Objects[0];
        var surface = owner.Surfaces[1];
        var primary = surface.Revisions[0];
        var second = surface.Revisions[1];
        var history = primary with
        {
            Id = new(EntityKind.TranscriptionRevision, "later"),
            CreatedAt = primary.CreatedAt.AddMinutes(1),
            Text = "LATER-HISTORY",
        };
        var editorial = primary with
        {
            Id = new(EntityKind.TranscriptionRevision, "editorial"),
            Layer = TextLayer.L2Editorial,
            Text = "INDEPENDENT-EDITORIAL",
        };
        var otherLayer = editorial with
        {
            Id = new(EntityKind.TranscriptionRevision, "other-layer"),
            ScopeId = second.ScopeId,
            Text = "WRONG-LAYER",
        };
        var changed = surface.Lines[1] with
        {
            DiplomaticRevisionId = binding switch
            {
                "absent" or "unused-duplicate" => null,
                "dangling" => new EntityId(EntityKind.TranscriptionRevision, "missing"),
                "wrong-scope" => primary.Id,
                "wrong-layer" => otherLayer.Id,
                "duplicate" => second.Id,
                _ => throw new InvalidOperationException("Unknown binding case."),
            },
        };
        List<TextRevision> revisions = [primary, second, history, editorial, otherLayer];
        if (binding == "duplicate") revisions.Add(second with { Text = "DUPLICATE" });
        if (binding == "unused-duplicate") revisions.Add(history with { Text = "UNUSED-DUPLICATE" });
        return project with
        {
            Objects = [owner with
            {
                Surfaces = [owner.Surfaces[0], surface with { Lines = [surface.Lines[0], changed], Revisions = revisions }],
            }],
        };
    }

    private static string Write(string format, NativeSurface surface, NativeCapture capture) => format switch
    {
        "page" => PageXml.Export(surface, capture, surface.Revisions),
        "alto" => AltoXml.Export(surface, capture, surface.Revisions),
        "hocr" => HocrFormat.Export(surface, capture, surface.Revisions),
        "abbyy" => AbbyyXml.Export(surface, capture, surface.Revisions),
        _ => throw new InvalidOperationException("Unknown fixture format."),
    };

    private static string ServiceWrite(string format, NativeProject project, NativeSurface surface)
    {
        var service = new InterchangeService(new ProjectService(new InMemoryStore()));
        return format switch
        {
            "page" => service.ExportPage(project, surface.Id),
            "alto" => service.ExportAlto(project, surface.Id),
            "hocr" => service.ExportHocr(project, surface.Id),
            "abbyy" => service.ExportAbbyy(project, surface.Id),
            _ => throw new InvalidOperationException("Unknown fixture format."),
        };
    }

    private static (IReadOnlyList<NativeLine> Lines, IReadOnlyList<TextRevision> Revisions) Reimport(
        string format, string markup, EntityId frame, Checksum checksum)
    {
        switch (format)
        {
            case "page":
            {
                var result = PageXml.Import(markup, frame, checksum);
                return (result.Lines, result.Revisions);
            }
            case "alto":
            {
                var result = AltoXml.Import(markup, frame, checksum);
                return (result.Lines, result.Revisions);
            }
            case "hocr":
            {
                var result = HocrFormat.Import(markup, frame, checksum);
                return (result.Lines, result.Revisions);
            }
            case "abbyy":
            {
                var result = AbbyyXml.Import(markup, frame, checksum);
                return (result.Lines, result.Revisions);
            }
            default:
                throw new InvalidOperationException("Unknown fixture format.");
        }
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private static NativeProject Generated(bool regionOnly)
    {
        NativeSurface Surface(string id, bool mixed)
        {
            var primaryFrame = new EntityId(EntityKind.Capture, id + "-primary");
            var secondaryFrame = new EntityId(EntityKind.Capture, id + "-secondary");
            NativeCapture Capture(EntityId frame) => new()
            {
                Id = frame, ImageLocation = frame + ".png", WidthPx = 200, HeightPx = 120,
                Frame = new CoordinateFrame { ImageRef = frame, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } },
            };
            var region = new NativeRegion
            {
                Id = new(EntityKind.Region, id + "-region"),
                FrameRef = mixed && regionOnly ? secondaryFrame : primaryFrame,
                Polygon = [new(0, 0), new(190, 0), new(190, 100), new(0, 100)],
            };
            (NativeLine Line, TextRevision Revision) Row(string label, EntityId frame, int top)
            {
                var lineId = new EntityId(EntityKind.Line, id + "-" + label);
                var revisionId = new EntityId(EntityKind.TranscriptionRevision, id + "-" + label);
                return (
                    new NativeLine
                    {
                        Id = lineId, RegionId = region.Id, FrameRef = frame, DiplomaticRevisionId = revisionId,
                        Polygon = [new(10, top), new(90, top), new(90, top + 20), new(10, top + 20)],
                        Baseline = [new(10, top + 20), new(90, top + 20)],
                    },
                    new TextRevision
                    {
                        Id = revisionId, ScopeId = lineId, Layer = TextLayer.L1Diplomatic, Text = label,
                        CreatedAt = DateTimeOffset.UnixEpoch, Author = new AgentRef { Id = "generated", IsModel = false },
                    });
            }
            var first = Row("PRIMARY", primaryFrame, 10);
            var second = Row("SECONDARY", mixed && !regionOnly ? secondaryFrame : primaryFrame, 50);
            return new NativeSurface
            {
                Id = new(EntityKind.Surface, id), Kind = "page",
                Captures = mixed ? [Capture(primaryFrame), Capture(secondaryFrame)] : [Capture(primaryFrame)],
                Regions = [region], Lines = [first.Line, second.Line], Revisions = [first.Revision, second.Revision],
            };
        }
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated-markup"), Name = "Generated markup",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [Surface("mixed", true), Surface("clean", false)],
            }],
        };
    }
}
