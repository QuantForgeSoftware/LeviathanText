using System.Net;
using System.Net.Http.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class NamedLayoutJobHttpTests
{
    [Fact]
    public async Task Named_layout_rejects_roles_scope_invalid_bindings_and_missing_profiles_without_creating_jobs()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var project = new NativeProject { Id = new(EntityKind.Collection, "owned"), Name = "Generated named job", Objects = [] };
        var other = project with { Id = new(EntityKind.Collection, "other") };
        store.SaveProject(project);
        store.SaveProject(other);
        var editor = store.CreateUser("Generated editor", UserRole.Annotator, UserKeys.Hash("fixture-layout-editor"));
        var reader = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash("fixture-layout-reader"));
        store.AddProjectMember(project.Id, editor.Id);
        store.AddProjectMember(project.Id, reader.Id);
        var valid = new
        {
            idempotencyKey = "fixture-layout-key", kind = "codex-page",
            profileName = "good-name", profileVersion = new string('a', 64),
            pages = new[] { new { surfaceId = "surf-selected", captureId = "cap-first", frameRef = "cap-frame", sha256 = new string('b', 64) } },
        };

        await Refuse(project.Id, HttpStatusCode.Unauthorized, null, valid);
        await Refuse(project.Id, HttpStatusCode.Forbidden, "fixture-layout-reader", valid);
        await Refuse(other.Id, HttpStatusCode.Forbidden, "fixture-layout-editor", valid);
        await Refuse(project.Id, HttpStatusCode.BadRequest, "fixture-layout-editor", valid with { profileName = "bad:name" });
        await Refuse(project.Id, HttpStatusCode.BadRequest, "fixture-layout-editor", valid with { profileVersion = "stale" });
        await Refuse(project.Id, HttpStatusCode.BadRequest, "fixture-layout-editor", valid with { pages = [.. valid.pages, .. valid.pages] });
        await Refuse(project.Id, HttpStatusCode.Conflict, "fixture-layout-editor", valid);
        Assert.Empty(store.LoadJobs());

        async Task Refuse(EntityId id, HttpStatusCode status, string? key, object body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{id}/layout-profile-jobs");
            if (key is not null) request.Headers.Add("X-Api-Key", key);
            request.Content = JsonContent.Create(body);
            using var result = await client.SendAsync(request);
            Assert.Equal(status, result.StatusCode);
        }
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string root = Directory.CreateTempSubdirectory("lt-named-layout-job-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(root, "workspace.db"));
            builder.UseSetting("LeviathanText:Auth:ProjectMembership", "true");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
