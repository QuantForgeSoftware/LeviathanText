using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Layout;

namespace LeviathanText.Worker;

/// <summary>
/// Durable batch layout: first input artifact entity = target project. Every surface with a
/// capture and no regions is detected; surfaces that already have layout are skipped (never
/// overwritten). Failures are isolated per surface and reported in the output counts.
/// </summary>
public sealed class LayoutProjectHandler(IProjectStore store, ImageResolver? imageResolver, IJobStore? jobs,
    Func<string, PatchLayoutModel?>? modelResolver, Func<JobRecord, bool>? authorize,
    Func<NamedLayoutJob, NamedLayoutProfile?>? namedResolver) : IJobHandler
{
    public LayoutProjectHandler(IProjectStore store, ImageResolver? imageResolver = null, IJobStore? jobs = null,
        Func<string, PatchLayoutModel?>? modelResolver = null, Func<JobRecord, bool>? authorize = null)
        : this(store, imageResolver, jobs, modelResolver, authorize, namedResolver: null) { }

    public const string JobType = "layout.project";

    public string Type => JobType;

    public JobRecord Execute(JobRecord job, CancellationToken cancellationToken)
    {
        var input = job.Inputs.FirstOrDefault()
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = job.Id.ToString(),
                Message = "layout.project needs the target project as its first input artifact.",
            });

        if (input.Entity.Kind != EntityKind.Collection)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = input.Entity.ToString(),
                Message = "layout.project input entity must be the target project.",
            });

        var project = store.LoadProject(input.Entity)
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = input.Entity.ToString(),
                Message = "Target project not found.",
            });

        var named = NamedLayoutJob.ReadProfile(input);
        var service = new LayoutService(store, named is null ? imageResolver : null);
        var selected = named is null ? ProjectPageJobSelection.Read(job) : ProjectPageJobSelection.ReadNamedLayout(job);
        if (named is not null)
        {
            Checkpoint();
            if (selected.Count is 0 or > NamedLayoutJob.MaxPages)
                return NamedProfileFailure("The named layout job has no valid selected pages.");
        }
        using var profile = named is null ? null : OpenNamed(named);
        if (named is not null && profile is null)
            return NamedProfileFailure("The worker's layout profile changed or is unavailable.");
        bool searchColumns = selected.Count != 0 && input.Artifact.Digest == ProjectPageJobSelection.WritingColumns;
        var targets = selected.Count == 0
            ? project.Objects.SelectMany(obj => obj.Surfaces).Select(surface => surface.Id).ToArray()
            : selected.Keys.ToArray();
        int detected = 0, lines = 0, failed = 0, skipped = 0;
        var pageResults = new List<StageArtifact>();

        foreach (var target in targets)
        {
            Checkpoint();
            try
            {
                var (count, status) = selected.Count == 0
                    ? SavePage() : ProjectPageWriteRetry.Run(SavePage, Checkpoint);
                if (count is { } completed)
                {
                    detected++;
                    lines += completed;
                }
                else skipped++;
                Record(target, status);
            }
            catch (LeviathanException error) when (selected.Count != 0 && error.Error.Code == ErrorCode.RevisionConflict)
            {
                failed++;
                Record(target, "project-conflict");
            }
            catch (EmptyNamedLayoutException)
            {
                skipped++;
                Record(target, "no-lines");
            }
            catch (LeviathanException error) when (named is not null
                && (error.Error.Code is ErrorCode.ChecksumMismatch or ErrorCode.FrameUnregistered))
            {
                failed++;
                Record(target, "source-changed");
            }
            catch (Exception error) when (error is not OperationCanceledException
                and not LeviathanException { Error.Code: ErrorCode.Cancelled })
            {
                failed++;
                Record(target, "failed");
            }

            (int? Count, string Status) SavePage()
            {
                var current = store.LoadProject(input.Entity);
                var surface = current?.Objects.SelectMany(obj => obj.Surfaces).SingleOrDefault(item => item.Id == target);
                if (current is null || surface is null || surface.Captures.Count == 0)
                    return (null, "capture-unavailable");
                if (named is null && selected.TryGetValue(target, out var frame)
                    && ProjectPageJobSelection.LayoutFrameDigest(surface.Captures[0]) != frame)
                    return (null, "source-changed");
                if (surface.Regions.Count > 0 || selected.Count != 0 && surface.Lines.Count > 0)
                    return (null, "already-has-layout");
                if (named is not null)
                {
                    if (!string.Equals(named.Kind, surface.Kind, StringComparison.OrdinalIgnoreCase)
                        || NamedLayoutJob.Source(surface) is not { } source
                        || NamedLayoutJob.PageInput(source).Artifact.Digest != selected[target])
                        return (null, "source-changed");
                    var pinned = new Checksum { Algorithm = "sha256", Digest = source.Sha256.ToLowerInvariant() };
                    var applied = profile!.Detect(service, current, target, source.FrameRef, pinned, beforePersist: Checkpoint,
                        beforeLayoutWrite: static proposed =>
                        {
                            if (proposed.Lines.Count == 0) throw new EmptyNamedLayoutException();
                        });
                    return applied.LineCount == 0 ? (null, "no-lines") : (applied.LineCount, $"lines={applied.LineCount}");
                }
                var model = modelResolver?.Invoke(surface.Kind);
                if (searchColumns && model is null)
                    return (null, "layout-model-unavailable");
                var outcome = service.Detect(current, target, model: model, detectColumns: searchColumns,
                    requireColumnSplit: searchColumns, recoverTiltedGutter: searchColumns,
                    checkFourColumns: searchColumns, checkThreeColumns: searchColumns,
                    beforePersist: selected.Count != 0 ? Checkpoint : null);
                return (outcome.LineCount, $"lines={outcome.LineCount}");
            }
        }

        if (detected == 0 && failed == 0 && selected.Count == 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = input.Entity.ToString(),
                Details = new Dictionary<string, string> { ["skipped"] = skipped.ToString() },
                Message = "No surface needed layout detection (all have layout or no capture).",
            });

        return job with
        {
            Outputs = [new StageArtifact(input.Entity, new Checksum
            {
                Algorithm = "layout-counts",
                Digest = $"surfaces={detected};lines={lines};failed={failed};skipped={skipped}",
            }), .. pageResults],
        };

        void Record(EntityId surfaceId, string status)
        {
            if (selected.Count != 0)
                pageResults.Add(new StageArtifact(surfaceId, new Checksum { Algorithm = "layout-page", Digest = status }));
        }

        NamedLayoutProfile? OpenNamed(NamedLayoutJob requested)
        {
            try
            {
                var loaded = namedResolver?.Invoke(requested);
                if (loaded is null || loaded.Version == requested.Version) return loaded;
                loaded.Dispose();
                return null;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                return null;
            }
        }

        JobRecord NamedProfileFailure(string message) => job with
        {
            Status = JobStatus.Failed,
            Failure = new LeviathanError { Code = ErrorCode.ChecksumMismatch, Scope = job.Id.ToString(), Message = message },
            Outputs = selected.Keys.Select(surface => new StageArtifact(surface,
                new Checksum { Algorithm = "layout-page", Digest = "layout-profile-changed" })).ToArray(),
        };

        void Checkpoint()
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProjectJobAuthorization.Checkpoint(job, authorize);
            if (jobs?.Find(job.Id)?.Status == JobStatus.Cancelled)
                throw new OperationCanceledException();
        }
    }

    private sealed class EmptyNamedLayoutException : Exception;
}
