using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>Bind a job's selected pages to the source frames or crop geometry it was queued against.</summary>
public static class ProjectPageJobSelection
{
    public const string WritingColumns = "writing-columns";
    public const string LocalRecognitionModel = "local-recognition-model";
    private const string LayoutSourceFrame = "layout-source-frame";
    private const string RecognitionGeometry = "recognition-geometry";

    public static IReadOnlyList<StageArtifact> Capture(NativeProject project, IReadOnlyList<EntityId> selected,
        bool recognition = false)
    {
        if (selected.Count == 0 || selected.Distinct().Count() != selected.Count)
            throw Malformed(project.Id, "Select one or more distinct pages.");

        var wanted = selected.ToHashSet();
        var surfaces = project.Objects.SelectMany(obj => obj.Surfaces).Where(surface => wanted.Contains(surface.Id)).ToArray();
        if (surfaces.Length != wanted.Count || surfaces.Select(surface => surface.Id).Distinct().Count() != wanted.Count
            || surfaces.Any(surface => surface.Captures.Count == 0))
            throw Malformed(project.Id, "Every selected page must have one unambiguous identity and a primary capture in this collection.");

        return surfaces.Select(surface => new StageArtifact(surface.Id, new Checksum
        {
            Algorithm = recognition ? RecognitionGeometry : LayoutSourceFrame,
            Digest = recognition ? CropGeometryDigest(surface) : LayoutFrameDigest(surface.Captures[0]),
        })).ToArray();
    }

    public static IReadOnlyDictionary<EntityId, string> Read(JobRecord job, bool recognition = false) =>
        ReadInputs(job, recognition ? RecognitionGeometry : LayoutSourceFrame);

    public static IReadOnlyDictionary<EntityId, string> ReadNamedLayout(JobRecord job) =>
        ReadInputs(job, NamedLayoutJob.SourceAlgorithm);

    private static IReadOnlyDictionary<EntityId, string> ReadInputs(JobRecord job, string algorithm)
    {
        var selected = new Dictionary<EntityId, string>();
        foreach (var artifact in job.Inputs.Skip(1))
        {
            if (artifact.Entity.Kind != EntityKind.Surface || artifact.Artifact.Algorithm != algorithm
                || string.IsNullOrEmpty(artifact.Artifact.Digest) || !selected.TryAdd(artifact.Entity, artifact.Artifact.Digest))
                throw Malformed(job.Id, "The saved job has an invalid page selection.");
        }
        return selected;
    }

    public static string CropGeometryDigest(NativeSurface surface)
    {
        var source = new
        {
            captures = surface.Captures.Select(capture => new { capture.Frame, capture.WidthPx, capture.HeightPx }),
            regions = surface.Regions.Select(region => new
            {
                region.Id, region.FrameRef, region.Direction, region.ReadingOrderIndex,
            }),
            lines = surface.Lines.Select(line => new
            {
                line.Id, line.RegionId, line.FrameRef, line.Baseline, line.Polygon, line.Direction,
            }),
        };
        return Hash(source);
    }

    public static string LayoutFrameDigest(NativeCapture capture) =>
        Hash(new { capture.Frame, capture.WidthPx, capture.HeightPx });

    public static Checksum RecognitionModel(string name, string fingerprint) =>
        new() { Algorithm = LocalRecognitionModel, Digest = name + ":" + fingerprint };

    private static string Hash<T>(T value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ContractJson.ToJson(value))));

    private static LeviathanException Malformed(EntityId scope, string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation,
        Scope = scope.ToString(),
        Message = message,
    });
}
