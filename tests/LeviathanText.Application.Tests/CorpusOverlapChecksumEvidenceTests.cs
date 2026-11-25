using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class CorpusOverlapChecksumEvidenceTests
{
    [Theory]
    [InlineData("other-algorithm")]
    [InlineData("malformed-sha")]
    [InlineData("missing-frame")]
    [InlineData("missing-checksum")]
    public void Only_complete_declared_sha256_is_overlap_evidence_and_known_siblings_survive(string change)
    {
        const string sourceDigest = "abcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcd";
        NativeCapture Capture(string suffix, string algorithm, string digest)
        {
            var id = new EntityId(EntityKind.Capture, suffix);
            return new NativeCapture
            {
                Id = id,
                ImageLocation = $"generated-{suffix}.png",
                Frame = new CoordinateFrame { ImageRef = id, ImageChecksum = new Checksum { Algorithm = algorithm, Digest = digest } },
            };
        }
        var first = Capture("first", "sha256", sourceDigest);
        var second = Capture("second", "SHA256", sourceDigest.ToUpperInvariant());
        var controls = change switch
        {
            "other-algorithm" => new[] { Capture("foreign", "sha512", sourceDigest) },
            "malformed-sha" => new[] { Capture("malformed-a", "sha256", "not-a-digest"), Capture("malformed-b", "sha256", "not-a-digest") },
            "missing-frame" => new[] { Capture("missing-frame", "sha256", sourceDigest) with { Frame = null! } },
            _ => new[] { Capture("missing-checksum", "sha256", sourceDigest) with
                { Frame = first.Frame with { ImageChecksum = null! } } },
        };
        var native = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated overlap evidence",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"), Kind = "generated",
                    Captures = [first, .. controls, second], Regions = [], Lines = [],
                }],
            }],
        };
        var project = NativeJson.Load(NativeJson.Save(native));
        var before = NativeJson.Save(project);
        var overlap = Assert.Single(CorpusOverlap.Audit(project));
        Assert.Equal(("image-checksum", sourceDigest[..16], $"{first.Id}, {second.Id}"),
            (overlap.Kind, overlap.Value, overlap.Entities));
        Assert.Equal(before, NativeJson.Save(project));
    }
}
