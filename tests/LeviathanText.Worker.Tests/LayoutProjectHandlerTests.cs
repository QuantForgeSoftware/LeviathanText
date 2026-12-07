using System.Net;
using System.Net.Http.Headers;
using LeviathanText.Contracts;
using LeviathanText.Application;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using SkiaSharp;
using Xunit;

namespace LeviathanText.Worker.Tests;

/// <summary>
/// Batch layout across a project: image-only surfaces get detected; surfaces with existing
/// layout are skipped (never overwritten); counts are reported in the output artifact.
/// </summary>
public sealed class LayoutProjectHandlerTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"lt-layproj-{Guid.NewGuid():N}.db");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"lt-layproj-img-{Guid.NewGuid():N}");

    public LayoutProjectHandlerTests() => Directory.CreateDirectory(_dir);

    private string WriteImage(string name)
    {
        var path = Path.Combine(_dir, name + ".png");
        using var surface = SKSurface.Create(new SKImageInfo(240, 160));
        surface.Canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        surface.Canvas.DrawRect(new SKRect(20, 30, 220, 50), paint);
        surface.Canvas.DrawRect(new SKRect(20, 100, 220, 120), paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
        return path;
    }

    private static NativeSurface ImageOnly(string suffix, string imagePath) => new()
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
            ImageLocation = imagePath,
        }],
        Regions = [],
        Lines = [],
    };

    private NativeProject Seed(LocalStore store)
    {
        var withLayout = ImageOnly("done", WriteImage("done")) with
        {
            Regions = [new NativeRegion
            {
                Id = new EntityId(EntityKind.Region, "reg-done"),
                FrameRef = new EntityId(EntityKind.Capture, "cap-done"),
                Polygon = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)],
                LayoutSource = LayoutSource.Manual,
                ReadingOrderIndex = 0,
            }],
            Lines = [new NativeLine
            {
                Id = new EntityId(EntityKind.Line, "ln-done"),
                RegionId = new EntityId(EntityKind.Region, "reg-done"),
                FrameRef = new EntityId(EntityKind.Capture, "cap-done"),
                Polygon = [new(1, 1), new(9, 1), new(9, 9), new(1, 9)],
                Baseline = [new(1, 8), new(9, 8)],
            }],
        };

        var project = new NativeProject
        {
            Id = new EntityId(EntityKind.Collection, "col-layout-batch"),
            Name = "layout-batch",
            Objects = [new NativeObject
            {
                Id = new EntityId(EntityKind.PhysicalObject, "obj"),
                Surfaces = [ImageOnly("a", WriteImage("a")), ImageOnly("b", WriteImage("b")), withLayout],
            }],
        };
        store.SaveProject(project);
        return project;
    }

    [Fact]
    public void Revoked_membership_stops_before_the_next_surface_and_retains_the_completed_surface()
    {
        using var store = new LocalStore(_db);
        var project = Seed(store);
        var owner = store.CreateUser("batch-owner", UserRole.Annotator, "fixture-batch-hash");
        store.AddProjectMember(project.Id, owner.Id);
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "revoked-batch"), Type = LayoutProjectHandler.JobType,
            Inputs = [new StageArtifact(project.Id, new Checksum { Algorithm = "project", Digest = "" })],
            Owner = new AgentRef { Id = owner.Id, IsModel = false }, Status = JobStatus.Pending,
            BoundProjectId = project.Id,
        };
        var jobs = new Program.LocalStoreJobStore(store);
        jobs.Save(job);
        bool Authorized(JobRecord current) => ProjectJobAuthorization.CanExecute(store, current);
        int started = 0;
        var handler = new LayoutProjectHandler(store, jobs: jobs, authorize: Authorized, modelResolver: _ =>
        {
            // Revoke after this surface's checkpoint, while its work is already admitted.
            started++;
            store.RemoveProjectMember(project.Id, owner.Id);
            return null;
        });
        var worker = new WorkerHost(jobs, [handler], authorize: Authorized);

        var finished = Assert.IsType<JobRecord>(worker.RunNext());

        Assert.Equal(JobStatus.Cancelled, finished.Status);
        Assert.Equal(ErrorCode.Cancelled, finished.Failure!.Code);
        Assert.Equal(0, finished.RetriesUsed);
        Assert.Equal(1, started);
        var surfaces = store.LoadProject(project.Id)!.Objects[0].Surfaces;
        Assert.NotEmpty(surfaces[0].Lines);
        Assert.Empty(surfaces[1].Lines);
        Assert.Single(surfaces[2].Lines);
        Assert.Null(worker.RunNext());
    }

    [Fact]
    public void Selected_layout_checks_access_before_writing_an_in_flight_page()
    {
        using var store = new LocalStore(_db);
        var project = store.LoadProject(Seed(store).Id)!;
        var pages = project.Objects[0].Surfaces;
        var owner = store.CreateUser("selected-layout-owner", UserRole.Annotator, "fixture-hash");
        store.AddProjectMember(project.Id, owner.Id);
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "revoked-selected-layout"),
            Type = LayoutProjectHandler.JobType,
            Inputs = [new StageArtifact(project.Id, new Checksum { Algorithm = "project", Digest = "" }),
                .. ProjectPageJobSelection.Capture(project, [pages[0].Id, pages[1].Id])],
            Owner = new AgentRef { Id = owner.Id, IsModel = false }, Status = JobStatus.Pending,
            BoundProjectId = project.Id,
        };
        var jobs = new Program.LocalStoreJobStore(store);
        jobs.Save(job);
        bool Authorized(JobRecord current) => ProjectJobAuthorization.CanExecute(store, current);
        int started = 0;
        var handler = new LayoutProjectHandler(store, jobs: jobs, authorize: Authorized, modelResolver: _ =>
        {
            if (++started == 2) store.RemoveProjectMember(project.Id, owner.Id);
            return null;
        });
        var worker = new WorkerHost(jobs, [handler], authorize: Authorized);

        var finished = Assert.IsType<JobRecord>(worker.RunNext());

        Assert.Equal(2, started);
        Assert.Equal(JobStatus.Cancelled, finished.Status);
        Assert.Equal(ErrorCode.Cancelled, finished.Failure!.Code);
        Assert.Equal(0, finished.RetriesUsed);
        var current = store.LoadProject(project.Id)!;
        Assert.Equal(project.Version + 1, current.Version);
        Assert.NotEmpty(current.Objects[0].Surfaces[0].Lines);
        Assert.Empty(current.Objects[0].Surfaces[1].Lines);
        Assert.Equal(pages[2].Lines[0].Id, Assert.Single(current.Objects[0].Surfaces[2].Lines).Id);
    }

    [Fact]
    public void Selected_layout_publishes_remote_crop_binding_with_its_geometry_after_a_competing_save()
    {
        CheckRemoteCapture(revokeAccess: false);
    }

    [Fact]
    public void Selected_layout_revocation_during_remote_read_leaves_capture_and_layout_exact()
    {
        CheckRemoteCapture(revokeAccess: true);
    }

    [Fact]
    public void A_named_batch_with_no_matching_profile_fails_without_resolving_the_default_model_or_writing_layout()
    {
        using var store = new LocalStore(_db);
        var seed = Seed(store);
        var project = store.LoadProject(seed.Id)!;
        var page = project.Objects[0].Surfaces[0];
        var capture = page.Captures[0];
        string sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(capture.ImageLocation)));
        var pinned = new NamedLayoutJob(page.Kind, "example", new string('a', 64));
        var requested = new NamedLayoutJob.Page(page.Id, capture.Id, capture.Frame.ImageRef, sha);
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "missing-named-layout"), Type = LayoutProjectHandler.JobType, Status = JobStatus.Pending,
            Inputs = [pinned.ProfileInput(project.Id), NamedLayoutJob.PageInput(requested)],
            Owner = new AgentRef { Id = "generated", IsModel = false },
        };
        var jobs = new Program.LocalStoreJobStore(store);
        jobs.Save(job);
        int lookups = 0;
        var handler = new LayoutProjectHandler(store, imageResolver: null, jobs,
            modelResolver: _ => throw new InvalidOperationException("Named batch must never use the default model."),
            authorize: null, namedResolver: profile =>
            {
                Assert.Equal(pinned, profile);
                lookups++;
                return null;
            });
        var worker = new WorkerHost(jobs, [handler]);
        var saved = Assert.IsType<JobRecord>(worker.RunNext());
        Assert.Equal(JobStatus.Failed, saved.Status);
        Assert.Equal(ErrorCode.ChecksumMismatch, saved.Failure?.Code);
        Assert.Equal("layout-profile-changed", Assert.Single(saved.Outputs).Artifact.Digest);
        Assert.Equal(1, lookups);
        Assert.Equal(NativeJson.Save(project), NativeJson.Save(store.LoadProject(project.Id)!));
    }

    private void CheckRemoteCapture(bool revokeAccess)
    {
        using var store = new LocalStore(_db);
        var project = store.LoadProject(Seed(store).Id)!;
        var physicalObject = Assert.Single(project.Objects);
        var surface = physicalObject.Surfaces[0];
        var capture = Assert.Single(surface.Captures);
        var image = File.ReadAllBytes(capture.ImageLocation);
        var remote = capture with { ImageLocation = "https://fixture.invalid/remote.png" };
        store.SaveProject(project with { Objects = [physicalObject with
        {
            Surfaces = [surface with { Captures = [remote] }, .. physicalObject.Surfaces.Skip(1)],
        }] });
        var before = store.LoadProject(project.Id)!;
        var editor = store.CreateUser("Remote fixture editor", UserRole.Annotator, "fixture-key");
        store.AddProjectMember(project.Id, editor.Id);
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "selected-remote-layout"),
            Type = LayoutProjectHandler.JobType,
            Owner = new AgentRef { Id = editor.Id, IsModel = false }, Status = JobStatus.Pending,
            BoundProjectId = project.Id,
            Inputs = [new StageArtifact(project.Id, new Checksum { Algorithm = "project", Digest = "" }),
                .. ProjectPageJobSelection.Capture(before, [surface.Id])],
        };
        int downloads = 0;
        using var http = new HttpClient(new ImageFixtureHandler(image, () =>
        {
            if (++downloads != 1) return;
            if (revokeAccess) store.RemoveProjectMember(project.Id, editor.Id);
            else store.SaveProject(store.LoadProject(project.Id)! with { Name = "Competing collection title" });
        }));
        var cache = Path.Combine(_dir, "remote-cache");
        bool Authorized(JobRecord record) => ProjectJobAuthorization.CanExecute(store, record);
        var jobs = new MemoryJobStore();
        jobs.Save(job);
        var host = new WorkerHost(jobs, [new LayoutProjectHandler(store, new ImageResolver(store, cache, http), jobs,
            authorize: Authorized)], authorize: Authorized);

        var finished = Assert.IsType<JobRecord>(host.RunNext());
        var after = store.LoadProject(project.Id)!;
        var observed = after.Objects[0].Surfaces[0];
        if (revokeAccess)
        {
            Assert.Equal(JobStatus.Cancelled, finished.Status);
            Assert.Equal(before.Version, after.Version);
            Assert.Equal(remote, Assert.Single(observed.Captures));
            Assert.Empty(observed.Lines);
            Assert.Empty(Directory.EnumerateFiles(cache));
            Assert.Equal(1, downloads);
        }
        else
        {
            Assert.Equal(JobStatus.Succeeded, finished.Status);
            Assert.Equal(before.Version + 2, after.Version);
            Assert.Equal("Competing collection title", after.Name);
            var rebound = Assert.Single(observed.Captures);
            Assert.Equal(rebound.Id, remote.Id);
            Assert.Equal(rebound.Frame.ImageRef, remote.Frame.ImageRef);
            Assert.Equal("sha256", rebound.Frame.ImageChecksum.Algorithm);
            Assert.Equal(image, File.ReadAllBytes(rebound.ImageLocation));
            Assert.NotEmpty(observed.Lines);
            Assert.Single(Directory.EnumerateFiles(cache));
            Assert.Equal(2, downloads);
        }
    }

    [Fact]
    public void Detects_missing_layout_and_skips_existing()
    {
        using var store = new LocalStore(_db);
        var project = Seed(store);

        var job = new JobRecord
        {
            Id = new EntityId(EntityKind.Job, "j-layout-project"),
            Type = LayoutProjectHandler.JobType,
            Inputs = [new StageArtifact(project.Id, new Checksum { Algorithm = "project", Digest = "" })],
            Owner = new AgentRef { Id = "test", IsModel = false },
            Status = JobStatus.Pending,
        };
        var jobs = new MemoryJobStore();
        jobs.Save(job);
        var host = new WorkerHost(jobs, [new LayoutProjectHandler(store)]);

        var finished = host.RunNext();
        Assert.Equal(JobStatus.Succeeded, finished!.Status);
        var digest = Assert.Single(finished.Outputs).Artifact.Digest;
        Assert.StartsWith("surfaces=2;lines=", digest);
        Assert.Contains(";failed=0;skipped=1", digest);

        var reloaded = store.LoadProject(project.Id)!;
        var surfaces = reloaded.Objects[0].Surfaces;
        Assert.All(surfaces.Take(2), s =>
        {
            Assert.NotEmpty(s.Regions);
            Assert.NotEmpty(s.Lines);
            Assert.Equal(LayoutSource.Automatic, s.Regions[0].LayoutSource);
        });
        // Existing manual layout untouched.
        Assert.Single(surfaces[2].Lines);
        Assert.Equal(LayoutSource.Manual, surfaces[2].Regions[0].LayoutSource);
    }

    [Fact]
    public void Selected_layout_respects_source_replacement_and_preserves_unselected_pages()
    {
        using var store = new LocalStore(_db);
        var project = Seed(store);
        var selected = project.Objects[0].Surfaces[1];
        var input = new StageArtifact(project.Id, new Checksum { Algorithm = "project", Digest = "" });
        var job = new JobRecord
        {
            Id = new(EntityKind.Job, "selected-layout"),
            Type = LayoutProjectHandler.JobType,
            Inputs = [input, .. ProjectPageJobSelection.Capture(project, [selected.Id])],
            Owner = new AgentRef { Id = "fixture", IsModel = false },
            Status = JobStatus.Pending,
        };
        var storage = project.Objects[0];
        var primary = selected.Captures[0];
        var updated = selected with
        {
            Captures = [primary with { Frame = primary.Frame with
            {
                ImageChecksum = new Checksum
                {
                    Algorithm = "sha256",
                    Digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(primary.ImageLocation!))),
                },
            } }],
        };
        var current = store.LoadProject(project.Id)!;
        store.SaveProject(current with { Objects = [storage with { Surfaces = [storage.Surfaces[0], updated, storage.Surfaces[2]] }] });

        var handler = new LayoutProjectHandler(store);
        var stale = handler.Execute(job, CancellationToken.None);
        Assert.Equal("source-changed", stale.Outputs.Single(record => record.Entity == selected.Id).Artifact.Digest);
        Assert.Empty(store.LoadProject(project.Id)!.Objects[0].Surfaces[1].Lines);

        current = store.LoadProject(project.Id)!;
        var competing = new OneCompetingProjectSave(store, project => project with { Name = "Concurrent collection title" });
        var fresh = new LayoutProjectHandler(competing).Execute(job with
            { Inputs = [input, .. ProjectPageJobSelection.Capture(current, [selected.Id])] },
            CancellationToken.None);
        Assert.StartsWith("lines=", fresh.Outputs.Single(record => record.Entity == selected.Id).Artifact.Digest);
        Assert.True(competing.DidCompete);
        var latest = store.LoadProject(project.Id)!;
        Assert.Equal("Concurrent collection title", latest.Name);
        var observed = latest.Objects[0].Surfaces;
        Assert.Empty(observed[0].Lines);
        Assert.NotEmpty(observed[1].Lines);
        Assert.Single(observed[2].Lines);
        Assert.Equal(storage.Surfaces[2].Lines[0].Id, observed[2].Lines[0].Id);
    }

    public void Dispose()
    {
        if (File.Exists(_db)) File.Delete(_db);
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}

internal sealed class OneCompetingProjectSave(IProjectStore inner, Func<NativeProject, NativeProject> update) : IProjectStore
{
    public bool DidCompete { get; private set; }

    public long SaveProject(NativeProject project)
    {
        if (!DidCompete)
        {
            DidCompete = true;
            inner.SaveProject(update(inner.LoadProject(project.Id)!));
        }
        return inner.SaveProject(project);
    }

    public NativeProject? LoadProject(EntityId id) => inner.LoadProject(id);
    public IReadOnlyList<(EntityId Id, string Name)> ListProjects() => inner.ListProjects();
}

internal sealed class ImageFixtureHandler(byte[] image, Action beforeResponse) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        beforeResponse();
        var content = new ByteArrayContent(image);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}
