using System.Net;
using System.Net.Http.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class IndirectProjectIdentityTests
{
    private static EntityId Id(EntityKind kind, string suffix) => new(kind, suffix);

    private static NativeProject Seed(string project, string collisionKind, bool useShared, string text = "α")
    {
        EntityId Target(EntityKind kind, string label) => Id(kind, useShared && collisionKind == label ? "shared" : project);
        var surface = Target(EntityKind.Surface, "surface");
        var region = Target(EntityKind.Region, "region");
        var line = Target(EntityKind.Line, "line");
        var annotation = Target(EntityKind.Annotation, "annotation");
        var revision = Id(EntityKind.TranscriptionRevision, project);
        return new NativeProject
        {
            Id = Id(EntityKind.Collection, project), Name = "Generated " + project,
            Objects = [new NativeObject
            {
                Id = Id(EntityKind.PhysicalObject, project),
                Surfaces = [new NativeSurface
                {
                    Id = surface, Kind = "page", Captures = [],
                    Regions = [new NativeRegion { Id = region, FrameRef = default }],
                    Lines = [new NativeLine { Id = line, RegionId = region, FrameRef = default, DiplomaticRevisionId = revision }],
                    Revisions = [new TextRevision { Id = revision, ScopeId = line, Layer = TextLayer.L1Diplomatic, Text = text,
                        Author = new AgentRef { Id = "generated", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch }],
                    Annotations = [new Annotation { Id = annotation, AnchoredRevisionId = revision,
                        Range = new ScalarRange(0, 1), Kind = AnnotationKind.Unclear }],
                }],
            }],
        };
    }

    private static void Insert(WebApplicationFactory<Program> factory, params NativeProject[] projects)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IProjectStore>();
        foreach (var project in projects) Assert.Equal(1, store.SaveProject(project));
    }

    private static Task<HttpResponseMessage> Write(HttpClient client, string kind) => kind switch
    {
        "surface" => client.PostAsJsonAsync("/api/v1/surfaces/surf-shared/fragments", new { }),
        "region" => client.PutAsJsonAsync("/api/v1/regions/reg-shared/orientation", new { script = "Grek" }),
        "line" => client.PutAsJsonAsync("/api/v1/lines/ln-shared/orientation", new { script = "Grek" }),
        _ => client.PostAsJsonAsync("/api/v1/annotations/ann-shared/retract", new { reviewer = "generated" }),
    };

    private static async Task<string[]> ReadBoth(HttpClient client) =>
        [await client.GetStringAsync("/api/v1/projects/col-a"), await client.GetStringAsync("/api/v1/projects/col-b")];

    [Fact]
    public async Task Project_line_read_reuses_line_state_and_requires_the_requested_project()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        Insert(factory, Seed("a", "line", useShared: false), Seed("b", "line", useShared: false));
        var before = await ReadBoth(client);

        Assert.Equal(await client.GetStringAsync("/api/v1/lines/ln-a"),
            await client.GetStringAsync("/api/v1/projects/col-a/lines/ln-a"));
        using var foreignLine = await client.GetAsync("/api/v1/projects/col-b/lines/ln-a");
        Assert.Equal(HttpStatusCode.NotFound, foreignLine.StatusCode);
        Assert.Contains("inputMissing", await foreignLine.Content.ReadAsStringAsync());
        using var missingProject = await client.GetAsync("/api/v1/projects/col-missing/lines/ln-a");
        Assert.Equal(HttpStatusCode.NotFound, missingProject.StatusCode);
        using var malformedLine = await client.GetAsync("/api/v1/projects/col-a/lines/surf-a");
        Assert.Equal(HttpStatusCode.BadRequest, malformedLine.StatusCode);
        Assert.Equal(before, await ReadBoth(client));
    }

    [Fact]
    public async Task Only_explicit_project_reads_can_resolve_equal_line_ids_in_different_projects()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var duplicate = Seed("c", "line", useShared: true);
        var obj = duplicate.Objects[0];
        var surface = obj.Surfaces[0];
        duplicate = duplicate with { Objects = [obj with { Surfaces = [surface with { Lines = [surface.Lines[0], surface.Lines[0]] }] }] };
        Insert(factory, Seed("a", "line", useShared: true, text: "first reading"),
            Seed("b", "line", useShared: true, text: "second reading"), duplicate);

        Assert.Contains("\"diplomatic\":\"first reading\"", await client.GetStringAsync("/api/v1/projects/col-a/lines/ln-shared"));
        Assert.Contains("\"diplomatic\":\"second reading\"", await client.GetStringAsync("/api/v1/projects/col-b/lines/ln-shared"));
        using var unscoped = await client.GetAsync("/api/v1/lines/ln-shared");
        Assert.Equal(HttpStatusCode.Conflict, unscoped.StatusCode);
        Assert.Contains("revisionConflict", await unscoped.Content.ReadAsStringAsync());
        using var ambiguous = await client.GetAsync("/api/v1/projects/col-c/lines/ln-shared");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ambiguous.StatusCode);
        Assert.Contains("stageContractViolation", await ambiguous.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Project_line_read_enforces_membership_before_accessing_line_state()
    {
        const string readerKey = "generated-project-line-reader";
        using var rootFactory = new ApiFactory();
        using var factory = rootFactory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["LeviathanText:Auth:ProjectMembership"] = "true" })));
        using var client = factory.CreateClient();
        var memberProject = Seed("a", "line", useShared: true, text: "member reading");
        Insert(factory, memberProject, Seed("b", "line", useShared: true, text: "private reading"));
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var user = store.CreateUser("line reader", UserRole.Reader, UserKeys.Hash(readerKey));
            store.AddProjectMember(memberProject.Id, user.Id);
        }

        using var unauthorized = await client.GetAsync("/api/v1/projects/col-a/lines/ln-shared");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        client.DefaultRequestHeaders.Add("X-Api-Key", readerKey);
        Assert.Contains("\"diplomatic\":\"member reading\"", await client.GetStringAsync("/api/v1/projects/col-a/lines/ln-shared"));
        using var forbidden = await client.GetAsync("/api/v1/projects/col-b/lines/ln-shared");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.DoesNotContain("private reading", await forbidden.Content.ReadAsStringAsync());
        using var unscoped = await client.GetAsync("/api/v1/lines/ln-shared");
        Assert.Equal(HttpStatusCode.Forbidden, unscoped.StatusCode);
    }

    [Theory]
    [InlineData("surface")]
    [InlineData("region")]
    [InlineData("line")]
    [InlineData("annotation")]
    public async Task Entity_only_route_refuses_two_matching_projects_before_writing(string kind)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        Insert(factory, Seed("a", kind, useShared: true), Seed("b", kind, useShared: true));
        var before = await ReadBoth(client);

        using var response = await Write(client, kind);
        var after = await ReadBoth(client);

        Assert.True(before.SequenceEqual(after),
            $"Response {(int)response.StatusCode}; changed projects {Enumerable.Range(0, 2).Count(i => before[i] != after[i])}.");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadAsStringAsync();
        Assert.Contains("revisionConflict", error);
        Assert.DoesNotContain("col-a", error);
        Assert.DoesNotContain("col-b", error);
    }

    [Theory]
    [InlineData("surface")]
    [InlineData("region")]
    [InlineData("line")]
    [InlineData("annotation")]
    public async Task Unique_target_updates_only_its_matching_project(string kind)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        Insert(factory, Seed("a", kind, useShared: false), Seed("b", kind, useShared: true));
        var before = await ReadBoth(client);

        using var response = await Write(client, kind);
        var after = await ReadBoth(client);

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(before[0], after[0]);
        Assert.NotEqual(before[1], after[1]);
        Assert.Equal(2, ContractJson.FromJson<NativeProject>(after[1]).Version);
    }
}
