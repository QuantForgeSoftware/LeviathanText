using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeviathanText.Api.Tests;

public sealed class IiifUploadHttpTests
{
    private static readonly EntityId Project = new(EntityKind.Collection, "browser-iiif");
    private const string Admin = "generated-iiif-admin";
    private const string Editor = "generated-iiif-editor";
    private const string NamedAdmin = "generated-iiif-named-admin";
    private static string Route => $"/api/v1/projects/{Project}/upload-iiif";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Preview_and_import_preserve_publisher_page_order_and_rights_without_fetching_images(bool presentation2)
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string origin = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
        string json = Manifest(presentation2, origin);
        byte[] content = [0xef, 0xbb, 0xbf, .. Encoding.UTF8.GetBytes(json)];
        string checksum = Convert.ToHexStringLower(SHA256.HashData(content));

        using var preview = await Send(client, content, preview: true);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True(preview.Headers.CacheControl?.NoStore);
        using var summary = JsonDocument.Parse(await preview.Content.ReadAsByteArrayAsync());
        Assert.Equal(checksum, summary.RootElement.GetProperty("manifestSha256").GetString());
        Assert.Equal("Greek manuscript", summary.RootElement.GetProperty("manifestLabel").GetString());
        Assert.Equal("Manifest attribution", summary.RootElement.GetProperty("rightsStatement").GetString());
        Assert.Equal("https://example.invalid/rights", summary.RootElement.GetProperty("rightsUri").GetString());
        Assert.Equal(new[] { "Leaf 12v", "Leaf 2r" }, summary.RootElement.GetProperty("pages").EnumerateArray()
            .Select(page => page.GetProperty("canvasLabel").GetString()));
        Assert.Contains("without supported image bodies skipped", summary.RootElement.GetProperty("warnings")[0].GetString()!);
        Assert.False(listener.Pending());
        Assert.Empty(store.LoadProject(Project)!.Objects);

        using var missingPreview = await Send(client, content, preview: false);
        Assert.Equal(HttpStatusCode.BadRequest, missingPreview.StatusCode);
        using var changed = await Send(client, [.. content, (byte)'\n'], preview: false, checksum: checksum);
        Assert.Equal(HttpStatusCode.PreconditionFailed, changed.StatusCode);
        Assert.Empty(store.LoadProject(Project)!.Objects);

        using var response = await Send(client, content, preview: false, checksum: checksum);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var receipt = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        var saved = store.LoadProject(Project)!;
        var obj = Assert.Single(saved.Objects);
        Assert.Equal(obj.Id.ToString(), receipt.RootElement.GetProperty("objectId").GetString());
        Assert.Equal(2L, saved.Version);
        Assert.Equal("https://example.invalid/manifest", obj.ExternalRefs["iiif-manifest"]);
        Assert.Equal("https://example.invalid/rights", obj.Metadata["iiif:rights"]);
        Assert.Equal("Greek manuscript", obj.Metadata["iiif:label"]);
        Assert.Equal(new[] { "Leaf 12v", "Leaf 2r" }, obj.Surfaces.Select(surface => surface.ExternalRefs["iiif:label"]));
        Assert.Equal(new[] { "Leaf attribution", "Manifest attribution" },
            obj.Surfaces.Select(surface => Assert.Single(surface.Captures).RightsEvidenceRef));
        Assert.Equal("https://example.invalid/leaf-rights", obj.Surfaces[0].ExternalRefs["iiif:rights"]);
        Assert.Equal(obj.Surfaces.Select(surface => surface.Id.ToString()),
            receipt.RootElement.GetProperty("pages").EnumerateArray().Select(page => page.GetProperty("surfaceId").GetString()));
        foreach (var (surface, number) in obj.Surfaces.Zip(new[] { 12, 2 }))
        {
            var capture = Assert.Single(surface.Captures);
            Assert.Equal("codex-page", surface.Kind);
            Assert.Equal(capture.Id, capture.Frame.ImageRef);
            Assert.Equal("unavailable", capture.Frame.ImageChecksum.Algorithm);
            Assert.Equal($"{origin}/image/{number}.jpg", capture.ImageLocation);
            Assert.Equal($"https://example.invalid/canvas/{number}", surface.ExternalRefs[$"iiif:canvas:{capture.Id}"]);
            Assert.Equal(capture.ImageLocation, surface.ExternalRefs[$"iiif:image:{capture.Id}"]);
            Assert.Equal($"{origin}/service/{number}", surface.ExternalRefs[$"iiif:service:{capture.Id}"]);
            Assert.Empty(surface.Lines);
        }
        Assert.False(listener.Pending());
        Assert.Empty(Directory.EnumerateFileSystemEntries(factory.Root, "*.captures"));
    }

    [Fact]
    public async Task Concurrent_and_reloaded_exact_retries_return_one_project_scoped_upload_receipt()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        byte[] bytes = Encoding.UTF8.GetBytes(Manifest(false, "https://example.invalid"));
        string digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var responses = await Task.WhenAll(
            Send(client, bytes, preview: false, checksum: digest),
            Send(client, bytes, preview: false, checksum: digest));
        var receipts = new List<JsonElement>();
        foreach (var response in responses)
        {
            using (response)
            {
                response.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
                receipts.Add(json.RootElement.Clone());
            }
        }
        var first = Assert.Single(receipts, receipt => !receipt.GetProperty("reused").GetBoolean());
        var repeat = Assert.Single(receipts, receipt => receipt.GetProperty("reused").GetBoolean());
        Assert.Equal(first.GetProperty("objectId").GetString(), repeat.GetProperty("objectId").GetString());
        Assert.Equal(first.GetProperty("pages").GetRawText(), repeat.GetProperty("pages").GetRawText());
        var saved = store.LoadProject(Project)!;
        Assert.Equal(2L, saved.Version);
        var imported = Assert.Single(saved.Objects);
        Assert.Equal(digest, imported.Metadata[LeviathanText.Application.InterchangeService.IiifUploadSourceChecksum]);

        var firstPage = imported.Surfaces[0];
        var resolved = firstPage with { Captures = [firstPage.Captures[0] with { ImageLocation = "/synthetic-cached-image.jpg" }] };
        store.SaveProject(saved with { Objects = [imported with { Surfaces = [resolved, imported.Surfaces[1]] }] });
        using var reloaded = factory.CreateClient();
        using var afterLayout = await Send(reloaded, bytes, preview: false, checksum: digest);
        afterLayout.EnsureSuccessStatusCode();
        using var savedReply = JsonDocument.Parse(await afterLayout.Content.ReadAsByteArrayAsync());
        Assert.True(savedReply.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(first.GetProperty("pages").GetRawText(), savedReply.RootElement.GetProperty("pages").GetRawText());
        Assert.Equal(3L, store.LoadProject(Project)!.Version);
        Assert.Equal("/synthetic-cached-image.jpg", store.LoadProject(Project)!.Objects[0].Surfaces[0].Captures[0].ImageLocation);

        var elsewhere = new EntityId(EntityKind.Collection, "same-iiif-elsewhere");
        store.SaveProject(new NativeProject { Id = elsewhere, Name = "Other fixture", Objects = [] });
        using var otherCollection = await Send(client, bytes, preview: false, checksum: digest, projectId: elsewhere);
        otherCollection.EnsureSuccessStatusCode();
        using var otherReceipt = JsonDocument.Parse(await otherCollection.Content.ReadAsByteArrayAsync());
        Assert.False(otherReceipt.RootElement.GetProperty("reused").GetBoolean());
        Assert.NotEqual(first.GetProperty("objectId").GetString(), otherReceipt.RootElement.GetProperty("objectId").GetString());

        byte[] changed = [.. bytes, (byte)'\n'];
        using var differentBytes = await Send(client, changed, preview: false,
            checksum: Convert.ToHexStringLower(SHA256.HashData(changed)));
        differentBytes.EnsureSuccessStatusCode();
        using var differentReceipt = JsonDocument.Parse(await differentBytes.Content.ReadAsByteArrayAsync());
        Assert.False(differentReceipt.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(2, store.LoadProject(Project)!.Objects.Count);

        string path = Path.Combine(factory.Root, "host-manifest.json");
        await File.WriteAllBytesAsync(path, bytes);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{Project}/import-iiif");
        request.Headers.Add("X-Api-Key", Admin);
        request.Content = new StringContent(JsonSerializer.Serialize(new { manifestPath = path, manuscriptPages = true }),
            Encoding.UTF8, "application/json");
        using var hostImport = await client.SendAsync(request);
        hostImport.EnsureSuccessStatusCode();
        Assert.Equal(3, store.LoadProject(Project)!.Objects.Count);
    }

    [Fact]
    public async Task Authorization_precedes_request_body_read_and_is_rechecked_after_upload()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var account = Seed(store);
        foreach (var (key, code) in new[] { ((string?)null, 401), (Editor, 403) })
        {
            using var body = new ObservedBody("invalid input"u8.ToArray());
            var response = await SendDirect(factory, body, key);
            Assert.Equal(code, response.Response.StatusCode);
            Assert.Equal(0, body.Reads);
        }

        using var revokedBody = new ObservedBody(Encoding.UTF8.GetBytes(Manifest(false, "https://example.invalid")),
            () => store.DisableUser(account.Id));
        var revoked = await SendDirect(factory, revokedBody, NamedAdmin);
        Assert.Equal(403, revoked.Response.StatusCode);
        Assert.True(revokedBody.Reads > 0);
        Assert.Empty(store.LoadProject(Project)!.Objects);
    }

    [Theory]
    [InlineData(false, "file:///synthetic.jpg", false)]
    [InlineData(true, "file:///synthetic.jpg", false)]
    [InlineData(false, "data:image/png,synthetic", false)]
    [InlineData(false, "https://fixture-user@example.invalid/", false)]
    [InlineData(false, "file:///synthetic-service", true)]
    [InlineData(true, "file:///synthetic-service", true)]
    public async Task An_unsupported_image_reference_rejects_the_whole_manifest(bool presentation2, string invalidOrigin,
        bool service)
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        string sourceUrl = service ? "https://example.invalid/service/12" : "https://example.invalid/image/12.jpg";
        byte[] content = Encoding.UTF8.GetBytes(Manifest(presentation2, "https://example.invalid")
            .Replace(sourceUrl, invalidOrigin, StringComparison.Ordinal));
        using var preview = await Send(client, content, preview: true);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, preview.StatusCode);
        Assert.Contains("absolute HTTP or HTTPS", await preview.Content.ReadAsStringAsync());
        using var actual = await Send(client, content, preview: false,
            checksum: Convert.ToHexStringLower(SHA256.HashData(content)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, actual.StatusCode);
        Assert.Empty(store.LoadProject(Project)!.Objects);
    }

    [Fact]
    public async Task Rejects_oversized_json_excess_canvases_and_read_only_mode()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        using var tooLarge = await Send(client, new byte[2 * 1024 * 1024 + 1], preview: true);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        using var unknownLength = new ObservedBody(new byte[2 * 1024 * 1024 + 1]);
        var streamed = await SendDirect(factory, unknownLength, Admin);
        Assert.Equal(413, streamed.Response.StatusCode);
        Assert.True(unknownLength.Reads > 1);
        using var badJson = await Send(client, "{[]"u8.ToArray(), preview: true);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badJson.StatusCode);
        var tooMany = JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "Manifest", items = Enumerable.Repeat(new { type = "Canvas" }, 1001),
        });
        using var excessive = await Send(client, tooMany, preview: true);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, excessive.StatusCode);
        Assert.Contains("1000 canvases", await excessive.Content.ReadAsStringAsync());
        factory.Services.GetRequiredService<IConfiguration>()["LeviathanText:Auth:ReadOnly"] = "true";
        using var readOnly = await Send(client, "{}"u8.ToArray(), preview: true);
        Assert.Equal(HttpStatusCode.Forbidden, readOnly.StatusCode);
        Assert.Empty(store.LoadProject(Project)!.Objects);
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, byte[] content, bool preview,
        string? checksum = null, EntityId? projectId = null)
    {
        string route = projectId is null ? Route : $"/api/v1/projects/{projectId}/upload-iiif";
        using var request = new HttpRequestMessage(HttpMethod.Post, preview ? route + "?preview=true" : route);
        request.Headers.Add("X-Api-Key", Admin);
        if (checksum is not null) request.Headers.IfMatch.Add(new EntityTagHeaderValue('"' + checksum + '"'));
        request.Content = new ByteArrayContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await client.SendAsync(request);
    }

    private static Task<HttpContext> SendDirect(Factory factory, Stream body, string? key) => factory.Server.SendAsync(context =>
    {
        context.Request.Method = "POST";
        context.Request.Path = Route;
        context.Request.QueryString = new QueryString("?preview=true");
        context.Request.ContentType = "application/octet-stream";
        context.Request.Body = body;
        if (key is not null) context.Request.Headers["X-Api-Key"] = key;
    });

    private static UserAccount Seed(LocalStore store)
    {
        store.SaveProject(new NativeProject { Id = Project, Name = "Disposable IIIF projection", Objects = [] });
        var editor = store.CreateUser("Generated editor", UserRole.Annotator, UserKeys.Hash(Editor));
        store.AddProjectMember(Project, editor.Id);
        return store.CreateUser("Generated admin", UserRole.Admin, UserKeys.Hash(NamedAdmin));
    }

    private static string Manifest(bool v2, string origin) => v2 ? $$$$$"""
        {
          "@context":"https://iiif.io/api/presentation/2/context.json","@type":"sc:Manifest",
          "@id":"https://example.invalid/manifest","label":"Greek manuscript","license":"https://example.invalid/rights",
          "attribution":"Manifest attribution",
          "sequences":[{"canvases":[
            {"@type":"sc:Canvas","@id":"https://example.invalid/canvas/12","label":"Leaf 12v",
             "license":"https://example.invalid/leaf-rights","attribution":"Leaf attribution","images":[
                {"motivation":"sc:painting","on":"https://example.invalid/canvas/12",
                 "resource":{"@type":"dctypes:Image","@id":"{{{{{origin}}}}}/image/12.jpg","service":{"@id":"{{{{{origin}}}}}/service/12"}}}]},
            {"@type":"sc:Canvas","@id":"https://example.invalid/canvas/empty","images":[]},
            {"@type":"sc:Canvas","@id":"https://example.invalid/canvas/2","label":"Leaf 2r","images":[
                {"motivation":"sc:painting","on":"https://example.invalid/canvas/2",
                 "resource":{"@type":"dctypes:Image","@id":"{{{{{origin}}}}}/image/2.jpg","service":{"@id":"{{{{{origin}}}}}/service/2"}}}]}
          ]}]}
        """ : $$$$$"""
        {
          "@context":["https://iiif.io/api/presentation/3/context.json"],"type":"Manifest",
          "id":"https://example.invalid/manifest","label":{"el":["Greek manuscript"]},"rights":"https://example.invalid/rights",
          "requiredStatement":{"value":{"el":["Manifest attribution"]}},
          "items":[
            {"type":"Canvas","id":"https://example.invalid/canvas/12","label":{"en":["Leaf 12v"]},
             "rights":"https://example.invalid/leaf-rights","requiredStatement":{"value":{"en":["Leaf attribution"]}},
             "items":[{"items":[{"body":{"type":"Image","id":"{{{{{origin}}}}}/image/12.jpg","service":[{"@id":"{{{{{origin}}}}}/service/12"}]}}]}]},
            {"type":"Canvas","id":"https://example.invalid/canvas/empty","items":[]},
            {"type":"Canvas","id":"https://example.invalid/canvas/2","label":{"en":["Leaf 2r"]},
             "items":[{"items":[{"body":{"type":"Image","id":"{{{{{origin}}}}}/image/2.jpg","service":{"id":"{{{{{origin}}}}}/service/2"}}}]}]}
          ] }
        """;

    private sealed class ObservedBody(byte[] bytes, Action? read = null) : MemoryStream(bytes)
    {
        public int Reads { get; private set; }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Reads++ == 0) read?.Invoke();
            return base.ReadAsync(buffer, cancellationToken);
        }
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("lt-iiif-upload-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(Root, "workspace.db"));
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LeviathanText:Auth:ApiKey"] = Admin,
                ["LeviathanText:Auth:ProjectMembership"] = "true",
            }));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
