using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using LeviathanText.Recognition;
using LeviathanText.Training;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class ReviewedDatasetHttpTests
{
    private const string ReaderKey = "test-dataset-reader";
    private const string GreekLabel = "Ἰησοῦς λόγον,";

    [Fact]
    public async Task Freezes_exact_current_accepted_labels_and_original_objects_by_split()
    {
        using var fixture = new Store();
        var primary = fixture.Project.Objects[0];
        var held = fixture.Project.Objects[1];
        var requested = new[]
        {
            Target(primary, primary.Surfaces[0], "train"), Target(primary, primary.Surfaces[1], "train"),
            Target(held, held.Surfaces[0], "dev"),
        };
        string before = NativeJson.Save(fixture.Project);
        using var response = await fixture.Get(fixture.Project, requested);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("application/zip", response.Content.Headers.ContentType!.MediaType);
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        using var again = await fixture.Get(fixture.Project, requested);
        Assert.Equal(bytes, await again.Content.ReadAsByteArrayAsync());
        using var zip = new ZipArchive(new MemoryStream(bytes));
        Assert.Equal(["dataset.json", "sources/001.png", "sources/002.png", "sources/003.png"], zip.Entries.Select(entry => entry.FullName));
        string manifest = Encoding.UTF8.GetString(await Member(zip.Entries[0]));
        Assert.DoesNotContain("HIDDEN", manifest);
        Assert.DoesNotContain(fixture.Factory.Root, manifest);
        Assert.DoesNotContain("generated-reviewer", manifest);
        var data = ContractJson.FromJson<ReviewedDatasetSnapshot>(manifest);
        Assert.Equal(ReviewedDatasetSnapshot.FormatName, data.Format);
        Assert.Equal(fixture.Project.Id, data.ProjectId);
        Assert.Equal(fixture.Project.Version, data.ProjectVersion);
        Assert.Equal(["train", "train", "dev"], data.Pages.Select(page => page.Partition));
        Assert.Equal(primary.Id, data.Pages[0].ObjectId);
        Assert.Equal(primary.Id, data.Pages[1].ObjectId);
        Assert.Equal(held.Id, data.Pages[2].ObjectId);
        for (int index = 0; index < data.Pages.Count; index++)
        {
            var item = data.Pages[index];
            var row = Assert.Single(item.Lines);
            Assert.Equal(GreekLabel, row.Text);
            Assert.Equal("accept-" + item.SurfaceId.Suffix, Assert.Single(row.AcceptedDecisionIds));
            var original = fixture.Project.Objects.SelectMany(owner => owner.Surfaces).Single(page => page.Id == item.SurfaceId);
            Assert.Equal(original.Lines[0].Polygon, row.Polygon);
            Assert.Equal(original.Lines[0].Baseline, row.Baseline);
            var capture = Assert.Single(original.Captures);
            byte[] packaged = await Member(zip.GetEntry(item.ImageEntry)!);
            Assert.Equal(File.ReadAllBytes(capture.ImageLocation), packaged);
            Assert.Equal(capture.Frame.ImageChecksum.Digest, item.SourceSha256);
            Assert.Equal(2, item.Exclusions["current-l1-not-accepted"]);
            Assert.Equal(1, item.Exclusions["invalid-current-l1-binding"]);
            Assert.Equal(1, item.Exclusions["editorial-supply-present"]);
            Assert.Equal(1, item.Exclusions["requires-human-current-l1"]);
            Assert.Equal(1, item.Exclusions["uncertain-or-unresolved-text"]);
            Assert.Equal(1, item.Exclusions["invalid-source-geometry"]);
        }
        Assert.Equal(before, NativeJson.Save(fixture.Project));
        var input = Path.Combine(fixture.Factory.Root, "reviewed-training.zip");
        await File.WriteAllBytesAsync(input, bytes);
        var loaded = ReviewedDatasetLoader.Load(input, LinePreprocessingProfile.P01Otsu(CrnnModel.InputHeight));
        Assert.Equal(2, loaded.Lines.Train.Count);
        Assert.Single(loaded.Lines.Dev);
        Assert.Empty(loaded.Lines.TestLocked);
        Assert.All(loaded.Lines.Train.Concat(loaded.Lines.Dev), row =>
        {
            Assert.Equal(GreekLabel, row.Text);
            Assert.Equal(CrnnModel.InputHeight, row.Image.Height);
            Assert.True(row.Image.Width > 8);
        });
        using var legacy = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{fixture.Project.Id}/training-export");
        legacy.Headers.Add("X-Api-Key", ReaderKey);
        using var classic = await fixture.Client.SendAsync(legacy);
        classic.EnsureSuccessStatusCode();
        Assert.Contains("leviathantext-training-lines", await classic.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rejects_foreign_stale_duplicated_locked_or_mixed_object_selection()
    {
        using var fixture = new Store();
        var (train, dev) = (fixture.Project.Objects[0], fixture.Project.Objects[1]);
        var trainPage = train.Surfaces[0];
        var devPage = Assert.Single(dev.Surfaces);
        string first = Target(train, trainPage, "train"), last = Target(dev, devPage, "dev");
        using var anonymous = await fixture.Get(fixture.Project, [first, last], key: null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var forbiddenProject = fixture.Project with { Id = new EntityId(EntityKind.Collection, "private"), Version = 0 };
        fixture.Db.SaveProject(forbiddenProject);
        using var forbidden = await fixture.Get(fixture.Db.LoadProject(forbiddenProject.Id)!, [first, last]);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var stale = await fixture.Get(fixture.Project with { Version = fixture.Project.Version + 2 }, [first, last]);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var wrongSha = await fixture.Get(fixture.Project, [first, last[..^64] + new string('a', 64)]);
        Assert.Equal(HttpStatusCode.PreconditionFailed, wrongSha.StatusCode);
        using var mixed = await fixture.Get(fixture.Project, [first, Target(train, train.Surfaces[1], "dev")]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mixed.StatusCode);

        var cloned = devPage with
        {
            Captures = [devPage.Captures[0] with { Frame = devPage.Captures[0].Frame with
            {
                ImageChecksum = trainPage.Captures[0].Frame.ImageChecksum,
            } }],
        };
        var sourceCopy = dev with { Surfaces = [cloned] };
        await Refuse(fixture.Project with { Objects = [train, sourceCopy] },
            [first, Target(sourceCopy, cloned, "dev")], "repeat the same source image");

        var shared = new Dictionary<string, string> { ["iiif-manifest"] = "https://example.invalid/shared-codex" };
        await Refuse(fixture.Project with { Objects = [train with { ExternalRefs = shared }, dev with { ExternalRefs = shared }] },
            [first, last], "cannot cross");
        var locked = dev with { Surfaces = [devPage with { Lines = [.. devPage.Lines.Select(line => line with { Split = "test-locked" })] }] };
        await Refuse(fixture.Project with { Objects = [train, locked] }, [first, last], "reserved, mixed or different");
        var noReview = dev with { Surfaces = [devPage with { ReviewDecisions = [] }] };
        await Refuse(fixture.Project with { Objects = [train, noReview] }, [first, last], "no accepted, clean");

        fixture.Db.SaveProject(fixture.Project with { Objects = [train, dev] });
        File.WriteAllText(devPage.Captures[0].ImageLocation, "changed");
        using var drift = await fixture.Get(fixture.Project, [first, last]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, drift.StatusCode);
        Assert.Contains("differs from its recorded SHA-256", await drift.Content.ReadAsStringAsync());

        async Task Refuse(NativeProject project, string[] targets, string reason)
        {
            fixture.Db.SaveProject(project);
            var current = fixture.Project;
            var before = NativeJson.Save(current);
            using var response = await fixture.Get(current, targets);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains(reason, await response.Content.ReadAsStringAsync());
            Assert.Equal(before, NativeJson.Save(fixture.Project));
        }
    }

    private static string Target(NativeObject owner, NativeSurface surface, string split)
    {
        var capture = surface.Captures[0];
        return $"{split}~{owner.Id}~{surface.Id}~{capture.Id}~{capture.Frame.ImageRef}~{capture.Frame.ImageChecksum.Digest}";
    }

    private static async Task<byte[]> Member(ZipArchiveEntry entry)
    {
        await using var stream = entry.Open();
        using var output = new MemoryStream();
        await stream.CopyToAsync(output);
        return output.ToArray();
    }

    private static NativeSurface Page(string name, string root, SKColor color)
    {
        var surfaceId = new EntityId(EntityKind.Surface, name);
        var captureId = new EntityId(EntityKind.Capture, name);
        var region = new NativeRegion { Id = new(EntityKind.Region, name), FrameRef = captureId };
        using var bitmap = new SKBitmap(120, 80);
        bitmap.Erase(color);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        byte[] bytes = encoded.ToArray();
        string path = Path.Combine(root, name + ".png");
        File.WriteAllBytes(path, bytes);
        var capture = new NativeCapture
        {
            Id = captureId, ImageLocation = path, WidthPx = 120, HeightPx = 80,
            Frame = new CoordinateFrame
            {
                ImageRef = captureId, ImageChecksum = new Checksum
                {
                    Algorithm = "sha256", Digest = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                },
            },
        };
        var lines = new List<NativeLine>();
        var revisions = new List<TextRevision>();
        var reviews = new List<ReviewDecision>();
        for (int index = 0; index < 8; index++)
        {
            var lineId = new EntityId(EntityKind.Line, $"{name}-{index}");
            var revisionId = new EntityId(EntityKind.TranscriptionRevision, $"{name}-{index}");
            var revision = new TextRevision
            {
                Id = revisionId, ScopeId = lineId, Text = index == 0 ? GreekLabel : $"HIDDEN-{index}",
                Layer = index == 3 ? TextLayer.L2Editorial : TextLayer.L1Diplomatic,
                Author = new AgentRef { Id = "labeler", IsModel = index == 4 }, CreatedAt = DateTimeOffset.UnixEpoch,
            };
            var line = new NativeLine
            {
                Id = lineId, RegionId = region.Id, FrameRef = captureId, DiplomaticRevisionId = revisionId,
                Polygon = index == 7 ? [new(1, 1), new(1, 1), new(3, 3)] : [new(3.25, 5), new(80, 5), new(80, 25), new(3.25, 25)],
                Baseline = [new(5.125, 19), new(79.5, 19)],
            };
            lines.Add(line);
            revisions.Add(revision);
            var decision = new ReviewDecision
            {
                Id = index == 0 ? "accept-" + name : $"accept-{name}-{index}", LineId = lineId, RevisionId = revisionId,
                Reviewer = "generated-reviewer", Outcome = ReviewOutcome.Accept, At = DateTimeOffset.UnixEpoch.AddMinutes(1),
            };
            if (index == 1)
            {
                var oldRevision = revision with { Id = new EntityId(EntityKind.TranscriptionRevision, $"{name}-old") };
                revisions.Add(oldRevision);
                reviews.Add(decision with { RevisionId = oldRevision.Id });
            }
            else
                reviews.Add(decision);
            if (index == 0)
                reviews.Add(decision with { Id = "superseded-" + name, Outcome = ReviewOutcome.Dispute, At = DateTimeOffset.UnixEpoch });
            if (index == 2)
                reviews.Add(decision with { Id = "dispute-" + name, Reviewer = "generated-reviewer-2", Outcome = ReviewOutcome.Dispute });
        }

        return new NativeSurface
        {
            Id = surfaceId, Kind = "codex-page", Captures = [capture], Regions = [region], Lines = lines,
            Revisions = revisions, ReviewDecisions = reviews,
            Annotations =
            [
                new Annotation { Id = new(EntityKind.Annotation, name + "-unresolved"), Kind = AnnotationKind.Unclear,
                    AnchoredRevisionId = revisions.Single(revision => revision.Id.Suffix == name + "-5").Id, Range = new ScalarRange(0, 0) },
                new Annotation { Id = new(EntityKind.Annotation, name + "-supply"), Kind = AnnotationKind.SuppliedEditorial,
                    AnchoredRevisionId = revisions.Single(revision => revision.Id.Suffix == name + "-6").Id, Range = new ScalarRange(0, 1) },
            ],
        };
    }

    private sealed class Store : IDisposable
    {
        public DatasetFactory Factory { get; } = new();
        public HttpClient Client { get; }
        private readonly IServiceScope scope;
        private readonly EntityId projectId = new(EntityKind.Collection, "dataset");
        public LocalStore Db { get; }
        public NativeProject Project => Db.LoadProject(projectId)!;

        public Store()
        {
            Client = Factory.CreateClient();
            scope = Factory.Services.CreateScope();
            Db = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var first = new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "first"),
                Surfaces = [Page("first-r", Factory.Root, SKColors.Azure), Page("first-v", Factory.Root, SKColors.Bisque)],
            };
            var second = new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "second"),
                Surfaces = [Page("second-r", Factory.Root, SKColors.Chocolate)],
            };
            Db.SaveProject(new NativeProject { Id = projectId, Name = "Generated reviewed corpus", Objects = [first, second] });
            var account = Db.CreateUser("Generated dataset reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
            Db.AddProjectMember(projectId, account.Id);
        }

        public async Task<HttpResponseMessage> Get(NativeProject project, string[] targets, string? key = ReaderKey)
        {
            string parameters = string.Concat(targets.Select(item => "&target=" + Uri.EscapeDataString(item)));
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{project.Id}/reviewed-dataset.zip?version={project.Version}{parameters}");
            if (key is not null) request.Headers.Add("X-Api-Key", key);
            return await Client.SendAsync(request);
        }

        public void Dispose()
        {
            Client.Dispose();
            scope.Dispose();
            Factory.Dispose();
        }
    }

    private sealed class DatasetFactory : WebApplicationFactory<Program>
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("lt-reviewed-dataset-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(Root, "workspace.db"));
            builder.UseSetting("LeviathanText:Auth:ProjectMembership", "true");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
