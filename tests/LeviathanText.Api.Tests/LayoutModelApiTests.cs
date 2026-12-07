using LeviathanText.TestSupport;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Layout;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using SkiaSharp;
using Xunit;

namespace LeviathanText.Api.Tests;

/// <summary>
/// Per-material layout model selection from configuration: a package registered for the
/// surface kind is used by the detect endpoint; unknown kinds fall back to projection.
/// </summary>
public sealed class LayoutModelApiTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"lt-layout-api-{Guid.NewGuid():N}");
    private readonly string _package;

    public LayoutModelApiTests()
    {
        Directory.CreateDirectory(_root);
        _package = Path.Combine(_root, "codex");
        var pages = new List<LayoutTrainingPage>();
        for (int variant = 0; variant < 3; variant++)
        {
            var bands = new (int, int)[] { (30 + variant, 60 + variant), (140, 175) };
            pages.Add(new LayoutTrainingPage($"p{variant}", WritePage($"p{variant}", bands), bands));
        }
        using var model = PatchLayoutModel.Train(pages, new PatchLayoutOptions
        {
            Epochs = 30, BatchSize = 2, InputHeight = 128, MaxInputWidth = 160, Seed = 9,
        });
        model.Save(_package);
    }

    private string WritePage(string name, params (int Top, int Bottom)[] bands)
    {
        var path = Path.Combine(_root, name + ".png");
        using var bitmap = new SKBitmap(240, 300);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black };
            foreach (var (top, bottom) in bands)
                canvas.DrawRect(new SKRect(20, top, 220, bottom), paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
        return path;
    }

    private sealed class LayoutFactory(string modelsRoot, string? recovery = null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath",
                Path.Combine(Path.GetTempPath(), $"leviathan-layout-{Guid.NewGuid():N}.db"));
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var settings = new Dictionary<string, string?>
                {
                    ["LeviathanText:Layout:Models:codex-page"] = recovery is null ? modelsRoot : null,
                };
                if (recovery is not null)
                {
                    settings["LeviathanText:Layout:Profiles:codex-page:sample:Directory"] = modelsRoot;
                    settings["LeviathanText:Layout:Profiles:codex-page:sample:Label"] = "Sample dense lines";
                    settings["LeviathanText:Layout:Profiles:codex-page:sample:Recovery"] = recovery;
                }
                config.AddInMemoryCollection(settings);
            });
        }
    }

    [FittingTheory]
    [InlineData("split-edges")]
    [InlineData("single-column-writing-area")]
    public async Task Named_layout_preview_uses_its_capture_and_version_without_saving(string recovery)
    {
        using var factory = new LayoutFactory(_package, recovery);
        using var client = factory.CreateClient();
        var project = await (await client.PostAsJsonAsync("/api/v1/projects", new { name = "Named layout control" }))
            .Content.ReadFromJsonAsync<Dictionary<string, string>>();
        string collection = $"/api/v1/projects/{project!["id"]}";
        var source = WritePage("named-layout", (50, 85), (180, 215));
        using var image = new ByteArrayContent(await File.ReadAllBytesAsync(source));
        image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        image.Headers.Add("X-Leviathan-Image-Name", "named-layout.png");
        using var upload = await client.PostAsync(collection + "/upload-image", image);
        upload.EnsureSuccessStatusCode();
        using var uploaded = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
        var surface = uploaded.RootElement.GetProperty("surfaceId").GetString();
        var frame = uploaded.RootElement.GetProperty("captureId").GetString();
        var route = $"{collection}/surfaces/{surface}";
        var profile = Assert.Single((await client.GetFromJsonAsync<LayoutModelRegistry.ProfileInfo[]>(route + "/layout-profiles"))!);
        Assert.Equal("sample", profile.Name);
        Assert.Equal("Sample dense lines", profile.Label);
        using var selectedRecipe = NamedLayoutProfile.Open(_package, recovery);
        using var unchangedRecipe = NamedLayoutProfile.Open(_package, "none");
        Assert.Equal(selectedRecipe.Version, profile.Version);
        Assert.NotEqual(unchangedRecipe.Version, profile.Version);
        string original = await client.GetStringAsync(collection);
        var sourceDigest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(source)));
        var request = $"{route}/detect-layout?frameRef={frame}&layoutProfile={profile.Name}&layoutSourceSha256={sourceDigest}";
        using var stale = await client.PostAsJsonAsync(request + $"&layoutProfileVersion={new string('0', 64)}&preview=true", new { });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var preview = await client.PostAsJsonAsync(request + $"&layoutProfileVersion={profile.Version}&preview=true", new { });
        preview.EnsureSuccessStatusCode();
        using var proposal = JsonDocument.Parse(await preview.Content.ReadAsStringAsync());
        Assert.Equal(profile.Version, proposal.RootElement.GetProperty("layoutProfile").GetProperty("version").GetString());
        Assert.NotEmpty(proposal.RootElement.GetProperty("previewPolygons").EnumerateArray());
        Assert.Equal(original, await client.GetStringAsync(collection));

        string apply = request + $"&layoutProfileVersion={profile.Version}";
        using var noPreview = await client.PostAsJsonAsync(apply, new { });
        Assert.Equal(HttpStatusCode.BadRequest, noPreview.StatusCode);
        using var wrongPreview = await client.PostAsJsonAsync(apply + $"&layoutPreviewSha256={new string('0', 64)}", new { });
        Assert.Equal(HttpStatusCode.Conflict, wrongPreview.StatusCode);
        Assert.Equal(original, await client.GetStringAsync(collection));
        string digest = proposal.RootElement.GetProperty("layoutPreviewSha256").GetString()!;
        using var applied = await client.PostAsJsonAsync(apply + $"&layoutPreviewSha256={digest}", new { });
        applied.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await applied.Content.ReadAsStringAsync());
        Assert.Equal(proposal.RootElement.GetProperty("lineCount").GetInt32(), result.RootElement.GetProperty("lineCount").GetInt32());
        Assert.NotEqual(original, await client.GetStringAsync(collection));
    }

    [FittingFact]
    public async Task Configured_model_runs_for_its_surface_kind()
    {
        using var factory = new LayoutFactory(_package);
        var client = factory.CreateClient();

        var project = await (await client.PostAsJsonAsync("/api/v1/projects", new { name = "learned-layout-api" }))
            .Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var image = WritePage("target", (50, 85), (180, 215));
        var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-image",
            new { imagePath = image, kind = "codex-page" });
        using var importedJson = System.Text.Json.JsonDocument.Parse(await imported.Content.ReadAsStringAsync());
        var surfaceId = importedJson.RootElement.GetProperty("surfaceId").GetString()!;

        var detected = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/detect-layout", new { });
        Assert.Equal(HttpStatusCode.OK, detected.StatusCode);
        var body = await detected.Content.ReadAsStringAsync();
        Assert.Contains("patch:", body);

        // A kind without a configured model keeps the projection detector.
        var other = WritePage("other", (50, 85));
        var otherImport = await client.PostAsJsonAsync($"/api/v1/projects/{project["id"]}/import-image",
            new { imagePath = other, kind = "papyrus-side" });
        using var otherJson = System.Text.Json.JsonDocument.Parse(await otherImport.Content.ReadAsStringAsync());
        var otherSurface = otherJson.RootElement.GetProperty("surfaceId").GetString()!;
        var otherDetected = await client.PostAsJsonAsync($"/api/v1/surfaces/{otherSurface}/detect-layout", new { });
        Assert.Contains("ProjectionProfileLayout", await otherDetected.Content.ReadAsStringAsync());
    }

    [FittingFact]
    public async Task Optional_line_recovery_checks_primary_frame_and_preserves_existing_layout()
    {
        using var factory = new LayoutFactory(_package);
        var client = factory.CreateClient();
        var project = await (await client.PostAsJsonAsync("/api/v1/projects", new { name = "line-recovery-api" }))
            .Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var image = WritePage("recovery", (50, 85), (180, 215));
        var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-image",
            new { imagePath = image, kind = "codex-page" });
        var target = (await imported.Content.ReadFromJsonAsync<Dictionary<string, string>>())!;
        var request = $"/api/v1/surfaces/{target["surfaceId"]}/detect-layout?recoverMissingLines=true";

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(request, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(
            request + $"&frameRef={target["captureId"]}&columns=true", new { })).StatusCode);
        var stale = await client.PostAsJsonAsync(request + "&frameRef=cap-stale", new { });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stale.StatusCode);
        Assert.Contains("primary capture", await stale.Content.ReadAsStringAsync());

        var correct = request + $"&frameRef={target["captureId"]}";
        var detected = await client.PostAsJsonAsync(correct, new { });
        Assert.Equal(HttpStatusCode.OK, detected.StatusCode);
        using var result = System.Text.Json.JsonDocument.Parse(await detected.Content.ReadAsStringAsync());
        Assert.True(result.RootElement.GetProperty("lineCount").GetInt32() > 0);
        Assert.Equal(System.Text.Json.JsonValueKind.Array, result.RootElement.GetProperty("linesForReview").ValueKind);
        var saved = await client.GetStringAsync($"/api/v1/projects/{project["id"]}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsJsonAsync(correct, new { })).StatusCode);
        Assert.Equal(saved, await client.GetStringAsync($"/api/v1/projects/{project["id"]}"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
