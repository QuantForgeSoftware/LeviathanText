using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class NewTestamentEndpointTests
{
    [Fact]
    public async Task Scoped_lookup_uses_declared_diplomatic_reading_and_latest_raw_run_without_writing()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var project = ApiOrderSnapshotTests.Seed(factory);
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var first = surface.Lines[0];
        var second = surface.Lines[1] with { RegionId = surface.Regions[1].Id };
        var third = surface.Lines[2] with { RegionId = second.RegionId };
        const string verse14First = "Καὶ ὁ Λόγος σὰρξ ἐγένετο καὶ ἐσκήνωσεν ἐν ἡμῖν, καὶ ἐθεασάμεθα τὴν δόξαν αὐτῆς,";
        const string verse14Second = "δόξαν ὡς μονογενοῦς παρὰ πατρός, πλήρης χάριτος καὶ ἀληθείας.";
        const string verse18 = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς υἱὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";
        const string verse1 = "Ἐν ἀρχῇ ἦν ὁ Λόγος, καὶ ὁ Λόγος ἦν πρὸς τὸν Θεόν, καὶ Θεὸς ἦν ὁ Λόγος.";
        var currentFirst = Revision(first, verse14First, TextLayer.L1Diplomatic, seconds: 0);
        var currentSecond = Revision(second, verse14Second, TextLayer.L1Diplomatic, seconds: 0);
        surface = surface with
        {
            // Stored row order and reading-region order deliberately disagree.
            Lines = [second with { DiplomaticRevisionId = currentSecond.Id },
                first with { DiplomaticRevisionId = currentFirst.Id }, third],
            Revisions = [currentFirst, currentSecond, Revision(first, verse1, TextLayer.L1Diplomatic, seconds: 2),
                Revision(first, verse1, TextLayer.L0RawRecognition, seconds: 3),
                Revision(first, verse18, TextLayer.L0RawRecognition, seconds: 3),
                Revision(third, verse1, TextLayer.L0RawRecognition, seconds: 2),
                Revision(first, verse1, TextLayer.L0RawRecognition, seconds: 1)],
        };
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        store.SaveProject(project with { Objects = [obj with { Surfaces = [surface] }] });
        var before = NativeJson.Save(store.LoadProject(project.Id)!);
        var path = $"/api/v1/projects/{project.Id}/surfaces/{surface.Id}/identify-new-testament";

        using var diplomatic = await Lookup(path, "diplomatic");
        var literary = diplomatic.RootElement;
        Assert.True(literary.GetProperty("hasText").GetBoolean());
        Assert.Equal(2, literary.GetProperty("analyzedLines").GetInt32());
        Assert.Equal(3, literary.GetProperty("totalLines").GetInt32());
        var identified = literary.GetProperty("match");
        Assert.Equal("John 1:14", identified.GetProperty("start").GetString());
        Assert.Equal("John 1:14", identified.GetProperty("end").GetString());
        Assert.NotEmpty(identified.GetProperty("variants").EnumerateArray());

        using var raw = await Lookup(path, "raw");
        Assert.Equal("raw", raw.RootElement.GetProperty("reading").GetString());
        Assert.Equal(1, raw.RootElement.GetProperty("analyzedLines").GetInt32());
        var rawMatch = raw.RootElement.GetProperty("match");
        Assert.Equal("John 1:18", rawMatch.GetProperty("start").GetString());
        Assert.Equal("John 1:18", rawMatch.GetProperty("end").GetString());
        Assert.Empty(rawMatch.GetProperty("variants").EnumerateArray());
        Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!));

        async Task<JsonDocument> Lookup(string route, string reading)
        {
            using var response = await client.PostAsJsonAsync(route, new { reading });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Lookup_is_available_in_read_only_mode_with_current_project_membership()
    {
        using var factory = new ReadOnlyFactory();
        using var anonymous = factory.CreateClient();
        using var reader = factory.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", "new-testament-test-account-key");
        var project = ApiOrderSnapshotTests.Seed(factory);
        var empty = project.Objects[0].Surfaces[0];
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var member = store.CreateUser("passage-reader", UserRole.Reader, UserKeys.Hash("new-testament-test-account-key"));
        var scoped = $"/api/v1/projects/{project.Id}/surfaces/{empty.Id}/identify-new-testament";
        var unscoped = $"/api/v1/surfaces/{empty.Id}/identify-new-testament";
        var request = new { reading = "diplomatic" };

        using var deniedAnonymous = await anonymous.PostAsJsonAsync(scoped, request);
        Assert.Equal(HttpStatusCode.Unauthorized, deniedAnonymous.StatusCode);
        Assert.True(deniedAnonymous.Headers.CacheControl?.NoStore);
        using var deniedOutsider = await reader.PostAsJsonAsync(scoped, request);
        Assert.Equal(HttpStatusCode.Forbidden, deniedOutsider.StatusCode);
        store.AddProjectMember(project.Id, member.Id);

        foreach (var path in new[] { scoped, unscoped })
        {
            using var allowed = await reader.PostAsJsonAsync(path, request);
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
            Assert.True(allowed.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await allowed.Content.ReadAsStringAsync());
            Assert.False(json.RootElement.GetProperty("hasText").GetBoolean());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("match").ValueKind);
        }

        using var unknownMode = await reader.PostAsJsonAsync(scoped, new { reading = "editorial" });
        Assert.Equal(HttpStatusCode.BadRequest, unknownMode.StatusCode);
        var other = ApiOrderSnapshotTests.Seed(factory);
        store.AddProjectMember(other.Id, member.Id);
        using var wrongProject = await reader.PostAsJsonAsync(
            $"/api/v1/projects/{other.Id}/surfaces/{empty.Id}/identify-new-testament", request);
        Assert.Equal(HttpStatusCode.NotFound, wrongProject.StatusCode);
        using var deniedWrite = await reader.PostAsJsonAsync("/api/v1/projects", new { name = "blocked" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);
        store.RemoveProjectMember(project.Id, member.Id);
        using var revoked = await reader.PostAsJsonAsync(unscoped, request);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
    }

    private static TextRevision Revision(NativeLine line, string text, TextLayer layer, int seconds) => new()
    {
        Id = new(EntityKind.TranscriptionRevision, Guid.NewGuid().ToString("N")),
        ScopeId = line.Id,
        Text = text,
        Layer = layer,
        Author = layer == TextLayer.L0RawRecognition
            ? new AgentRef { Id = "model:local-fixture", IsModel = true, ModelIdentity = "local-fixture" }
            : new AgentRef { Id = "reviewed-fixture", IsModel = false },
        CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(seconds),
    };

    private sealed class ReadOnlyFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(Path.GetTempPath(), $"lt-testament-{Guid.NewGuid():N}.db"));
            builder.UseSetting("LeviathanText:Auth:ApiKey", "new-testament-test-bootstrap-key");
            builder.UseSetting("LeviathanText:Auth:ProjectMembership", "true");
            builder.UseSetting("LeviathanText:Auth:ReadOnly", "true");
        }
    }
}
