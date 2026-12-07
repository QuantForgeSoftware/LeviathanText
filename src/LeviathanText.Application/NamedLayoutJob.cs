using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public sealed record NamedLayoutJob(string Kind, string Name, string Version)
{
    public const string ProfileAlgorithm = "named-layout-profile";
    public const string SourceAlgorithm = "named-layout-source";
    public const int MaxPages = 12;

    public sealed record Page(EntityId SurfaceId, EntityId CaptureId, EntityId FrameRef, string Sha256);

    public bool Valid() => NamedLayoutProfile.IsName(Kind) && NamedLayoutProfile.IsName(Name) && NamedLayoutProfile.IsVersion(Version);

    public StageArtifact ProfileInput(EntityId projectId) => new(projectId, new Checksum
    {
        Algorithm = ProfileAlgorithm, Digest = $"{Kind.ToLowerInvariant()}:{Name}:{Version.ToLowerInvariant()}",
    });

    public static NamedLayoutJob? ReadProfile(StageArtifact projectInput)
    {
        if (projectInput.Artifact.Algorithm != ProfileAlgorithm) return null;
        if (projectInput.Artifact.Digest.Split(':') is [var kind, var name, var version])
        {
            var profile = new NamedLayoutJob(kind, name, version);
            if (profile.Valid()) return profile with { Kind = kind.ToLowerInvariant(), Version = version.ToLowerInvariant() };
        }
        throw new InvalidDataException("The selected layout job has an invalid saved profile binding.");
    }

    public static bool ValidPage(Page page) =>
        page.SurfaceId.Kind == EntityKind.Surface && page.CaptureId.Kind == EntityKind.Capture
        && (page.FrameRef.Kind is EntityKind.Capture or EntityKind.Derivative) && NamedLayoutProfile.IsVersion(page.Sha256);

    public static StageArtifact PageInput(Page page) => new(page.SurfaceId, new Checksum
    {
        Algorithm = SourceAlgorithm,
        Digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ContractJson.ToJson(
            new { page.CaptureId, page.FrameRef, Sha256 = page.Sha256.ToLowerInvariant() })))),
    });

    public static Page? Source(NativeSurface surface)
    {
        if (surface.Captures.FirstOrDefault() is not { } capture || string.IsNullOrWhiteSpace(capture.ImageLocation)
            || !Path.IsPathFullyQualified(capture.ImageLocation)
            || !File.Exists(capture.ImageLocation) || capture.Frame?.ImageChecksum is not { } checksum
            || !string.Equals(checksum.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
            || !NamedLayoutProfile.IsVersion(checksum.Digest))
            return null;
        var page = new Page(surface.Id, capture.Id, capture.Frame.ImageRef, checksum.Digest);
        return ValidPage(page) ? page : null;
    }
}
