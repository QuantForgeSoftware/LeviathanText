using System.Xml.Linq;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using UglyToad.PdfPig;

namespace LeviathanText.Application.Tests;

public sealed class PdfTeiCurrentBindingTests
{
    [Theory]
    [InlineData("surface", "valid")]
    [InlineData("surface", "none")]
    [InlineData("surface", "missing")]
    [InlineData("surface", "wrong-scope")]
    [InlineData("surface", "wrong-l0")]
    [InlineData("surface", "wrong-l2")]
    [InlineData("surface", "duplicate")]
    [InlineData("project", "valid")]
    [InlineData("project", "none")]
    [InlineData("project", "missing")]
    [InlineData("project", "wrong-scope")]
    [InlineData("project", "wrong-l0")]
    [InlineData("project", "wrong-l2")]
    [InlineData("project", "duplicate")]
    public void Pdf_preserves_valid_positioned_text_and_geometry_without_invalid_labels(string route, string scenario)
    {
        var project = Generated(scenario);
        var native = NativeJson.Save(project);
        var parsed = NativeJson.Load(native);
        var surface = parsed.Objects[0].Surfaces[0];
        var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));

        var result = route == "surface" ? interchange.ExportSearchablePdf(parsed, surface.Id)
            : interchange.ExportSearchablePdfProject(parsed, "Generated current binding");

        using var document = PdfDocument.Open(result.Pdf);
        Assert.Equal(1, document.NumberOfPages);
        var page = document.GetPage(1);
        Assert.Equal((29d, 20d), ((double)page.Width, (double)page.Height));
        Assert.Contains("GOOD", page.Text, StringComparison.Ordinal);
        Assert.Equal(scenario == "valid", page.Text.Contains("CUR", StringComparison.Ordinal));
        foreach (var invalid in new[] { "BADPTR", "HIST", "DECOY", "L2ONLY" })
            Assert.DoesNotContain(invalid, page.Text, StringComparison.Ordinal);
        CheckLoss(result.Report, scenario);
        Assert.Equal(native, NativeJson.Save(parsed));
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("none")]
    [InlineData("missing")]
    [InlineData("wrong-scope")]
    [InlineData("wrong-l0")]
    [InlineData("wrong-l2")]
    [InlineData("duplicate")]
    public void Tei_uses_exact_current_l1_and_preserves_independent_l2_rendering(string scenario)
    {
        var project = Generated(scenario);
        var native = NativeJson.Save(project);
        var parsed = NativeJson.Load(native);
        var surface = parsed.Objects[0].Surfaces[0];
        var interchange = new InterchangeService(new ProjectService(new InMemoryStore()));

        var result = interchange.ExportTeiWithReport(parsed, surface.Id, "Generated current binding");

        XNamespace tei = "http://www.tei-c.org/ns/1.0";
        var rows = XDocument.Parse(result.Xml).Descendants(tei + "ab").ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(scenario switch { "valid" => "CUR", "wrong-l2" => "L2ONLY", _ => "" }, rows[0].Value);
        Assert.Equal("GOOD", rows[1].Value);
        foreach (var invalid in new[] { "BADPTR", "HIST", "DECOY" })
            Assert.DoesNotContain(invalid, result.Xml, StringComparison.Ordinal);
        Assert.Equal(scenario is not ("valid" or "none"),
            result.Xml.Contains("invalid-current-l1-binding=1 (", StringComparison.Ordinal));
        if (scenario == "wrong-l2")
        {
            Assert.Contains(result.Report.Entries, entry => entry.Category == "diplomatic-layer" && entry.Count == 1);
            Assert.Contains(result.Report.Entries, entry => entry.Category == "editorial-layer" && entry.Count == 1);
        }
        CheckLoss(result.Report, scenario);
        Assert.Equal(native, NativeJson.Save(parsed));
    }

    private static void CheckLoss(LossReport report, string scenario)
    {
        var losses = report.Entries.Where(entry => entry.Category == "invalid-current-l1-binding").ToArray();
        if (scenario is "valid" or "none") Assert.Empty(losses);
        else Assert.Equal(1, Assert.Single(losses).Count);
    }

    private static NativeProject Generated(string scenario)
    {
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var regionId = new EntityId(EntityKind.Region, "generated");
        var line = new EntityId(EntityKind.Line, "subject");
        var sibling = new EntityId(EntityKind.Line, "sibling");
        var pointer = new EntityId(EntityKind.TranscriptionRevision, "pointer");
        var siblingPointer = new EntityId(EntityKind.TranscriptionRevision, "sibling");
        TextRevision Revision(EntityId id, EntityId scope, TextLayer layer, string text, int time) => new()
        {
            Id = id, ScopeId = scope, Layer = layer, Text = text,
            Author = new AgentRef { Id = "generated", IsModel = false },
            CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(time),
        };
        var reading = Revision(pointer, scenario == "wrong-scope" ? sibling : line,
            scenario switch
            {
                "wrong-l0" => TextLayer.L0RawRecognition,
                "wrong-l2" => TextLayer.L2Editorial,
                _ => TextLayer.L1Diplomatic,
            }, scenario == "valid" ? "CUR" : "BADPTR", 1);
        var history = Revision(new(EntityKind.TranscriptionRevision, "history"), line, TextLayer.L1Diplomatic, "HIST", 3);
        var l2 = Revision(new(EntityKind.TranscriptionRevision, "independent"), line, TextLayer.L2Editorial, "L2ONLY", 4);
        var good = Revision(siblingPointer, sibling, TextLayer.L1Diplomatic, "GOOD", 1);
        TextRevision[] revisions = scenario switch
        {
            "none" or "missing" => [history, good],
            "duplicate" => [reading, reading with { Text = "DECOY" }, history, good],
            "wrong-l2" => [reading, l2, history, good],
            _ => [reading, history, good],
        };
        NativeLine Row(EntityId id, EntityId? revision, int right, int top, int bottom) => new()
        {
            Id = id, RegionId = regionId, FrameRef = captureId, DiplomaticRevisionId = revision,
            Polygon = [new(10, top), new(right, top), new(right, bottom), new(10, bottom)],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated current binding",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "page",
                    Captures = [new NativeCapture
                    {
                        Id = captureId, ImageLocation = "",
                        Frame = new CoordinateFrame { ImageRef = captureId,
                            ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } },
                    }],
                    Regions = [new NativeRegion { Id = regionId, FrameRef = captureId }],
                    Lines = [Row(line, scenario == "none" ? null : pointer, 120, 45, 80), Row(sibling, siblingPointer, 75, 10, 30)],
                    Revisions = revisions,
                }],
            }],
        };
    }
}
