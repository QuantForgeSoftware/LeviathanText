using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class ReviewRolePathTests
{
    [Theory]
    [InlineData("annotator", false, HttpStatusCode.Forbidden)]
    [InlineData("annotator", true, HttpStatusCode.Forbidden)]
    [InlineData("reader", false, HttpStatusCode.Forbidden)]
    [InlineData("reader", true, HttpStatusCode.Forbidden)]
    [InlineData("reviewer", false, HttpStatusCode.OK)]
    [InlineData("reviewer", true, HttpStatusCode.OK)]
    public async Task Equivalent_review_paths_require_the_same_role(string role, bool trailingSlash, HttpStatusCode expected)
    {
        using var factory = new Factory(); using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", "role-path-bootstrap");
        using var account = await admin.PostAsJsonAsync("/api/v1/users", new { name = "role-path-user", role });
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);
        var json = await account.Content.ReadFromJsonAsync<JsonElement>();
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Add("X-Api-Key", json.GetProperty("apiKey").GetString());
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            store.SaveProject(Project("role-path"));
        }
        foreach (string prefix in new[] { "/api/v1", "/api/v1/projects/col-role-path" })
        {
            using var response = await client.PostAsJsonAsync(prefix + "/lines/ln-role-path/review" + (trailingSlash ? "/" : ""),
                new { reviewer = "claimed-reviewer", outcome = "accept", revisionId = "rev-role-path" });
            Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
        using var verification = factory.Services.CreateScope();
        var saved = verification.ServiceProvider.GetRequiredService<LocalStore>().LoadProject(new(EntityKind.Collection, "role-path"))!;
        var decisions = saved.Objects[0].Surfaces[0].ReviewDecisions;
        Assert.Equal(expected == HttpStatusCode.OK ? 2 : 0, decisions.Count);
        Assert.Equal(expected == HttpStatusCode.OK ? 3 : 1, saved.Version);
    }

    [Fact]
    public async Task Scoped_review_uses_the_authorized_project_and_preserves_the_exact_revision_anchor()
    {
        using var factory = new Factory(membership: true);
        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", "role-path-bootstrap");
        using var reviewer = factory.CreateClient();
        reviewer.DefaultRequestHeaders.Add("X-Api-Key", "generated-scoped-reviewer");
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var owned = Project("owned-review");
        var other = Project("other-review");
        store.SaveProject(owned);
        store.SaveProject(other);
        var actor = store.CreateUser("Scoped reviewer", UserRole.Reviewer, UserKeys.Hash("generated-scoped-reviewer"));
        store.AddProjectMember(owned.Id, actor.Id);
        string route = $"/api/v1/projects/{owned.Id}/lines/ln-owned-review/review";
        var correction = new { reviewer = "caller-supplied", outcome = "correct", revisionId = "rev-owned-review", correctionText = "ἀκριβές" };
        string otherRoute = $"/api/v1/projects/{other.Id}/lines/ln-other-review/review";
        string before = await admin.GetStringAsync($"/api/v1/projects/{owned.Id}");
        string otherBefore = await admin.GetStringAsync($"/api/v1/projects/{other.Id}");
        using var anonymous = factory.CreateClient();
        using (var denied = await anonymous.PostAsJsonAsync(route, correction)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using (var privateProject = await reviewer.PostAsJsonAsync(otherRoute, correction)) Assert.Equal(HttpStatusCode.Forbidden, privateProject.StatusCode);
        using (var foreign = await reviewer.PostAsJsonAsync($"/api/v1/projects/{owned.Id}/lines/ln-other-review/review", correction))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(before, await admin.GetStringAsync($"/api/v1/projects/{owned.Id}"));

        using var reply = await reviewer.PostAsJsonAsync(route, correction);
        reply.EnsureSuccessStatusCode();
        var body = await reply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Correct", body.GetProperty("outcome").GetString());
        Assert.Equal("rev-owned-review", body.GetProperty("revisionId").GetString());
        var saved = store.LoadProject(owned.Id)!;
        var surface = saved.Objects[0].Surfaces[0];
        var record = Assert.Single(surface.ReviewDecisions);
        Assert.Equal(2, saved.Version);
        Assert.Equal(actor.Id, record.Reviewer);
        Assert.Equal(record.Id, body.GetProperty("reviewId").GetString());
        Assert.Equal(record.CorrectedRevisionId!.Value.ToString(), body.GetProperty("correctedRevisionId").GetString());
        Assert.Equal("ἀκριβές", surface.Revisions.Single(r => r.Id == record.CorrectedRevisionId).Text);
        string after = await admin.GetStringAsync($"/api/v1/projects/{owned.Id}");
        using var stale = await reviewer.PostAsJsonAsync(route, correction);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(after, await admin.GetStringAsync($"/api/v1/projects/{owned.Id}"));
        Assert.Equal(otherBefore, await admin.GetStringAsync($"/api/v1/projects/{other.Id}"));
    }

    private static NativeProject Project(string suffix)
    {
        var line = new EntityId(EntityKind.Line, suffix);
        var frame = new EntityId(EntityKind.Capture, suffix);
        var region = new EntityId(EntityKind.Region, suffix);
        var revision = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, suffix), ScopeId = line, Layer = TextLayer.L1Diplomatic,
            Text = "αβ", Author = new AgentRef { Id = "source", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, suffix), Name = "Generated review fixture", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, suffix), Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, suffix), Kind = "codex-page", Captures = [new NativeCapture
                    {
                        Id = frame, ImageLocation = "generated-role-fixture.png",
                        Frame = new CoordinateFrame { ImageRef = frame,
                            ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } },
                    }],
                    Regions = [new NativeRegion { Id = region, FrameRef = frame }],
                    Lines = [new NativeLine { Id = line, RegionId = region, FrameRef = frame, DiplomaticRevisionId = revision.Id }],
                    Revisions = [revision],
                }],
            }],
        };
    }

    private sealed class Factory(bool membership = false) : WebApplicationFactory<Program>
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"lt-role-path-{Guid.NewGuid():N}");
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(_root, "store.db"));
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LeviathanText:Auth:ApiKey"] = "role-path-bootstrap",
                    ["LeviathanText:Auth:ProjectMembership"] = membership.ToString(),
                }));
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }
    }
}
