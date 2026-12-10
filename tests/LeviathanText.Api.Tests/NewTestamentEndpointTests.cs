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
        var request = new { reading = "diplomatic", reference = new { name = "Reader-supplied edition", tsv = "John\t1\t1\tἘν ἀρχῇ ἦν ὁ λόγος\n" } };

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
            Assert.Equal("Reader-supplied edition", json.RootElement.GetProperty("reference").GetString());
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
        using var deniedReferenceSave = await reader.PutAsJsonAsync($"/api/v1/projects/{project.Id}/gnt-reference",
            new { reference = request.reference, expected = (object?)null });
        Assert.Equal(HttpStatusCode.Forbidden, deniedReferenceSave.StatusCode);
        using var deniedWrite = await reader.PostAsJsonAsync("/api/v1/projects", new { name = "blocked" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);
        store.RemoveProjectMember(project.Id, member.Id);
        using var revoked = await reader.PostAsJsonAsync(unscoped, request);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
    }

    [Fact]
    public async Task Custom_reference_changes_flags_and_returns_provenance_without_changing_project()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var project = ApiOrderSnapshotTests.Seed(factory);
        var obj = project.Objects[0];
        var surface = obj.Surfaces[0];
        var line = surface.Lines[0];
        const string reading = "Θεὸν οὐδεὶς ἑώρακε πώποτε· ὁ μονογενὴς θεὸς ὁ ὢν εἰς τὸν κόλπον τοῦ πατρός, ἐκεῖνος ἐξηγήσατο.";
        var revision = Revision(line, reading, TextLayer.L0RawRecognition, 0);
        surface = surface with { Lines = [line], Revisions = [revision] };
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        store.SaveProject(project with { Objects = [obj with { Surfaces = [surface] }] });
        string before = NativeJson.Save(store.LoadProject(project.Id)!);
        string path = $"/api/v1/projects/{project.Id}/surfaces/{surface.Id}/identify-new-testament";
        using var bundled = await client.PostAsJsonAsync(path, new { reading = "raw" });
        using var defaultJson = JsonDocument.Parse(await bundled.Content.ReadAsStringAsync());
        Assert.Single(defaultJson.RootElement.GetProperty("match").GetProperty("variants").EnumerateArray());
        var reference = new { name = "Controlled alternate edition", tsv = "John\t1\t18\t" + reading + "\n" };
        using var custom = await client.PostAsJsonAsync(path, new { reading = "raw", reference });
        Assert.Equal(HttpStatusCode.OK, custom.StatusCode);
        using var result = JsonDocument.Parse(await custom.Content.ReadAsStringAsync());
        Assert.Equal(reference.name, result.RootElement.GetProperty("reference").GetString());
        Assert.Equal(1, result.RootElement.GetProperty("referenceVerses").GetInt32());
        Assert.Equal(LeviathanText.Application.NewTestamentReference.FromTsv(reference.name, reference.tsv).Sha256,
            result.RootElement.GetProperty("referenceSha256").GetString());
        Assert.Empty(result.RootElement.GetProperty("match").GetProperty("variants").EnumerateArray());
        using var malformed = await client.PostAsJsonAsync(path, new { reading = "raw", reference = new { name = "bad", tsv = reference.tsv + reference.tsv } });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!));
    }

    [Fact]
    public async Task Project_reference_survives_reopen_applies_to_every_page_and_can_be_reset()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var project = ApiOrderSnapshotTests.Seed(factory);
        var other = ApiOrderSnapshotTests.Seed(factory);
        var owner = project.Objects[0];
        var first = owner.Surfaces[0];
        var second = first with
        {
            Id = new(EntityKind.Surface, Guid.NewGuid().ToString("N")), Lines = [], Regions = [], Captures = [],
        };
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        store.SaveProject(project with { Objects = [owner with { Surfaces = [first, second] }] });
        var route = $"/api/v1/projects/{project.Id}";
        var reference = new { name = "Project edition", tsv = "John\t1\t1\tἘν ἀρχῇ ἦν ὁ λόγος\n" };

        using var save = await client.PutAsJsonAsync(route + "/gnt-reference", new { reference, expected = (object?)null });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = (await save.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gntReference");
        Assert.Equal(reference.name, saved.GetProperty("name").GetString());
        Assert.False(saved.TryGetProperty("tsv", out _));

        string path = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["LeviathanText:StorePath"]!;
        using (var reopened = new LocalStore(path))
        {
            var persisted = reopened.LoadProject(project.Id)!;
            Assert.Equal(reference.tsv, persisted.GntReference!.Tsv);
            Assert.Equal(saved.GetProperty("sha256").GetString(), persisted.GntReference.Sha256);
            Assert.Equal(first.Id, persisted.Objects[0].Surfaces[0].Id);
            Assert.Equal(first.Lines.Select(line => line.Id), persisted.Objects[0].Surfaces[0].Lines.Select(line => line.Id));
            Assert.Null(reopened.LoadProject(other.Id)!.GntReference);
        }

        using var nextSession = factory.CreateClient();
        foreach (var page in new[] { first, second })
        {
            using var view = new HttpRequestMessage(HttpMethod.Get, route);
            view.Headers.Add("X-Leviathan-Project-View", $"surface={page.Id}");
            using var pageResponse = await nextSession.SendAsync(view);
            var pageSetting = (await pageResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gntReference");
            Assert.Equal(reference.name, pageSetting.GetProperty("name").GetString());
            Assert.False(pageSetting.TryGetProperty("tsv", out _));

            using var lookup = await nextSession.PostAsJsonAsync($"/api/v1/surfaces/{page.Id}/identify-new-testament",
                new { reading = "raw" });
            Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
            var result = await lookup.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(reference.name, result.GetProperty("reference").GetString());
            Assert.Equal(saved.GetProperty("sha256").GetString(), result.GetProperty("referenceSha256").GetString());
        }

        using var stale = await nextSession.PutAsJsonAsync(route + "/gnt-reference", new { reference = (object?)null, expected = (object?)null });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var reset = await nextSession.PutAsJsonAsync(route + "/gnt-reference", new { reference = (object?)null, expected = saved });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Null(store.LoadProject(project.Id)!.GntReference);
        using var defaultLookup = await nextSession.PostAsJsonAsync(route + $"/surfaces/{first.Id}/identify-new-testament",
            new { reading = "raw" });
        Assert.Equal(7958, (await defaultLookup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("referenceVerses").GetInt32());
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
