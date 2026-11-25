using System.Net;
using System.Net.Http.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class TranscriptionIdentityHttpTests
{
    sealed class Factory(string file, string models) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", file);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                ["LeviathanText:Auth:ApiKey"] = "", ["LeviathanText:Auth:ProjectMembership"] = "false",
                ["LeviathanText:Models:Directory"] = models,
                ["LeviathanText:AiProviders:0:Endpoint"] = "http://127.0.0.1:1/v1",
                ["LeviathanText:AiProviders:0:MaxRequests"] = "0",
            }));
        }
    }
    static NativeSurface Surface(string suffix)
    {
        var lineId = new EntityId(EntityKind.Line, suffix); var revisionId = new EntityId(EntityKind.TranscriptionRevision, suffix);
        return new NativeSurface { Id = new(EntityKind.Surface, suffix), Kind = "generated", Captures = [], Regions = [],
            Lines = [new NativeLine { Id = lineId, RegionId = default, FrameRef = default, DiplomaticRevisionId = revisionId }],
            Revisions = [new TextRevision { Id = revisionId, ScopeId = lineId, Layer = TextLayer.L1Diplomatic, Text = "αβ",
                Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch }],
            Annotations = [new Annotation { Id = new(EntityKind.Annotation, suffix), Kind = AnnotationKind.Unclear,
                AnchoredRevisionId = revisionId, Range = new(0, 1) }] };
    }
    [Theory]
    [InlineData("duplicate-surface", "append")]
    [InlineData("duplicate-surface", "merge")]
    [InlineData("duplicate-surface", "annotation")]
    [InlineData("duplicate-surface", "retract")]
    [InlineData("duplicate-line", "append")]
    [InlineData("duplicate-revision", "append")]
    [InlineData("duplicate-annotation", "retract")]
    [InlineData("duplicate-new", "annotation")]
    [InlineData("duplicate-surface", "history")]
    [InlineData("duplicate-line", "history")]
    [InlineData("healthy", "history")]
    [InlineData("healthy", "append")]
    public async Task Actual_routes_refuse_ambiguous_targets_without_replacing_native_evidence(string mode, string action)
    {
        var root = Directory.CreateTempSubdirectory("lt-transcription-http-").FullName; var file = Path.Combine(root, "store.db");
        try
        {
            using var factory = new Factory(file, Directory.CreateDirectory(Path.Combine(root, "models")).FullName);
            using var client = factory.CreateClient(); var selected = Surface("selected"); var other = Surface("other");
            if (mode == "duplicate-surface") other = other with { Id = selected.Id };
            if (mode == "duplicate-line") other = other with { Lines = [other.Lines[0] with { Id = selected.Lines[0].Id }] };
            if (mode == "duplicate-revision") selected = selected with { Revisions = [selected.Revisions[0], selected.Revisions[0] with { Text = "OTHER-EVIDENCE" }] };
            if (mode == "duplicate-annotation") other = other with { Annotations = [other.Annotations[0] with { Id = selected.Annotations[0].Id }] };
            var project = new NativeProject { Id = new(EntityKind.Collection, "generated"), Name = "Generated HTTP isolation", Objects = [new NativeObject {
                Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [selected, other] }] };
            using (var scope = factory.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<IProjectStore>().SaveProject(project);
            var before = await client.GetStringAsync($"/api/v1/projects/{project.Id}");
            using var response = action == "history" ? await client.GetAsync($"/api/v1/lines/{selected.Lines[0].Id}/revisions?layer=L1Diplomatic")
                : action == "retract" ? await client.PostAsJsonAsync($"/api/v1/annotations/{selected.Annotations[0].Id}/retract", new { reviewer = "generated" })
                : action == "annotation"
                    ? await client.PostAsJsonAsync($"/api/v1/lines/{selected.Lines[0].Id}/annotations", new { id = mode == "duplicate-new" ? other.Annotations[0].Id.ToString() : "ann-new",
                        kind = "unclear", anchoredRevisionId = selected.Lines[0].DiplomaticRevisionId!.Value.ToString(), range = new { start = 0, end = 1 } })
                    : await client.PostAsJsonAsync($"/api/v1/lines/{selected.Lines[0].Id}/revisions", new { layer = "l1Diplomatic", text = "GENERATED",
                        authorId = "generated", parentRevisionId = action == "merge" ? selected.Lines[0].DiplomaticRevisionId!.Value.ToString() : null, merge = action == "merge" });
            if (mode == "healthy")
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                if (action == "history")
                {
                    Assert.Equal(before, await client.GetStringAsync($"/api/v1/projects/{project.Id}"));
                    return;
                }
                using var scope = factory.Services.CreateScope(); var saved = scope.ServiceProvider.GetRequiredService<IProjectStore>().LoadProject(project.Id)!;
                Assert.Equal(2, saved.Version); Assert.Equal(2, saved.Objects[0].Surfaces[0].Revisions.Count);
                Assert.Equal("αβ", saved.Objects[0].Surfaces[1].Revisions[0].Text);
            }
            else
            {
                Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
                Assert.Contains("stageContractViolation", await response.Content.ReadAsStringAsync());
                Assert.Equal(before, await client.GetStringAsync($"/api/v1/projects/{project.Id}"));
            }
        }
        finally
        {
            using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(file), Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
            SqliteConnection.ClearPool(pool); Directory.Delete(root, recursive: true);
        }
    }
}
