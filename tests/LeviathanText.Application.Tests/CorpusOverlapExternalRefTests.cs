using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class CorpusOverlapExternalRefTests
{
    [Fact]
    public void External_reference_identity_uses_the_literal_key_and_value()
    {
        var project = SampleProjectBuilder.Build();
        var sample = project.Objects[0];
        var sampleSurface = sample.Surfaces[0];

        var objects = Enumerable.Range(1, 4).Select(index =>
        {
            IReadOnlyDictionary<string, string> refs = index <= 2
                ? new Dictionary<string, string> { ["a=b"] = "c" }
                : new Dictionary<string, string> { ["a"] = "b=c" };
            return sample with
            {
                Id = new EntityId(EntityKind.PhysicalObject, $"object-{index}"),
                ExternalRefs = refs,
                Fragments =
                [
                    new NativeFragment
                    {
                        Id = new EntityId(EntityKind.Fragment, $"fragment-{index}"),
                        ExternalRefs = refs,
                        SurfaceIds = [new EntityId(EntityKind.Surface, $"surface-{index}")],
                    },
                ],
                Surfaces =
                [
                    sampleSurface with
                    {
                        Id = new EntityId(EntityKind.Surface, $"surface-{index}"),
                        ExternalRefs = refs,
                        Captures = [],
                        Regions = [],
                        Lines = [],
                        Revisions = [],
                    },
                ],
            };
        }).ToArray();
        var generated = project with { Objects = objects };
        var canonical = NativeJson.Save(generated);

        var rows = CorpusOverlap.Audit(generated);

        Assert.Equal(
            new[]
            {
                ("external-ref", "a=b=c", "obj-object-1, obj-object-2"),
                ("external-ref", "a=b=c", "obj-object-3, obj-object-4"),
                ("fragment-ref", "a=b=c", "frag-fragment-1, frag-fragment-2"),
                ("fragment-ref", "a=b=c", "frag-fragment-3, frag-fragment-4"),
                ("surface-ref", "a=b=c", "surf-surface-1, surf-surface-2"),
                ("surface-ref", "a=b=c", "surf-surface-3, surf-surface-4"),
            },
            rows.Select(row => (row.Kind, row.Value, row.Entities)));
        Assert.Equal(canonical, NativeJson.Save(generated));
    }
}
