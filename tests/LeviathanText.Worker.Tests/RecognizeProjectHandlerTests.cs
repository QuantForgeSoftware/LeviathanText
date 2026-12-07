using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using LeviathanText.Recognition;
using LeviathanText.Training;
using SkiaSharp;
using TorchSharp;
using Xunit;

namespace LeviathanText.Worker.Tests;

/// <summary>
/// Durable batch recognition across a project: each surface with lines gets L0 revisions
/// with provenance; the job output records surface and line counts.
/// </summary>
public sealed class RecognizeProjectHandlerTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"lt-recproj-{Guid.NewGuid():N}.db");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"lt-recproj-img-{Guid.NewGuid():N}");
    private readonly string _package = Path.Combine(Path.GetTempPath(), $"lt-recproj-pkg-{Guid.NewGuid():N}");

    public RecognizeProjectHandlerTests()
    {
        Directory.CreateDirectory(_dir);
        Directory.CreateDirectory(_package);
        var labels = new LabelSet(["α", "β"]);
        using var model = new CrnnModel(labels.NumClasses, hiddenSize: 8);
        model.save(CheckpointStore.ModelPath(_package, "tiny", ".best"));
        CheckpointStore.WriteMetadata(_package, "tiny", new CheckpointMetadata
        {
            Epoch = 1,
            GlobalStep = 1,
            BestValidationCer = 1.0,
            LabelSetHash = CheckpointStore.LabelSetHash(labels),
            Labels = labels.Labels,
            ConfigHash = "test",
            HiddenSize = 8,
            InputHeightPixels = CrnnModel.InputHeight,
            WidthDownsampleFactor = CrnnModel.DefaultWidthDownsampleFactor,
            TorchVersion = "test",
            CreatedAt = DateTimeOffset.UtcNow,
        }, ".best");
    }

    private string WriteImage(string name)
    {
        var path = Path.Combine(_dir, name + ".png");
        using var surface = SKSurface.Create(new SKImageInfo(200, 100));
        surface.Canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        for (int x = 10; x < 190; x += 6) surface.Canvas.DrawLine(x, 30, x + 2, 70, paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
        return path;
    }

    private NativeProject Seed(LocalStore store)
    {
        NativeSurface Surface(string suffix) => new()
        {
            Id = new EntityId(EntityKind.Surface, "surf-" + suffix),
            Kind = "page",
            Captures = [new NativeCapture
            {
                Id = new EntityId(EntityKind.Capture, "cap-" + suffix),
                Frame = new CoordinateFrame
                {
                    ImageRef = new EntityId(EntityKind.Capture, "cap-" + suffix),
                    ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
                },
                ImageLocation = WriteImage(suffix),
            }],
            Regions = [new NativeRegion
            {
                Id = new EntityId(EntityKind.Region, "reg-" + suffix),
                FrameRef = new EntityId(EntityKind.Capture, "cap-" + suffix),
                Polygon = [new(0, 0), new(200, 0), new(200, 100), new(0, 100)],
                LayoutSource = LayoutSource.Manual,
                ReadingOrderIndex = 0,
            }],
            Lines = [new NativeLine
            {
                Id = new EntityId(EntityKind.Line, "ln-" + suffix),
                RegionId = new EntityId(EntityKind.Region, "reg-" + suffix),
                FrameRef = new EntityId(EntityKind.Capture, "cap-" + suffix),
                Polygon = [new(10, 20), new(190, 20), new(190, 80), new(10, 80)],
                Baseline = [new(10, 78), new(190, 78)],
            }],
        };

        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "col-batch"),
            Name = "batch-recognition",
            Objects = [new NativeObject { Id = new EntityId(EntityKind.PhysicalObject, "obj"), Surfaces = [Surface("a"), Surface("b")] }],
        };
        store.SaveProject(project);
        return project;
    }

    [Fact]
    public void Recognizes_every_surface_and_persists_l0()
    {
        using var store = new LocalStore(_db);
        var project = Seed(store);

        var job = new JobRecord
        {
            Id = new EntityId(EntityKind.Job, "j-project-rec"),
            Type = RecognizeProjectHandler.JobType,
            Inputs = [new StageArtifact(project.Id, new Checksum
            {
                Algorithm = "model-package",
                Digest = RecognizeSurfaceHandler.PackagePrefix + _package,
            })],
            Owner = new AgentRef { Id = "test", IsModel = false },
            Status = JobStatus.Pending,
        };
        var jobs = new MemoryJobStore();
        jobs.Save(job);
        var host = new WorkerHost(jobs, [new RecognizeProjectHandler(store)]);

        var liveBefore = DisposeScopeManager.Statistics.ThreadTotalLiveCount;
        var finished = host.RunNext();
        Assert.Equal(liveBefore, DisposeScopeManager.Statistics.ThreadTotalLiveCount);
        Assert.Equal(JobStatus.Succeeded, finished!.Status);
        Assert.Equal("surfaces=2;lines=2;failed=0", Assert.Single(finished.Outputs).Artifact.Digest);

        var reloaded = store.LoadProject(project.Id)!;
        var surfaces = reloaded.Objects[0].Surfaces;
        Assert.All(surfaces, s => Assert.Single(s.Revisions, r => r.Layer == TextLayer.L0RawRecognition));
        Assert.All(surfaces, s => Assert.All(
            s.Revisions.Where(r => r.Layer == TextLayer.L0RawRecognition),
            r => Assert.True(r.Author.IsModel)));
    }

    [Fact]
    public void Selected_recognition_revocation_before_remote_body_publication_keeps_capture_and_readings_exact()
    {
        using var store = new LocalStore(_db);
        var project = store.LoadProject(Seed(store).Id)!;
        var physicalObject = Assert.Single(project.Objects);
        var target = physicalObject.Surfaces[1];
        var capture = Assert.Single(target.Captures);
        var bytes = File.ReadAllBytes(capture.ImageLocation);
        var remote = capture with { ImageLocation = "https://fixture.invalid/ocr.png" };
        store.SaveProject(project with { Objects = [physicalObject with
        {
            Surfaces = [physicalObject.Surfaces[0], target with { Captures = [remote] }],
        }] });
        var before = store.LoadProject(project.Id)!;
        var editor = store.CreateUser("Remote OCR fixture editor", UserRole.Annotator, "fixture-key");
        store.AddProjectMember(project.Id, editor.Id);
        string root = Path.GetDirectoryName(_package)!;
        var installed = Assert.IsType<ModelPackageInfo>(ModelPackageCatalog.Find(root, Path.GetFileName(_package)));
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "selected-remote-recognition"),
            Type = RecognizeProjectHandler.JobType,
            Owner = new AgentRef { Id = editor.Id, IsModel = false }, Status = JobStatus.Pending,
            BoundProjectId = project.Id,
            Inputs =
            [
                new StageArtifact(project.Id, ProjectPageJobSelection.RecognitionModel(installed.Name,
                    ModelPackageCatalog.RecognitionFingerprint(installed))),
                .. ProjectPageJobSelection.Capture(before, [target.Id], recognition: true),
            ],
        };
        var jobs = new MemoryJobStore();
        jobs.Save(job);
        string cache = Path.Combine(_dir, "remote-cache");
        bool Authorized(JobRecord record) => ProjectJobAuthorization.CanExecute(store, record);
        using var http = new HttpClient(new ImageFixtureHandler(bytes, () => store.RemoveProjectMember(project.Id, editor.Id)));
        var resolver = new ImageResolver(store, cache, http);
        var handler = new RecognizeProjectHandler(store, resolver, jobs, Authorized, root);
        var host = new WorkerHost(jobs, [handler], authorize: Authorized);

        var finished = Assert.IsType<JobRecord>(host.RunNext());
        var after = store.LoadProject(project.Id)!;
        var observed = after.Objects[0].Surfaces[1];
        Assert.Equal(JobStatus.Cancelled, finished.Status);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(remote, Assert.Single(observed.Captures));
        Assert.Empty(observed.Revisions);
        Assert.Empty(Directory.EnumerateFiles(cache));
    }

    [Fact]
    public void Selected_local_recognition_reuses_the_same_revision_and_skips_changed_geometry()
    {
        using var store = new LocalStore(_db);
        var project = store.LoadProject(Seed(store).Id)!;
        var target = project.Objects[0].Surfaces[1];
        string root = Path.GetDirectoryName(_package)!;
        var installed = Assert.IsType<ModelPackageInfo>(ModelPackageCatalog.Find(root, Path.GetFileName(_package)));
        var job = new JobRecord
        {
            Id = new EntityId(EntityKind.Job, "selected-recognition"),
            Type = RecognizeProjectHandler.JobType,
            Inputs =
            [
                new StageArtifact(project.Id, ProjectPageJobSelection.RecognitionModel(installed.Name,
                    ModelPackageCatalog.RecognitionFingerprint(installed))),
                .. ProjectPageJobSelection.Capture(project, [target.Id], recognition: true),
            ],
            Owner = new AgentRef { Id = "fixture", IsModel = false },
            Status = JobStatus.Pending,
        };
        var jobs = new MemoryJobStore();
        jobs.Save(job);
        int checkpoints = 0;
        var inFlight = new RecognizeProjectHandler(store, jobs: jobs, localModelRoot: root, authorize: _ =>
        {
            if (++checkpoints == 2)
                jobs.Update(job.Id, current => current with { Status = JobStatus.Cancelled });
            return true;
        });
        Assert.Throws<OperationCanceledException>(() => inFlight.Execute(job, CancellationToken.None));
        Assert.Equal(2, checkpoints);
        Assert.Equal(project.Version, store.LoadProject(project.Id)!.Version);
        Assert.Empty(store.LoadProject(project.Id)!.Objects[0].Surfaces[1].Revisions);

        var competing = new OneCompetingProjectSave(store, project => project with { Name = "Concurrent collection title" });
        var handler = new RecognizeProjectHandler(competing, localModelRoot: root);
        var first = handler.Execute(job, CancellationToken.None);
        Assert.Equal("lines=1", first.Outputs.Single(record => record.Entity == target.Id).Artifact.Digest);
        var before = store.LoadProject(project.Id)!;
        Assert.True(competing.DidCompete);
        Assert.Equal("Concurrent collection title", before.Name);
        var saved = before.Objects[0].Surfaces[1];
        var revision = Assert.Single(saved.Revisions);
        var second = handler.Execute(job, CancellationToken.None);
        Assert.Equal(first.Outputs, second.Outputs);
        var current = store.LoadProject(project.Id)!;
        Assert.Equal(revision.Id, Assert.Single(current.Objects[0].Surfaces[1].Revisions).Id);
        Assert.Empty(current.Objects[0].Surfaces[0].Revisions);
        var obj = current.Objects[0];
        var line = saved.Lines[0];
        var moved = saved with { Lines = [line with { Polygon = line.Polygon.Select(p => p with { X = p.X + 1 }).ToArray() }] };
        store.SaveProject(current with { Objects = [obj with { Surfaces = [obj.Surfaces[0], moved] }] });

        var stale = handler.Execute(job, CancellationToken.None);
        Assert.Equal("geometry-changed", stale.Outputs.Single(record => record.Entity == target.Id).Artifact.Digest);
        var observed = store.LoadProject(project.Id)!.Objects[0].Surfaces;
        Assert.Equal(revision.Id, Assert.Single(observed[1].Revisions).Id);
        Assert.Empty(observed[0].Revisions);

        // Even valid checkpoint metadata at the same installed name must match the queued input.
        File.AppendAllText(CheckpointStore.MetadataPath(_package, "tiny", ".best"), "\n");
        var replaced = Assert.Throws<LeviathanException>(() => handler.Execute(job, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelIncompatible, replaced.Error.Code);
        Assert.Equal(revision.Id, Assert.Single(store.LoadProject(project.Id)!.Objects[0].Surfaces[1].Revisions).Id);
    }

    public void Dispose()
    {
        if (File.Exists(_db)) File.Delete(_db);
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        if (Directory.Exists(_package)) Directory.Delete(_package, recursive: true);
    }
}
