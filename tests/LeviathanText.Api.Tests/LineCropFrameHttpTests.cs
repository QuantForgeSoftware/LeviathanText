using System.Net;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkiaSharp;
using Xunit;

namespace LeviathanText.Api.Tests;

public sealed partial class CaptureDisplayHttpTests
{
    private sealed class CropNoRemote : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            throw new InvalidOperationException("Generated line crop must not request remote pixels.");
        }
    }

    [Theory]
    [InlineData("primary", true)]
    [InlineData("duplicate-line-local", false)]
    [InlineData("duplicate-line-across-surfaces", false)]
    [InlineData("duplicate-surface", false)]
    [InlineData("secondary-capture", true)]
    [InlineData("secondary-derivative", true)]
    [InlineData("unplaced", false)]
    [InlineData("unregistered-derivative", false)]
    [InlineData("foreign-frame", false)]
    [InlineData("ambiguous-frame", false)]
    [InlineData("remote-secondary", false)]
    [InlineData("secondary-dimensions", false)]
    [InlineData("secondary-checksum", false)]
    public async Task Line_crop_uses_only_the_exact_registered_pixel_frame(string scenario, bool succeeds)
    {
        using var factory = NewFactory();
        var project = Seed(factory);
        var original = project.Objects[0].Surfaces[0];
        var primary = original.Captures[0];
        var secondaryId = new EntityId(EntityKind.Capture, "generated-crop-secondary");
        var derivative = new EntityId(EntityKind.Derivative, "generated-crop-derivative");
        var secondaryFrame = scenario == "secondary-derivative" ? derivative : secondaryId;
        using var green = new SKBitmap(40, 24);
        using (var canvas = new SKCanvas(green)) canvas.Clear(SKColors.Lime);
        using var data = green.Encode(SKEncodedImageFormat.Png, 100);
        var secondaryBytes = data.ToArray();
        var secondaryPath = Path.Combine(_root, "generated-crop-secondary.png");
        File.WriteAllBytes(secondaryPath, secondaryBytes);
        var secondary = new NativeCapture
        {
            Id = secondaryId,
            Frame = new CoordinateFrame
            {
                ImageRef = secondaryFrame,
                ImageChecksum = new Checksum
                {
                    Algorithm = "sha256",
                    Digest = scenario == "secondary-checksum" ? new string('0', 64) : Hash(secondaryBytes),
                },
            },
            ImageLocation = scenario == "remote-secondary" ? "https://generated.invalid/crop.png" : secondaryPath,
            WidthPx = scenario == "secondary-dimensions" ? 41 : 40,
            HeightPx = 24,
        };
        var frame = scenario switch
        {
            "primary" => primary.Frame.ImageRef,
            "unplaced" => default,
            "unregistered-derivative" => derivative,
            _ => secondaryFrame,
        };
        var region = new NativeRegion { Id = new EntityId(EntityKind.Region, "generated-crop-region"), FrameRef = frame };
        var line = new NativeLine
        {
            Id = new EntityId(EntityKind.Line, "generated-crop-line"), RegionId = region.Id, FrameRef = frame,
            Polygon = [new(10, 5), new(30, 5), new(30, 16), new(10, 16)],
        };
        var surface = original with
        {
            Captures = scenario switch
            {
                "foreign-frame" => [primary],
                "ambiguous-frame" => [primary, secondary, secondary with { Id = new EntityId(EntityKind.Capture, "generated-crop-alias") }],
                _ => [primary, secondary],
            },
            Regions = [region], Lines = scenario == "duplicate-line-local" ? [line, line] : [line],
        };
        var foreign = original with
        {
            Id = scenario == "duplicate-surface" ? surface.Id : new EntityId(EntityKind.Surface, "generated-crop-foreign"),
            Captures = [secondary],
            Lines = scenario == "duplicate-line-across-surfaces" ? [line] : original.Lines,
        };
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            store.SaveProject(project with
            {
                Objects = [project.Objects[0] with
                {
                    Surfaces = scenario is "foreign-frame" or "duplicate-line-across-surfaces" or "duplicate-surface"
                        ? [surface, foreign] : [surface],
                }],
            });
        }

        var cache = Path.Combine(_root, "generated-crop-cache");
        using var handler = new CropNoRemote();
        using var remote = new HttpClient(handler, disposeHandler: false);
        using var checkedFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ImageResolver>();
            services.AddScoped(sp => new ImageResolver(sp.GetRequiredService<IProjectStore>(), cache, remote));
        }));
        using var client = checkedFactory.CreateClient();
        var before = Snapshot(factory, project.Id.ToString());
        var primaryBytes = File.ReadAllBytes(primary.ImageLocation);
        using var response = await client.GetAsync($"/api/v1/lines/{line.Id}/crop");
        var payload = await response.Content.ReadAsByteArrayAsync();
        using var scoped = await client.GetAsync($"/api/v1/projects/{project.Id}/lines/{line.Id}/crop");
        Assert.Equal(response.StatusCode, scoped.StatusCode);
        Assert.Equal(response.Content.Headers.ContentType?.ToString(), scoped.Content.Headers.ContentType?.ToString());
        Assert.Equal(response.Headers.CacheControl?.ToString(), scoped.Headers.CacheControl?.ToString());
        Assert.Equal(response.Headers.ETag?.ToString(), scoped.Headers.ETag?.ToString());
        Assert.Equal(payload, await scoped.Content.ReadAsByteArrayAsync());
        Assert.Equal(before, Snapshot(factory, project.Id.ToString()));
        Assert.Equal(primaryBytes, File.ReadAllBytes(primary.ImageLocation));
        Assert.Equal(secondaryBytes, File.ReadAllBytes(secondaryPath));
        Assert.Equal(0, handler.Requests);
        Assert.False(Directory.Exists(cache));
        if (!succeeds)
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            var code = scenario switch
            {
                "secondary-checksum" => ErrorCode.ChecksumMismatch,
                "duplicate-line-local" or "duplicate-line-across-surfaces" or "duplicate-surface"
                    => ErrorCode.StageContractViolation,
                _ => ErrorCode.FrameUnregistered,
            };
            Assert.Equal(code, ContractJson.FromJson<LeviathanError>(System.Text.Encoding.UTF8.GetString(payload)).Code);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        using var crop = SKBitmap.Decode(payload);
        Assert.NotNull(crop);
        Assert.Equal(scenario == "primary" ? SKColors.Red : SKColors.Lime, crop.GetPixel(crop.Width / 2, crop.Height / 2));
    }

    [Fact]
    public async Task Project_line_crop_rejects_unauthorized_or_foreign_lines()
    {
        using var factory = NewFactory(authenticated: true, membership: true);
        var own = Seed(factory);
        var other = Seed(factory);
        var target = other.Objects[0].Surfaces[0];
        var frame = target.Captures[0].Frame.ImageRef;
        var region = new NativeRegion { Id = new EntityId(EntityKind.Region, "project-crop-region"), FrameRef = frame };
        var line = new NativeLine
        {
            Id = new EntityId(EntityKind.Line, "project-crop-line"), RegionId = region.Id, FrameRef = frame,
            Polygon = [new(10, 5), new(30, 5), new(30, 16), new(10, 16)],
        };
        string viewerId;
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            store.SaveProject(other with { Objects = [other.Objects[0] with
                { Surfaces = [target with { Regions = [region], Lines = [line] }] }] });
            var viewer = store.CreateUser("generated crop member", UserRole.Reader, UserKeys.Hash(MemberKey));
            viewerId = viewer.Id;
            store.AddProjectMember(own.Id, viewerId);
        }
        string beforeOwn = Snapshot(factory, own.Id.ToString()), beforeOther = Snapshot(factory, other.Id.ToString());
        string privateRoute = $"/api/v1/projects/{other.Id}/lines/{line.Id}/crop";
        using var client = factory.CreateClient();
        using var anonymous = await client.GetAsync(privateRoute);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Add("X-Api-Key", MemberKey);
        using var forbidden = await client.GetAsync(privateRoute);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var foreign = await client.GetAsync($"/api/v1/projects/{own.Id}/lines/{line.Id}/crop");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using (var scope = factory.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<LocalStore>().AddProjectMember(other.Id, viewerId);
        using var allowed = await client.GetAsync(privateRoute);
        using var legacy = await client.GetAsync($"/api/v1/lines/{line.Id}/crop");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);
        Assert.Equal(await legacy.Content.ReadAsByteArrayAsync(), await allowed.Content.ReadAsByteArrayAsync());
        Assert.Equal(beforeOwn, Snapshot(factory, own.Id.ToString()));
        Assert.Equal(beforeOther, Snapshot(factory, other.Id.ToString()));
    }
}
