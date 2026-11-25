using System.Net;
using System.Net.Http.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class IndirectProjectIdentityTests
{
    private static EntityId Id(EntityKind kind, string suffix) => new(kind, suffix);

    private static NativeProject Seed(string project, string collisionKind, bool useShared)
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
                    Revisions = [new TextRevision { Id = revision, ScopeId = line, Layer = TextLayer.L1Diplomatic, Text = "α",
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
