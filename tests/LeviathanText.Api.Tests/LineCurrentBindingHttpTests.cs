using System.Net;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class LineCurrentBindingHttpTests
{
    private sealed class Factory(string file, string models) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", file);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["LeviathanText:Auth:ApiKey"] = "",
                    ["LeviathanText:Auth:ProjectMembership"] = "false",
                    ["LeviathanText:Models:Directory"] = models,
                    ["LeviathanText:AiProviders:0:Endpoint"] = "http://127.0.0.1:1/v1",
                    ["LeviathanText:AiProviders:0:MaxRequests"] = "0",
                }));
        }
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("none")]
    [InlineData("missing")]
    [InlineData("wrong-line")]
    [InlineData("wrong-layer")]
    [InlineData("duplicate-local")]
    [InlineData("duplicate-other-surface")]
    public async Task Line_get_uses_explicit_current_binding_and_retains_chronological_history(string scenario)
    {
        var root = Directory.CreateTempSubdirectory("lt-line-current-http-");
        var database = Path.Combine(root.FullName, "store.db");
        try
        {
            using var factory = new Factory(database, root.CreateSubdirectory("models").FullName);
            using var client = factory.CreateClient();
            var generated = Project(scenario);
            var surface = generated.Objects[0].Surfaces[0];
            var line = surface.Lines[0];
            var native = NativeJson.Save(generated);
            using (var scope = factory.Services.CreateScope())
                Assert.Equal(1L, scope.ServiceProvider.GetRequiredService<IProjectStore>().SaveProject(generated));
            var bytes = File.ReadAllBytes(database);

            using var response = await client.GetAsync($"/api/v1/lines/{line.Id}");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(bytes, File.ReadAllBytes(database));
            using (var scope = factory.Services.CreateScope())
            {
                var persisted = scope.ServiceProvider.GetRequiredService<IProjectStore>().LoadProject(generated.Id)!;
                Assert.Equal(1L, persisted.Version);
                Assert.Equal(native, NativeJson.Save(persisted with { Version = 0 }));
            }
            if (scenario is not ("valid" or "none"))
            {
                Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity,
                    $"Unexpected HTTP {(int)response.StatusCode}: {body}");
                using var error = JsonDocument.Parse(body);
                Assert.Equal("stageContractViolation", error.RootElement.GetProperty("code").GetString());
                Assert.Equal("ambiguous-transcription-target",
                    error.RootElement.GetProperty("details").GetProperty("reason").GetString());
                foreach (var marker in new[] { "CURRENT", "HISTORICAL", "EDITORIAL", "DECOY" })
                    Assert.DoesNotContain(marker, body, StringComparison.Ordinal);
                return;
            }

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(body);
            var value = document.RootElement;
            Assert.Equal(line.Id.ToString(), value.GetProperty("line").GetString());
            Assert.Equal(scenario == "valid" ? "CURRENT" : null, value.GetProperty("diplomatic").GetString());
            Assert.Equal(scenario == "valid" ? line.DiplomaticRevisionId!.Value.ToString() : null,
                value.GetProperty("currentDiplomaticRevisionId").GetString());
            Assert.Equal(new[] { "CURRENT", "HISTORICAL" },
                value.GetProperty("history").EnumerateArray().Select(row => row.GetProperty("text").GetString()));
            Assert.Equal(new[] { "CURRENT", "EDITORIAL", "HISTORICAL" },
                value.GetProperty("revisions").EnumerateArray().Select(row => row.GetProperty("text").GetString()));
            Assert.Equal("rtl", value.GetProperty("direction").GetString());
            Assert.Equal("Grek", value.GetProperty("script").GetString());
        }
        finally
        {
            using var pool = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = database, Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
            SqliteConnection.ClearPool(pool);
            root.Delete(recursive: true);
        }
    }

    private static NativeProject Project(string scenario)
    {
        var line = new EntityId(EntityKind.Line, "generated");
        var sibling = new EntityId(EntityKind.Line, "other");
        var currentId = new EntityId(EntityKind.TranscriptionRevision, "current");
        TextRevision Revision(string id, EntityId scope, TextLayer layer, string text, int timestamp) => new()
        {
            Id = new EntityId(EntityKind.TranscriptionRevision, id), ScopeId = scope, Layer = layer, Text = text,
            CreatedAt = DateTimeOffset.UnixEpoch.AddSeconds(timestamp),
            Author = new AgentRef { Id = "generated", IsModel = false },
        };
        var current = Revision("current", scenario == "wrong-line" ? sibling : line,
            scenario == "wrong-layer" ? TextLayer.L2Editorial : TextLayer.L1Diplomatic, "CURRENT", 1);
        var historical = Revision("historical", line, TextLayer.L1Diplomatic, "HISTORICAL", 3);
        var editorial = Revision("editorial", line, TextLayer.L2Editorial, "EDITORIAL", 2);
        TextRevision[] revisions = scenario switch
        {
            "missing" => [historical, editorial],
            "duplicate-local" => [historical, editorial, current, current with { Text = "DECOY" }],
            _ => [historical, current, editorial],
        };
        var primary = new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [], Regions = [],
            Lines =
            [
                new NativeLine
                {
                    Id = line, FrameRef = default, RegionId = default,
                    DiplomaticRevisionId = scenario == "none" ? null : currentId,
                    Direction = TextDirection.Rtl, Script = "Grek",
                },
                new NativeLine { Id = sibling, FrameRef = default, RegionId = default },
            ],
            Revisions = revisions,
        };
        var other = primary with
        {
            Id = new(EntityKind.Surface, "other"), Lines = [],
            Revisions = [current with { ScopeId = new(EntityKind.Surface, "other"), Text = "DECOY" }],
        };
        return new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"), Name = "Generated line current binding",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = scenario == "duplicate-other-surface" ? [primary, other] : [primary],
            }],
        };
    }
}
