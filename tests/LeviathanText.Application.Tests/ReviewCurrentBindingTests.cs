using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class ReviewCurrentBindingTests
{
    [Theory]
    [InlineData("valid")]
    [InlineData("wrong-scope")]
    [InlineData("wrong-layer")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("none")]
    public void Summary_counts_only_a_uniquely_resolved_current_l1(string scenario)
    {
        var project = Generated(scenario, "", new Checksum { Algorithm = "unavailable", Digest = "generated" });
        var native = NativeJson.Save(project);
        var parsed = NativeJson.Load(native);

        var summary = new ReviewService(new InMemoryStore()).Summarize(parsed);

        var valid = scenario == "valid";
        Assert.Equal((valid ? 2 : 1, valid ? 1 : 0, valid ? 1 : 0),
            (summary.TranscribedLines, summary.ReviewedLines, summary.AcceptedLines));
        Assert.Equal(valid ? new[] { "CURRENT", "SIBLING" } : new[] { "SIBLING" }, summary.Lines.Select(row => row.Text));
        Assert.Equal(native, NativeJson.Save(parsed));
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("wrong-scope")]
    [InlineData("wrong-layer")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("none")]
    public void Packet_current_text_uses_only_the_explicit_current_l1_and_keeps_crops_and_l2(string scenario)
    {
        var directory = Directory.CreateTempSubdirectory("lt-review-l1-");
        try
        {
            var image = Path.Combine(directory.FullName, "generated.png");
            using var bitmap = new SKBitmap(120, 70);
            bitmap.Erase(SKColors.White);
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            var png = encoded.ToArray();
            File.WriteAllBytes(image, png);
            var project = Generated(scenario, image, ImageDecoder.ChecksumOf(png));
            var native = NativeJson.Save(project);
            var parsed = NativeJson.Load(native);

            var packet = ReviewPacketBuilder.Build(parsed, Path.Combine(directory.FullName, "packet"));

            Assert.Equal((2, 0), (packet.LineCount, packet.Skipped));
            var html = File.ReadAllText(packet.IndexPath);
            var first = html.Split("<tr data-line=", StringSplitOptions.None)[1];
            var current = scenario == "valid" ? "CURRENT" : "";
            Assert.Contains(scenario == "valid" ? "data-revision=\"rev-current\"" : "data-revision=\"\"", first, StringComparison.Ordinal);
            Assert.Contains($"<td class=\"text\">{current}</td>", first, StringComparison.Ordinal);
            Assert.Contains($"<textarea class=\"corrected\" spellcheck=\"false\">{current}</textarea>", first, StringComparison.Ordinal);
            Assert.Contains("<td class=\"text reference\">REFERENCE</td>", first, StringComparison.Ordinal);
            Assert.DoesNotContain("HISTORICAL", html, StringComparison.Ordinal);
            Assert.DoesNotContain("DECOY", html, StringComparison.Ordinal);
            Assert.Contains("<td class=\"text\">SIBLING</td>", html, StringComparison.Ordinal);
            Assert.Equal(2, Directory.GetFiles(Path.Combine(directory.FullName, "packet", "crops"), "*.png").Length);
            Assert.Equal("line_id,surface_id,decision,corrected_text,notes,revision_id\n", File.ReadAllText(packet.DecisionsPath));
            Assert.Contains("tr.dataset.revision", html, StringComparison.Ordinal);
            Assert.Equal(png, File.ReadAllBytes(image));
            Assert.Equal(native, NativeJson.Save(parsed));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static NativeProject Generated(string scenario, string image, Checksum checksum)
    {
        var capture = new EntityId(EntityKind.Capture, "review");
        var region = new EntityId(EntityKind.Region, "review");
        var reviewed = new EntityId(EntityKind.Line, "reviewed");
        var sibling = new EntityId(EntityKind.Line, "sibling");
        var currentId = new EntityId(EntityKind.TranscriptionRevision, "current");
        var siblingId = new EntityId(EntityKind.TranscriptionRevision, "sibling");
        TextRevision Revision(EntityId id, EntityId scope, TextLayer layer, string text, int time) => new()
        {
            Id = id, ScopeId = scope, Layer = layer, Text = text,
            Author = new AgentRef { Id = "generated", IsModel = false },
            CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(time),
        };
        var current = Revision(currentId, scenario == "wrong-scope" ? sibling : reviewed,
            scenario == "wrong-layer" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic, "CURRENT", 1);
        var history = Revision(new(EntityKind.TranscriptionRevision, "history"), reviewed, TextLayer.L1Diplomatic, "HISTORICAL", 2);
        var reference = Revision(new(EntityKind.TranscriptionRevision, "reference"), reviewed, TextLayer.L2Editorial, "REFERENCE", 3);
        var good = Revision(siblingId, sibling, TextLayer.L1Diplomatic, "SIBLING", 1);
        TextRevision[] revisions = scenario switch
        {
            "missing" or "none" => [history, reference, good],
            "ambiguous" => [current, current with { Text = "DECOY" }, history, reference, good],
            _ => [current, history, reference, good],
        };
        NativeLine Line(EntityId id, EntityId? pointer, int top) => new()
        {
            Id = id, RegionId = region, FrameRef = capture, DiplomaticRevisionId = pointer,
            Polygon = [new(10, top), new(100, top), new(100, top + 15), new(10, top + 15)],
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "review"), Kind = "page",
            Captures = [new NativeCapture
            {
                Id = capture, ImageLocation = image, WidthPx = 120, HeightPx = 70,
                Frame = new CoordinateFrame { ImageRef = capture, ImageChecksum = checksum },
            }],
            Regions = [new NativeRegion { Id = region, FrameRef = capture }],
            Lines = [Line(reviewed, scenario == "none" ? null : currentId, 10), Line(sibling, siblingId, 35)],
            Revisions = revisions,
            ReviewDecisions =
            [
                new ReviewDecision
                {
                    Id = "generated-current", LineId = reviewed, RevisionId = currentId,
                    Outcome = ReviewOutcome.Accept, Reviewer = "generated-reviewer", At = DateTimeOffset.UnixEpoch,
                },
            ],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "review-current"), Name = "Generated review current",
            Objects = [new NativeObject { Id = new(EntityKind.PhysicalObject, "review"), Surfaces = [surface] }],
        };
    }
}
