using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class ObjectPageOrderHttpTests
{
    private const string Editor = "generated-order-editor";
    private const string Reader = "generated-order-reader";
    private static readonly EntityId Collection = new(EntityKind.Collection, "first");
    private static readonly EntityId Other = new(EntityKind.Collection, "other");

    [Fact]
    public async Task Display_order_persists_without_changing_original_pdf_order_bytes_or_receipt()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        SeedRoles(store);
        store.SaveProject(new NativeProject { Id = Collection, Name = "PDF collection", Objects = [] });
        byte[] bytes = PdfBytes();
        var uploaded = await UploadPdf(client, bytes);
        var captured = store.LoadProject(Collection)!;
        var obj = Assert.Single(captured.Objects);
        string[] sourceOrder = obj.Surfaces.Select(page => page.Id.ToString()).ToArray();
        string originalPath = Path.Combine(Path.GetDirectoryName(obj.Surfaces[0].Captures[0].ImageLocation)!, "source.pdf");
        Assert.Equal(bytes, File.ReadAllBytes(originalPath));
        byte[][] capturedImages = obj.Surfaces.Select(page => File.ReadAllBytes(page.Captures[0].ImageLocation)).ToArray();
        Assert.Null(obj.PagePresentationOrder);

        // The moved pages retain their original relative order, even when request IDs are reversed.
        using var moved = await Move(client, Collection, obj.Id, captured.Version,
            [sourceOrder[2], sourceOrder[1]], sourceOrder[0]);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var receipt = await Read(moved);
        Assert.True(receipt.GetProperty("changed").GetBoolean());
        Assert.Equal(captured.Version + 1, receipt.GetProperty("version").GetInt64());
        string[] expected = [sourceOrder[1], sourceOrder[2], sourceOrder[0]];
        Assert.Equal(expected, Strings(receipt.GetProperty("surfaceIds")));

        using var fresh = factory.CreateClient();
        var compact = await View(fresh, Collection);
        var displayed = Assert.Single(compact.GetProperty("objects").EnumerateArray().ToArray());
        Assert.True(displayed.GetProperty("pageOrderEditable").GetBoolean());
        Assert.Equal(expected, Strings(displayed.GetProperty("pagePresentationOrder")));
        Assert.Equal(sourceOrder, displayed.GetProperty("surfaces").EnumerateArray().Select(page => page.GetProperty("id").GetString()));

        var saved = store.LoadProject(Collection)!;
        var savedObject = Assert.Single(saved.Objects);
        Assert.Equal(NativeJson.Save(captured), NativeJson.Save(saved with
        {
            Version = captured.Version, Objects = [savedObject with { PagePresentationOrder = null }],
        }));
        Assert.Equal(bytes, File.ReadAllBytes(originalPath));
        for (int i = 0; i < obj.Surfaces.Count; i++)
            Assert.Equal(capturedImages[i], File.ReadAllBytes(savedObject.Surfaces[i].Captures[0].ImageLocation));
        var reused = await UploadPdf(client, bytes);
        Assert.True(reused.GetProperty("reused").GetBoolean());
        Assert.Equal(uploaded.GetProperty("pages").GetRawText(), reused.GetProperty("pages").GetRawText());
        Assert.Equal(saved.Version, store.LoadProject(Collection)!.Version);

        using var noChange = await Move(client, Collection, obj.Id, saved.Version,
            [sourceOrder[2], sourceOrder[1]], sourceOrder[0]);
        Assert.Equal(HttpStatusCode.OK, noChange.StatusCode);
        Assert.False((await Read(noChange)).GetProperty("changed").GetBoolean());
        Assert.Equal(saved.Version, store.LoadProject(Collection)!.Version);
        using var reset = await Move(client, Collection, obj.Id, saved.Version, [sourceOrder[0]], sourceOrder[1]);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Null(Assert.Single(store.LoadProject(Collection)!.Objects).PagePresentationOrder);
    }

    [Fact]
    public async Task Access_scope_stale_revision_and_publisher_order_prevent_writes()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        SeedRoles(store);
        var editable = Object("editable");
        var publisher = Object("publisher") with
        {
            ExternalRefs = new Dictionary<string, string> { ["iiif-manifest"] = "https://example.invalid/publisher" },
        };
        var foreign = Object("foreign");
        store.SaveProject(new NativeProject { Id = Collection, Name = "Owned", Objects = [editable, publisher] });
        store.SaveProject(new NativeProject { Id = Other, Name = "Separate", Objects = [foreign] });
        var current = store.LoadProject(Collection)!;
        string memberBefore = NativeJson.Save(current);
        string otherBefore = NativeJson.Save(store.LoadProject(Other)!);
        string first = editable.Surfaces[0].Id.ToString();
        string second = editable.Surfaces[1].Id.ToString();
        string unrelated = foreign.Surfaces[0].Id.ToString();
        var protectedView = (await View(client, Collection)).GetProperty("objects")[1];
        Assert.True(protectedView.GetProperty("pageOrderProtected").GetBoolean());
        Assert.False(protectedView.GetProperty("pageOrderEditable").GetBoolean());

        await Rejected(Collection, editable.Id, [first], null, HttpStatusCode.Unauthorized, null);
        await Rejected(Collection, editable.Id, [first], null, HttpStatusCode.Forbidden, Reader);
        await Rejected(Other, foreign.Id, [unrelated], null, HttpStatusCode.Forbidden);
        await Rejected(Collection, foreign.Id, [first], null, HttpStatusCode.NotFound);
        await Rejected(Collection, editable.Id, [unrelated], null, HttpStatusCode.UnprocessableEntity);
        await Rejected(Collection, editable.Id, [first], unrelated, HttpStatusCode.UnprocessableEntity);
        await Rejected(Collection, editable.Id, [first, first], second, HttpStatusCode.UnprocessableEntity);
        await Rejected(Collection, publisher.Id, [publisher.Surfaces[0].Id.ToString()], null, HttpStatusCode.UnprocessableEntity);
        Assert.Equal(memberBefore, NativeJson.Save(store.LoadProject(Collection)!));
        Assert.Equal(otherBefore, NativeJson.Save(store.LoadProject(Other)!));

        store.SaveProject(current with { Name = "Concurrent edit retained" });
        await Rejected(Collection, editable.Id, [first], null, HttpStatusCode.PreconditionFailed);
        Assert.Equal("Concurrent edit retained", store.LoadProject(Collection)!.Name);
        Assert.All(store.LoadProject(Collection)!.Objects, owner => Assert.Null(owner.PagePresentationOrder));

        async Task Rejected(EntityId collection, EntityId owner, string[] pages, string? before,
            HttpStatusCode status, string? key = Editor)
        {
            using var denied = await Move(client, collection, owner, current.Version, pages, before, key);
            Assert.Equal(status, denied.StatusCode);
        }
    }

    [Fact]
    public async Task Parallel_moves_from_exact_same_version_cannot_overwrite_each_other()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        SeedRoles(store);
        var owner = Object("editable");
        store.SaveProject(new NativeProject { Id = Collection, Name = "Concurrent", Objects = [owner] });
        var current = store.LoadProject(Collection)!;
        string[] source = owner.Surfaces.Select(page => page.Id.ToString()).ToArray();
        var outcomes = await Task.WhenAll(
            Move(client, Collection, owner.Id, current.Version, [source[0]], null),
            Move(client, Collection, owner.Id, current.Version, [source[2]], source[0]));
        try
        {
            var accepted = Assert.Single(outcomes, outcome => outcome.StatusCode == HttpStatusCode.OK);
            Assert.Single(outcomes, outcome => outcome.StatusCode == HttpStatusCode.PreconditionFailed);
            var saved = store.LoadProject(Collection)!;
            Assert.Equal(current.Version + 1, saved.Version);
            Assert.Equal(Strings((await Read(accepted)).GetProperty("surfaceIds")),
                Assert.Single(saved.Objects).PagePresentationOrder!.Select(id => id.ToString()));
        }
        finally
        {
            foreach (var outcome in outcomes) outcome.Dispose();
        }
    }

    private static async Task<HttpResponseMessage> Move(HttpClient client, EntityId scope, EntityId owner, long projectVersion,
        string[] surfaceIds, string? beforeSurfaceId, string? key = Editor)
    {
        using var message = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/projects/{scope}/objects/{owner}/page-order");
        message.Content = JsonContent.Create(new { projectVersion, surfaceIds, beforeSurfaceId });
        if (key is not null) message.Headers.Add("X-Api-Key", key);
        return await client.SendAsync(message);
    }

    private static async Task<JsonElement> View(HttpClient client, EntityId project)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{project}");
        message.Headers.Add("X-Api-Key", Editor);
        message.Headers.Add("X-Leviathan-Project-View", "pages");
        using var response = await client.SendAsync(message);
        response.EnsureSuccessStatusCode();
        return await Read(response);
    }

    private static async Task<JsonElement> UploadPdf(HttpClient client, byte[] bytes)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{Collection}/upload-pdf");
        message.Content = new ByteArrayContent(bytes);
        message.Content.Headers.ContentType = new("application/octet-stream");
        message.Headers.Add("X-Api-Key", Editor);
        message.Headers.Add("X-Leviathan-Pdf-Name", "test.pdf");
        using var response = await client.SendAsync(message);
        response.EnsureSuccessStatusCode();
        return await Read(response);
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using var value = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        return value.RootElement.Clone();
    }

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(value => value.GetString()!).ToArray();

    private static NativeObject Object(string name) => new()
    {
        Id = new(EntityKind.PhysicalObject, name),
        Surfaces = Enumerable.Range(1, 3).Select(index => new NativeSurface
        {
            Id = new(EntityKind.Surface, $"{name}-{index}"), Kind = "codex-page", Captures = [], Lines = [], Regions = [],
        }).ToArray(),
    };

    private static void SeedRoles(LocalStore store)
    {
        var editor = store.CreateUser("Generated editor", UserRole.Annotator, UserKeys.Hash(Editor));
        var reader = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash(Reader));
        store.AddProjectMember(Collection, editor.Id);
        store.AddProjectMember(Collection, reader.Id);
    }

    private static byte[] PdfBytes()
    {
        using var output = new MemoryStream();
        using var pdf = SKDocument.CreatePdf(output);
        for (int i = 0; i < 3; i++)
        {
            using var canvas = pdf.BeginPage(60 + i, 60);
            canvas.Clear(SKColors.White);
            pdf.EndPage();
        }
        pdf.Close();
        return output.ToArray();
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string root = Directory.CreateTempSubdirectory("lt-page-order-").FullName;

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
