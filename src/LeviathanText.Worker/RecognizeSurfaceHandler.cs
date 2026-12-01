using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Training;

namespace LeviathanText.Worker;

/// <summary>
/// Durable recognition job: the first input artifact names the target surface; its digest
/// selects a local recognition package or the configured hosted recognizer.
/// The pipeline persists L0 revisions with provenance and the job records the line count.
/// </summary>
public sealed class RecognizeSurfaceHandler(IProjectStore store, ImageResolver? imageResolver = null) : IJobHandler
{
    public const string JobType = "recognize.surface";
    public const string PackagePrefix = "pkg:";

    public string Type => JobType;

    public JobRecord Execute(JobRecord job, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var input = job.Inputs.FirstOrDefault()
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = job.Id.ToString(),
                Message = "recognize.surface needs the target surface as its first input artifact.",
            });

        var project = job.BoundProjectId is { } projectId
            ? store.LoadProject(projectId)
            : FindProjectForSurface(input.Entity);
        if (project is null || !project.Objects.SelectMany(o => o.Surfaces).Any(s => s.Id == input.Entity))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = input.Entity.ToString(),
                Message = "Surface not found in any project.",
            });

        using var tensorScope = TorchSharp.torch.NewDisposeScope();
        using var loaded = OcrModelLoader.OpenJobInput(input.Artifact.Digest, job.Id.ToString());
        var pipeline = new RecognitionPipeline(store, imageResolver);
        var outcome = pipeline.Run(project, input.Entity, new RecognitionPipeline.Options
        {
            Package = loaded,
            ModelName = loaded.ModelName,
            ModelVersion = loaded.Version("package"),
            RunId = job.Id.Suffix,
        }, cancellationToken);

        return job with
        {
            Outputs = [new StageArtifact(input.Entity, new Checksum
            {
                Algorithm = "recognized-lines",
                Digest = outcome.Lines.Count.ToString(),
            })],
        };
    }

    private NativeProject? FindProjectForSurface(EntityId surfaceId)
    {
        foreach (var (id, _) in store.ListProjects())
        {
            var project = store.LoadProject(id);
            if (project is not null && project.Objects.SelectMany(o => o.Surfaces).Any(s => s.Id == surfaceId))
                return project;
        }
        return null;
    }
}
