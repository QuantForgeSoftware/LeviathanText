using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class CorpusOverlapTests
{
    [Fact]
    public void Repeated_external_refs_and_image_bytes_are_reported()
    {
        var project = SampleProjectBuilder.Build();
        var first = project.Objects[0] with
        {
            ExternalRefs = new Dictionary<string, string> { ["TM"] = "12345" },
        };
        var capture = first.Surfaces[0].Captures[0];
        var second = first with
        {
            Id = new EntityId(EntityKind.PhysicalObject, "obj-overlap"),
            Surfaces =
            [
                first.Surfaces[0] with
                {
                    Id = new EntityId(EntityKind.Surface, "surf-overlap"),
                    Captures = [capture with { Id = new EntityId(EntityKind.Capture, "cap-overlap") }],
                },
            ],
        };
        var withTwo = project with { Objects = [first, second] };

        var overlaps = CorpusOverlap.Audit(withTwo);

        Assert.Contains(overlaps, overlap => overlap.Kind == "external-ref");
        Assert.Contains(overlaps, overlap => overlap.Kind == "image-checksum");
        Assert.Contains("image-checksum", CorpusOverlap.ToJson(overlaps));
        Assert.Contains("kind,value,entities,note", CorpusOverlap.ToCsv(overlaps));
        Assert.Equal(2, withTwo.Objects.Count); // read-only
    }

    [Fact]
    public void Unavailable_checksums_do_not_imply_shared_image_bytes()
    {
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var capture = surface.Captures[0];
        var first = capture with
        {
            Frame = capture.Frame with
            {
                ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
            },
        };
        var second = first with { Id = new EntityId(EntityKind.Capture, "cap-unavailable") };
        var withTwo = project with
        {
            Objects = [obj with { Surfaces = [surface with { Captures = [first, second] }] }],
        };

        Assert.DoesNotContain(CorpusOverlap.Audit(withTwo), overlap => overlap.Kind == "image-checksum");
    }

    [Fact]
    public void Repeated_fragment_refs_are_reported()
    {
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        NativeFragment Fragment(string id) => new()
        {
            Id = new EntityId(EntityKind.Fragment, id),
            ExternalRefs = new Dictionary<string, string> { ["TM"] = "12345" },
            SurfaceIds = [surface.Id],
        };
        var modified = project with
        {
            Objects =
            [
                obj with { Fragments = [Fragment("frag-a"), Fragment("frag-b")] },
            ],
        };

        var overlaps = CorpusOverlap.Audit(modified);

        Assert.Contains(overlaps, overlap => overlap.Kind == "fragment-ref" && overlap.Value == "TM=12345");
    }

    [Fact]
    public void Cross_surface_source_line_ids_are_reported()
    {
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var line = surface.Lines[0];
        IReadOnlyDictionary<string, IReadOnlyList<string>> tags =
            new Dictionary<string, IReadOnlyList<string>> { ["source-id"] = ["same-line"] };
        var first = line with { Tags = tags };
        var second = line with { Id = new EntityId(EntityKind.Line, "ln-overlap"), Tags = tags };
        var secondSurface = surface with
        {
            Id = new EntityId(EntityKind.Surface, "surf-overlap"),
            Lines = [second],
        };
        var withTwo = project with
        {
            Objects =
            [
                obj with { Surfaces = [surface with { Lines = [first] }, secondSurface] },
            ],
        };

        var overlaps = CorpusOverlap.Audit(withTwo);

        Assert.Contains(overlaps, overlap => overlap.Kind == "line-source-id" && overlap.Value == "same-line");
    }

    [Fact]
    public void Repeated_iiif_canvas_joins_exact_current_capture_refs_across_surfaces()
    {
        const string repeated = "https://generated.invalid/canvas/recto";
        const string orphan = "https://generated.invalid/canvas/unbound";
        const string different = "https://generated.invalid/canvas/Recto";
        var project = SampleProjectBuilder.Build();
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var capture = surface.Captures[0];
        NativeSurface View(string id, string canvas)
        {
            var captureId = new EntityId(EntityKind.Capture, "capture-" + id);
            var current = capture with
            {
                Id = captureId,
                Frame = capture.Frame with
                {
                    ImageRef = captureId,
                    ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
                },
            };
            return surface with
            {
                Id = new EntityId(EntityKind.Surface, "surface-" + id),
                Captures = [current],
                Regions = [],
                Lines = [],
                Revisions = [],
                ExternalRefs = new Dictionary<string, string>
                {
                    [$"iiif:canvas:{current.Id}"] = canvas,
                    [$"iiif:canvas:orphan-{id}"] = orphan,
                },
            };
        }
        var first = View("a", repeated);
        var second = View("b", repeated);
        var third = View("c", different);
        var changed = project with { Objects = [obj with { Surfaces = [first, second, third] }] };
        var canonical = NativeJson.Save(changed);

        var rows = CorpusOverlap.Audit(changed);

        var match = Assert.Single(rows, row => row.Kind == "iiif-canvas-id");
        Assert.Equal(repeated, match.Value);
        Assert.Equal($"{first.Id}/{first.Captures[0].Id}, {second.Id}/{second.Captures[0].Id}", match.Entities);
        Assert.DoesNotContain(rows, row => row.Value.Contains(orphan, StringComparison.Ordinal));
        Assert.Equal(canonical, NativeJson.Save(changed));
    }
}
