using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed partial class CaptureDisplayHttpTests
{
    private static PointD[] Rectangle(double left, double top, double right, double bottom) =>
        [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];

    private NativeProject SeedRegionOutline(Factory factory)
    {
        var project = Seed(factory);
        var surface = project.Objects[0].Surfaces[0];
        var frame = surface.Captures[0].Frame.ImageRef;
        var otherFrame = new EntityId(EntityKind.Derivative, "outline-other");
        var first = new NativeRegion
        {
            Id = new(EntityKind.Region, "outline-first"), FrameRef = frame, Polygon = Rectangle(0, 0, 20, 20),
            ReadingOrderIndex = 1, Script = "Grek",
        };
        var second = first with { Id = new(EntityKind.Region, "outline-second"), Polygon = Rectangle(20, 0, 39, 20), ReadingOrderIndex = 2 };
        var hidden = first with { Id = new(EntityKind.Region, "outline-hidden"), FrameRef = otherFrame, ReadingOrderIndex = 3 };
        var line = new NativeLine
        {
            Id = new(EntityKind.Line, "outline-line"), RegionId = first.Id, FrameRef = frame,
            Polygon = Rectangle(4, 7, 14, 12), Baseline = [new(4, 11), new(14, 11)],
        };
        var otherLine = line with { Id = new(EntityKind.Line, "outline-other-line"), FrameRef = otherFrame };
        var secondCapture = surface.Captures[0] with
        {
            Id = new(EntityKind.Capture, "outline-secondary"), Frame = surface.Captures[0].Frame with { ImageRef = otherFrame },
        };
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        store.SaveProject(project with { Objects = [project.Objects[0] with { Surfaces = [surface with
        {
            Captures = [surface.Captures[0], secondCapture], Regions = [first, second, hidden], Lines = [line, otherLine],
        }] }] });
        return store.LoadProject(project.Id)!;
    }

    private static HttpRequestMessage ChangeOutline(NativeProject project, string derivative, PointD[] proposed,
        IReadOnlyList<PointD>? expected = null, long? version = null, int regionIndex = 0)
    {
        var surface = project.Objects[0].Surfaces[0];
        var region = surface.Regions[regionIndex];
        var path = Route(project.Id.ToString(), surface.Id.ToString(), surface.Captures[0].Id.ToString());
        var request = new HttpRequestMessage(HttpMethod.Put, path.Replace("/display", $"/regions/{region.Id}/outline"))
        {
            Content = JsonContent.Create(new CaptureGeometryController.RegionOutlineRequest(proposed,
                expected ?? region.Polygon, version ?? project.Version), options: ContractJson.Options),
        };
        request.Headers.TryAddWithoutValidation("If-Match", '"' + derivative + '"');
        return request;
    }

    [Fact]
    public async Task Capture_region_outline_saves_only_that_polygon_and_one_bound_audit_edit()
    {
        using var factory = NewFactory(); using var client = factory.CreateClient(); var project = SeedRegionOutline(factory);
        var display = await DirectDisplay(project);
        var surface = project.Objects[0].Surfaces[0];
        PointD[] proposed = [new(1, 0), new(20, 0), new(20, 20), new(0, 20), new(1, 0)];
        using var request = ChangeOutline(project, display.DerivativeId, proposed);
        using var reply = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.True(reply.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await reply.Content.ReadAsByteArrayAsync());
        Assert.Equal(project.Version + 1, json.RootElement.GetProperty("version").GetInt64());

        using var scope = factory.Services.CreateScope(); var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var current = store.LoadProject(project.Id)!;
        var edited = current.Objects[0].Surfaces[0];
        var audit = Assert.Single(edited.GeometryEdits);
        Assert.Equal(GeometryEditKind.RegionOutline, audit.Kind);
        Assert.Equal(surface.Regions[0].Id, audit.RegionId);
        Assert.Contains(display.DerivativeId, audit.Note);
        Assert.Contains(display.ObservedSourceChecksum.Digest, audit.Note);
        var expectedSurface = surface with { Regions = [surface.Regions[0] with { Polygon = proposed }, .. surface.Regions.Skip(1)], GeometryEdits = [audit] };
        var expected = project with { Version = project.Version + 1, Objects = [project.Objects[0] with { Surfaces = [expectedSurface] }] };
        Assert.Equal(NativeJson.Save(expected), NativeJson.Save(current));

        using var staleRetry = ChangeOutline(project, display.DerivativeId, proposed);
        using var staleReply = await client.SendAsync(staleRetry);
        Assert.Equal(HttpStatusCode.Conflict, staleReply.StatusCode);
        using var noChange = ChangeOutline(current, display.DerivativeId, proposed);
        using var noChangeReply = await client.SendAsync(noChange);
        Assert.Equal(HttpStatusCode.OK, noChangeReply.StatusCode);
        Assert.Equal(NativeJson.Save(current), Snapshot(factory, project.Id.ToString()));
        Assert.Equal(current.Version, store.LoadProject(project.Id)!.Version);
    }

    [Theory]
    [InlineData("self-crossing", 422)] [InlineData("rounded-collapse", 422)] [InlineData("bounds", 422)]
    [InlineData("sibling", 422)] [InlineData("owned-line", 422)] [InlineData("middle-of-mask-edge", 422)]
    [InlineData("stale-version", 409)] [InlineData("stale-polygon", 409)]
    [InlineData("wrong-frame", 422)] [InlineData("stale-display", 412)]
    public async Task Capture_region_outline_rejects_invalid_edits_without_any_native_change(string mode, int status)
    {
        using var factory = NewFactory(); using var client = factory.CreateClient(); var project = SeedRegionOutline(factory);
        var display = await DirectDisplay(project);
        PointD[] proposed = mode switch
        {
            "self-crossing" => [new(0, 0), new(20, 20), new(0, 20), new(20, 1)],
            "rounded-collapse" => [new(0, 0), new(0.4, 0), new(20, 0), new(20, 20), new(0, 20)],
            "bounds" => Rectangle(-1, 0, 20, 20),
            "sibling" => Rectangle(0, 0, 21, 20),
            "owned-line" => Rectangle(0, 0, 6, 20),
            "middle-of-mask-edge" => [new(0, 0), new(6, 0), new(6, 9), new(7, 9), new(7, 0), new(20, 0), new(20, 20), new(0, 20)],
            _ => Rectangle(1, 0, 20, 20),
        };
        var before = Snapshot(factory, project.Id.ToString());
        using var request = ChangeOutline(project, mode == "stale-display" ? new string('0', 64) : display.DerivativeId,
            proposed, expected: mode == "stale-polygon" ? Rectangle(1, 0, 20, 20) : null,
            version: mode == "stale-version" ? project.Version - 1 : null, regionIndex: mode == "wrong-frame" ? 2 : 0);
        using var response = await client.SendAsync(request);
        Assert.True((int)response.StatusCode == status, $"Expected {status}, received {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(before, Snapshot(factory, project.Id.ToString()));
    }

    [Theory]
    [InlineData("reader", 403)] [InlineData("revoked", 403)] [InlineData("competing-save", 409)]
    public async Task Capture_region_outline_rechecks_role_membership_and_version_after_render(string mode, int status)
    {
        var gate = new Gate();
        using var factory = NewFactory(true, true, gate); using var client = factory.CreateClient(); var project = SeedRegionOutline(factory);
        using var scope = factory.Services.CreateScope(); var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var account = store.CreateUser("generated outline editor", mode == "reader" ? UserRole.Reader : UserRole.Annotator, UserKeys.Hash(MemberKey));
        store.AddProjectMember(project.Id, account.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", MemberKey);
        var display = await DirectDisplay(project);
        using var request = ChangeOutline(project, display.DerivativeId, Rectangle(1, 0, 20, 20));
        var pending = client.SendAsync(request);
        try
        {
            if (mode != "reader") await gate.Rendered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            if (mode == "revoked") store.RemoveProjectMember(project.Id, account.Id);
            if (mode == "competing-save") store.SaveProject(project with { Name = "Other authorized save" });
            var before = Snapshot(factory, project.Id.ToString());
            if (mode == "reader") Assert.False(gate.Rendered.Task.IsCompleted);
            else gate.Resume.TrySetResult();
            using var result = await pending.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(status, (int)result.StatusCode);
            Assert.Equal(before, Snapshot(factory, project.Id.ToString()));
        }
        finally { gate.Resume.TrySetResult(); }
    }
}
