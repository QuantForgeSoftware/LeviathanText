using System.Security.Cryptography;
using System.Text;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Recognition;
using LeviathanText.Training;

namespace LeviathanText.Worker;

/// <summary>
/// Durable batch recognition: first input artifact entity = target project; digest carries
/// the local package path or the configured hosted model ID. Every surface with lines is recognized (a model
/// instance is shared sequentially for the job), L0 revisions are
/// persisted with provenance, and the output records surface/line counts. A surface that
/// fails is reported without stopping the batch.
/// </summary>
public sealed class RecognizeProjectHandler(IProjectStore store, ImageResolver? imageResolver = null, IJobStore? jobs = null,
    Func<JobRecord, bool>? authorize = null, string? localModelRoot = null) : IJobHandler
{
    public const string JobType = "recognize.project";

    public string Type => JobType;

    public JobRecord Execute(JobRecord job, CancellationToken cancellationToken)
    {
        var input = job.Inputs.FirstOrDefault()
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = job.Id.ToString(),
                Message = "recognize.project needs the target project as its first input artifact.",
            });

        if (input.Entity.Kind != EntityKind.Collection)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = input.Entity.ToString(),
                Message = "recognize.project input entity must be the target project.",
            });

        var project = store.LoadProject(input.Entity)
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = input.Entity.ToString(),
                Message = "Target project not found.",
            });

        var selected = ProjectPageJobSelection.Read(job, recognition: true);
        using var tensorScope = TorchSharp.torch.NewDisposeScope();
        if (selected.Count != 0)
            return ExecuteSelected(job, project.Id, input, selected, cancellationToken);

        using var loaded = OcrModelLoader.OpenJobInput(input.Artifact.Digest, job.Id.ToString());
        var modelName = loaded.ModelName;
        var pipeline = new RecognitionPipeline(store, imageResolver);

        int surfacesDone = 0, linesRecognized = 0, surfacesFailed = 0;
        var failures = new List<string>();

        foreach (var surface in project.Objects.SelectMany(o => o.Surfaces).ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProjectJobAuthorization.Checkpoint(job, authorize);
            // Explicit API cancellation between surfaces (same-thread check).
            if (jobs?.Find(job.Id)?.Status == JobStatus.Cancelled)
                throw new OperationCanceledException();
            if (surface.Lines.Count == 0) continue;

            try
            {
                var current = store.LoadProject(input.Entity) ?? project;
                var outcome = pipeline.Run(current, surface.Id, new RecognitionPipeline.Options
                {
                    Package = loaded,
                    ModelName = modelName,
                    ModelVersion = loaded.Version("package"),
                    RunId = $"{job.Id.Suffix}-{surface.Id.Suffix[..Math.Min(8, surface.Id.Suffix.Length)]}",
                }, cancellationToken, persistL0: true);

                surfacesDone++;
                linesRecognized += outcome.Lines.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                surfacesFailed++;
                if (failures.Count < 5) failures.Add($"{surface.Id}: {ex.Message}");
            }
        }

        if (surfacesDone == 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = input.Entity.ToString(),
                Details = new Dictionary<string, string>
                {
                    ["surfaces"] = surfacesFailed.ToString(),
                    ["first"] = failures.FirstOrDefault() ?? "",
                },
                Message = "No surface could be recognized.",
            });

        return job with
        {
            Outputs = [new StageArtifact(input.Entity, new Checksum
            {
                Algorithm = "recognize-counts",
                Digest = $"surfaces={surfacesDone};lines={linesRecognized};failed={surfacesFailed}",
            })],
        };
    }

    private JobRecord ExecuteSelected(JobRecord job, EntityId projectId, StageArtifact input,
        IReadOnlyDictionary<EntityId, string> selected, CancellationToken cancellationToken)
    {
        string models = localModelRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".leviathantext", "models");
        string binding = input.Artifact.Digest;
        int delimiter = binding.LastIndexOf(':');
        var package = input.Artifact.Algorithm == ProjectPageJobSelection.LocalRecognitionModel && delimiter > 0
            ? ModelPackageCatalog.Find(models, binding[..delimiter], [ModelTasks.Recognition])
            : null;
        if (package is null)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = job.Id.ToString(),
                Message = "The selected local model is unavailable to this worker.",
            });

        RequireBoundModel();
        using var loaded = OcrModelLoader.Load(package.Directory, allowPrivateAdaptation: true);
        loaded.RequireStandardGeometry();
        RequireBoundModel();
        var pipeline = new RecognitionPipeline(store, imageResolver);
        var receipts = new List<StageArtifact>();
        int done = 0, lines = 0, failed = 0, skipped = 0;
        foreach (var (target, expectedGeometry) in selected)
        {
            Checkpoint();
            try
            {
                var (count, status) = ProjectPageWriteRetry.Run(SavePage, Checkpoint);
                if (count is { } completed)
                {
                    done++;
                    lines += completed;
                }
                else skipped++;
                Record(target, status);
            }
            catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict)
            {
                failed++;
                Record(target, "project-conflict");
            }
            catch (Exception error) when (error is not OperationCanceledException
                and not LeviathanException { Error.Code: ErrorCode.Cancelled })
            {
                failed++;
                Record(target, "failed");
            }

            (int? Count, string Status) SavePage()
            {
                var current = store.LoadProject(projectId);
                var page = current?.Objects.SelectMany(obj => obj.Surfaces).SingleOrDefault(surface => surface.Id == target);
                if (current is null || page is null || ProjectPageJobSelection.CropGeometryDigest(page) != expectedGeometry)
                    return (null, "geometry-changed");
                if (page.Lines.Count == 0)
                    return (null, "no-lines");
                string scope = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(target.ToString())))[..16];
                var recorded = page.Captures[0].Frame.ImageChecksum;
                var expected = string.Equals(recorded.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
                    ? new Checksum { Algorithm = "sha256", Digest = recorded.Digest.ToLowerInvariant() }
                    : null;
                var result = pipeline.Run(current, target, new RecognitionPipeline.Options
                {
                    Package = loaded,
                    ModelName = loaded.ModelName,
                    ModelVersion = loaded.Version("package"),
                    ExpectedCaptureChecksum = expected,
                    VerifiedRunId = _ => $"{job.Id.Suffix}-{scope}",
                }, cancellationToken, persistL0: true, beforePersist: Checkpoint);
                return (result.Lines.Count, $"lines={result.Lines.Count}");
            }
        }

        return job with
        {
            Outputs = [new StageArtifact(projectId, new Checksum
            {
                Algorithm = "recognize-counts",
                Digest = $"surfaces={done};lines={lines};failed={failed};skipped={skipped}",
            }), .. receipts],
        };

        void Record(EntityId target, string result) =>
            receipts.Add(new StageArtifact(target, new Checksum { Algorithm = "recognition-page", Digest = result }));

        void Checkpoint()
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProjectJobAuthorization.Checkpoint(job, authorize);
            if (jobs?.Find(job.Id)?.Status == JobStatus.Cancelled)
                throw new OperationCanceledException();
        }

        void RequireBoundModel()
        {
            try
            {
                var artifact = ProjectPageJobSelection.RecognitionModel(package.Name, ModelPackageCatalog.RecognitionFingerprint(package));
                if (artifact == input.Artifact) return;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // Movement or replacement during an install is equivalent to a changed checkpoint.
            }
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.ModelIncompatible,
                Scope = job.Id.ToString(),
                Message = "The installed model changed after this job was queued. Queue a new job with the current model.",
            });
        }
    }

}
