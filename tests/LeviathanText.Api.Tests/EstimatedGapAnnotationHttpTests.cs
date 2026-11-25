using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class EstimatedGapAnnotationHttpTests
{
    private const string SourceText = "α\u0313β";
    private sealed class Factory(string file, string models) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", file);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LeviathanText:Auth:ApiKey"] = "", ["LeviathanText:Auth:ProjectMembership"] = "false",
                ["LeviathanText:Models:Directory"] = models,
                ["LeviathanText:AiProviders:0:Endpoint"] = "http://127.0.0.1:1/v1",
                ["LeviathanText:AiProviders:0:MaxRequests"] = "0",
            }));
        }
    }

    private static NativeProject Seed()
    {
        var lineId = new EntityId(EntityKind.Line, "estimated-gap");
        var l1Id = new EntityId(EntityKind.TranscriptionRevision, "estimated-l1");
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "estimated-gap"), Name = "Generated estimated gap",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "estimated-gap"), Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "estimated-gap"), Kind = "generated", Captures = [], Regions = [],
                    Lines = [new NativeLine { Id = lineId, RegionId = default, FrameRef = default, DiplomaticRevisionId = l1Id }],
                    Revisions = [
                        new TextRevision { Id = l1Id, ScopeId = lineId, Layer = TextLayer.L1Diplomatic, Text = SourceText,
                            Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch },
                        new TextRevision { Id = new(EntityKind.TranscriptionRevision, "estimated-l2"), ScopeId = lineId,
                            Layer = TextLayer.L2Editorial, Text = SourceText + " editorial", ParentRevisionId = null,
                            Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(1) },
                    ],
                }],
            }],
        };
    }

    [Theory]
    [InlineData("estimated-count-two")]
    [InlineData("estimated-missing")]
    [InlineData("estimated-null")]
    [InlineData("unknown-without-count")]
    public async Task Annotation_route_preserves_estimated_count_and_existing_null_policy(string mode)
    {
        var root = Directory.CreateTempSubdirectory("lt-estimated-gap-http-").FullName;
        var file = Path.Combine(root, "store.db");
        try
        {
            using var factory = new Factory(file, Directory.CreateDirectory(Path.Combine(root, "models")).FullName);
            using var client = factory.CreateClient(); var project = Seed();
            using (var scope = factory.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<IProjectStore>().SaveProject(project);
            NativeProject Load()
            {
                using var scope = factory.Services.CreateScope();
                return scope.ServiceProvider.GetRequiredService<IProjectStore>().LoadProject(project.Id)!;
            }
            var before = Load(); var surface = before.Objects[0].Surfaces[0]; var line = surface.Lines[0];
            var payload = new JsonObject
            {
                ["id"] = "ann-estimated-gap", ["kind"] = "lost", ["gapExtent"] = mode == "unknown-without-count" ? "unknown" : "estimated",
                ["anchoredRevisionId"] = line.DiplomaticRevisionId!.Value.ToString(),
                ["range"] = new JsonObject { ["start"] = 2, ["end"] = 2 },
            };
            if (mode == "estimated-count-two") payload["estimatedScalarCount"] = 2;
            if (mode == "estimated-null") payload["estimatedScalarCount"] = null;
            using var response = await client.PostAsJsonAsync($"/api/v1/lines/{line.Id}/annotations", payload);
            var body = await response.Content.ReadAsStringAsync(); var after = Load();
            var proof = Environment.GetEnvironmentVariable("ESTIMATED_GAP_HTTP_PROOF_OUT");
            if (!string.IsNullOrEmpty(proof))
            {
                var directory = Directory.CreateDirectory(Path.Combine(proof, mode)).FullName;
                void Write(string name, string text) { using var stream = new StreamWriter(new FileStream(Path.Combine(directory, name), FileMode.CreateNew)); stream.Write(text); }
                Write("before.native.json", NativeJson.Save(before)); Write("after.native.json", NativeJson.Save(after));
                Write("request.json", payload.ToJsonString()); Write("response.json", body);
                Write("receipt.json", JsonSerializer.Serialize(new { status = (int)response.StatusCode, versionBefore = before.Version, versionAfter = after.Version,
                    originalRevisionsPreserved = after.Objects[0].Surfaces[0].Revisions.Select(r => (r.Id, r.Text, r.Layer)).SequenceEqual(surface.Revisions.Select(r => (r.Id, r.Text, r.Layer))) }));
            }
            if (mode is "estimated-missing" or "estimated-null")
            {
                Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
                Assert.Contains("stageContractViolation", body); Assert.Equal(NativeJson.Save(before), NativeJson.Save(after));
                return;
            }
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var savedSurface = after.Objects[0].Surfaces[0]; var annotation = Assert.Single(savedSurface.Annotations);
            Assert.Equal(AnnotationKind.Lost, annotation.Kind); Assert.Equal(new ScalarRange(2, 2), annotation.Range);
            Assert.Equal(line.DiplomaticRevisionId, annotation.AnchoredRevisionId);
            Assert.Equal(mode == "estimated-count-two" ? GapExtent.Estimated : GapExtent.Unknown, annotation.GapExtent);
            Assert.Equal(mode == "estimated-count-two" ? 2 : (int?)null, annotation.EstimatedScalarCount);
            Assert.Equal(before.Version + 1, after.Version);
            Assert.Equal(SourceText, savedSurface.Revisions.Single(r => r.Layer == TextLayer.L1Diplomatic).Text);
            var withoutAddition = after with { Version = before.Version, Objects = [after.Objects[0] with
            { Surfaces = [savedSurface with { Annotations = surface.Annotations }] }] };
            Assert.Equal(NativeJson.Save(before), NativeJson.Save(withoutAddition));
            using var annotations = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/lines/{line.Id}/annotations");
            var wire = Assert.Single(annotations!.RootElement.EnumerateArray());
            if (mode == "estimated-count-two") Assert.Equal(2, wire.GetProperty("estimatedScalarCount").GetInt32());
        }
        finally
        {
            using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(file), Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
            SqliteConnection.ClearPool(pool); Directory.Delete(root, recursive: true);
        }
    }
}
