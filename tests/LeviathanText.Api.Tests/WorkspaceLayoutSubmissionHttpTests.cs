using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class WorkspaceLayoutSubmissionHttpTests : IDisposable
{
    private const string AdminKey = "generated-layout-admin";
    private const string EditorKey = "generated-layout-editor";
    private const string ReaderKey = "generated-layout-reader";
    private readonly string _root = Directory.CreateTempSubdirectory("lt-project-layout-").FullName;

    private sealed class Factory(string root, bool readOnly = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(root, "workspace.db"));
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LeviathanText:Auth:ApiKey"] = AdminKey,
                    ["LeviathanText:Auth:ProjectMembership"] = "true",
                    ["LeviathanText:Auth:ReadOnly"] = readOnly.ToString(),
                }));
        }
    }

    [Fact]
    public async Task Project_layout_requires_authority_exact_surface_and_current_frame_before_a_save()
    {
        using var factory = new Factory(_root);
        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", AdminKey);
        string imagePath = WriteImage();
        var owned = await Import(admin, imagePath, "Owned layout");
        var other = await Import(admin, imagePath, "Private layout");
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var editor = store.CreateUser("Generated editor", UserRole.Annotator, UserKeys.Hash(EditorKey));
            var reader = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
            store.AddProjectMember(EntityId.Parse(owned.Project), editor.Id);
            store.AddProjectMember(EntityId.Parse(owned.Project), reader.Id);
        }
        using var client = factory.CreateClient();
        string before = await admin.GetStringAsync($"/api/v1/projects/{owned.Project}");
        string privateBefore = await admin.GetStringAsync($"/api/v1/projects/{other.Project}");
        string ownedRoute = $"/api/v1/projects/{owned.Project}/surfaces/{owned.Surface}/detect-layout";

        async Task<string> Submit(string route, string? key, HttpStatusCode expected)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(new { }) };
            if (key is not null) request.Headers.Add("X-Api-Key", key);
            using var response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }

        await Submit(ownedRoute, null, HttpStatusCode.Unauthorized);
        await Submit(ownedRoute, ReaderKey, HttpStatusCode.Forbidden);
        await Submit($"/api/v1/projects/{other.Project}/surfaces/{other.Surface}/detect-layout", EditorKey, HttpStatusCode.Forbidden);
        Assert.Contains("inputMissing", await Submit($"/api/v1/projects/{owned.Project}/surfaces/{other.Surface}/detect-layout",
            EditorKey, HttpStatusCode.NotFound));
        Assert.Contains("frameUnregistered", await Submit(ownedRoute + "?frameRef=cap-stale", EditorKey,
            HttpStatusCode.UnprocessableEntity));
        Assert.Contains("frameUnregistered", await Submit(ownedRoute + "?columns=true&requireColumnSplit=true&frameRef=cap-stale",
            EditorKey, HttpStatusCode.UnprocessableEntity));
        var declined = await Submit(ownedRoute + $"?columns=true&requireColumnSplit=true&frameRef={owned.Capture}", EditorKey,
            HttpStatusCode.OK);
        using (var json = JsonDocument.Parse(declined))
            Assert.Equal(0, json.RootElement.GetProperty("lineCount").GetInt32());
        Assert.Equal(before, await admin.GetStringAsync($"/api/v1/projects/{owned.Project}"));
        Assert.Equal(privateBefore, await admin.GetStringAsync($"/api/v1/projects/{other.Project}"));

        var accepted = await Submit(ownedRoute + $"?frameRef={owned.Capture}", EditorKey, HttpStatusCode.OK);
        using (var json = JsonDocument.Parse(accepted))
            Assert.True(json.RootElement.GetProperty("lineCount").GetInt32() > 0);
        string saved = await admin.GetStringAsync($"/api/v1/projects/{owned.Project}");
        using var previous = JsonDocument.Parse(before);
        using var current = JsonDocument.Parse(saved);
        Assert.Equal(previous.RootElement.GetProperty("version").GetInt64() + 1,
            current.RootElement.GetProperty("version").GetInt64());
        await Submit(ownedRoute + $"?frameRef={owned.Capture}", EditorKey, HttpStatusCode.UnprocessableEntity);
        Assert.Equal(saved, await admin.GetStringAsync($"/api/v1/projects/{owned.Project}"));
    }

    [Fact]
    public async Task Project_layout_respects_deployment_read_only_before_any_layout_or_model_access()
    {
        using var factory = new Factory(_root, readOnly: true);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", AdminKey);
        using var response = await client.PostAsJsonAsync("/api/v1/projects/col-fixture/surfaces/surf-fixture/detect-layout", new { });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("read_only", await response.Content.ReadAsStringAsync());
    }

    private static async Task<(string Project, string Surface, string Capture)> Import(HttpClient admin, string imagePath, string name)
    {
        using var created = await admin.PostAsJsonAsync("/api/v1/projects", new { name });
        created.EnsureSuccessStatusCode();
        string project = (await created.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["id"];
        using var imported = await admin.PostAsJsonAsync($"/api/v1/projects/{project}/import-image",
            new { imagePath, kind = "inscription-face" });
        imported.EnsureSuccessStatusCode();
        var ids = (await imported.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>())!;
        return (project, ids["surfaceId"].GetString()!, ids["captureId"].GetString()!);
    }

    private string WriteImage()
    {
        string path = Path.Combine(_root, "layout-source.png");
        using var bitmap = new SKBitmap(200, 120);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(new SKRect(10, 20, 190, 40), paint);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, png.ToArray());
        return path;
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
