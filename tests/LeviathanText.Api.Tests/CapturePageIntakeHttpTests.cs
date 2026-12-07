using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class CapturePageIntakeHttpTests
{
    private const string Annotator = "generated-page-uploader";
    private const string Reader = "generated-page-reader";
    private const string ImageName = "εἰκών 01.png";
    private static readonly EntityId Project = new(EntityKind.Collection, "blank-image");
    private static readonly EntityId Foreign = new(EntityKind.Collection, "outside-page-project");

    private const string GoodPage = $"""
        <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
          <Page imageFilename="{ImageName}" imageWidth="100" imageHeight="80">
            <ReadingOrder><OrderedGroup id="order"><RegionRefIndexed index="0" regionRef="bottom"/><RegionRefIndexed index="1" regionRef="top"/></OrderedGroup></ReadingOrder>
            <TextRegion id="top"><Coords points="0,0 100,0 100,35 0,35"/>
              <TextLine id="first"><Coords points="6,4 86,4 86,22 6,22"/><Baseline points="7,17 83,17"/>
                <TextEquiv><Unicode>Ἄνθρωπος,</Unicode></TextEquiv></TextLine>
            </TextRegion>
            <TextRegion id="bottom"><Coords points="0,40 100,40 100,80 0,80"/>
              <TextLine id="second"><Coords points="8,48 91,48 91,65 8,65"/><Baseline points="10,61 89,61"/>
                <TextEquiv><Unicode>λόγος·</Unicode></TextEquiv></TextLine>
            </TextRegion>
            <GraphicRegion id="graphic"><Coords points="8,68 11,68 11,72 8,72"/></GraphicRegion>
          </Page>
        </PcGts>
        """;

    [Fact]
    public async Task Attached_layout_retains_the_exact_existing_image_and_page_and_is_published_once()
    {
        using var factory = new Workspace();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (route, preview, original, source) = await UploadImage(client, store);

        var results = await Task.WhenAll(
            Attach(client, route, preview, "σελίς.xml", GoodPage),
            Attach(client, route, preview, "σελίς.xml", GoodPage));
        var success = Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, response => response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict);
        var receipt = await success.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(success.Headers.CacheControl?.NoStore);
        Assert.Equal(2, receipt.GetProperty("lineCount").GetInt32());
        Assert.Equal(2, receipt.GetProperty("regionCount").GetInt32());
        Assert.Equal("GraphicRegion", Assert.Single(receipt.GetProperty("issues").EnumerateArray()).GetProperty("element").GetString());

        var current = store.LoadProject(Project)!;
        Assert.Equal(original.Version + 1, current.Version);
        Assert.Equal(current.Version, receipt.GetProperty("version").GetInt64());
        var oldObject = Assert.Single(original.Objects);
        var obj = Assert.Single(current.Objects);
        Assert.Equal(oldObject.Id, obj.Id);
        var oldSurface = Assert.Single(oldObject.Surfaces);
        var surface = Assert.Single(obj.Surfaces);
        Assert.Equal(oldSurface.Id, surface.Id);
        var oldCapture = Assert.Single(oldSurface.Captures);
        var capture = Assert.Single(surface.Captures);
        Assert.Equal(oldCapture, capture);
        Assert.Equal(source, await File.ReadAllBytesAsync(capture.ImageLocation));
        var attachment = Assert.Single(obj.Attachments);
        Assert.Equal("σελίς.xml", attachment.Name);
        Assert.Equal(GoodPage, attachment.Content);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(GoodPage))), attachment.Sha256);
        Assert.Equal(attachment.Sha256, obj.Metadata["page:sourceSha256"]);
        Assert.Equal(new[] { 1, 0 }, surface.Regions.Select(region => region.ReadingOrderIndex!.Value));
        Assert.All(surface.Lines, row => Assert.Equal(capture.Frame.ImageRef, row.FrameRef));
        Assert.Equal(new[] { "Ἄνθρωπος,", "λόγος·" }, surface.Revisions.Select(revision => revision.Text));
        Assert.All(surface.Revisions, revision => Assert.Equal(TextLayer.L1Diplomatic, revision.Layer));
        using var q = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{Project}/surfaces/{surface.Id}/diplomatic");
        q.Headers.Add("X-Api-Key", Reader);
        using var overview = await client.SendAsync(q);
        overview.EnsureSuccessStatusCode();
        Assert.Equal("λόγος·\nἌνθρωπος,", (await overview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString());
        Assert.Empty(store.LoadProject(Foreign)!.Objects);
        foreach (var result in results) result.Dispose();
    }

    [Fact]
    public async Task Diplomatic_batch_appends_once_and_keeps_all_rows_unchanged_on_conflict()
    {
        using var factory = new Workspace();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (upload, preview, _, source) = await UploadImage(client, store);
        using var attached = await Attach(client, upload, preview, "batch.xml", GoodPage);
        attached.EnsureSuccessStatusCode();
        var project = store.LoadProject(Project)!;
        var before = Assert.Single(Assert.Single(project.Objects).Surfaces);
        var capture = Assert.Single(before.Captures);
        string route = $"/api/v1/projects/{Project}/surfaces/{before.Id}/diplomatic-batch";
        var first = new
        {
            lineId = before.Lines[0].Id.ToString(),
            parentRevisionId = before.Lines[0].DiplomaticRevisionId?.ToString(),
            text = "  Ἄνθρωπος, 𐅀· ",
        };
        var second = new
        {
            lineId = before.Lines[1].Id.ToString(),
            parentRevisionId = before.Lines[1].DiplomaticRevisionId?.ToString(),
            text = "",
        };
        var body = new
        {
            frameRef = capture.Frame.ImageRef.ToString(),
            imageSha256 = capture.Frame.ImageChecksum.Digest,
            projectVersion = project.Version,
            authorId = "untrusted-actor-name",
            rows = new[] { first, second },
        };
        async Task<HttpResponseMessage> Save(object value, string key = Annotator)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(value) };
            request.Headers.Add("X-Api-Key", key);
            return await client.SendAsync(request);
        }

        using var forbidden = await Save(body, Reader);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var staleParent = await Save(body with { rows = [first, second with { parentRevisionId = null }] });
        Assert.Equal(HttpStatusCode.Conflict, staleParent.StatusCode);
        using var foreignLine = await Save(body with { rows = [first, second with { lineId = "ln-unknown-on-this-page" }] });
        Assert.Equal(HttpStatusCode.NotFound, foreignLine.StatusCode);
        Assert.Equal(NativeJson.Save(project), NativeJson.Save(store.LoadProject(Project)!));

        var results = await Task.WhenAll(Save(body), Save(body));
        using var saved = Assert.Single(results, response => response.IsSuccessStatusCode);
        using var lostRace = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        var current = store.LoadProject(Project)!;
        Assert.Equal(project.Version + 1, current.Version);
        var owner = Assert.Single(current.Objects);
        var surface = Assert.Single(owner.Surfaces);
        Assert.Equal(before.Captures, surface.Captures);
        Assert.Equal(source, await File.ReadAllBytesAsync(capture.ImageLocation));
        var added = surface.Revisions.Skip(before.Revisions.Count).ToArray();
        Assert.Equal(new[] { first.text, second.text }, added.Select(revision => revision.Text));
        Assert.All(added, revision => Assert.NotEqual("untrusted-actor-name", revision.Author.Id));
        Assert.Equal(before.Lines.Select(line => line.DiplomaticRevisionId), added.Select(revision => revision.ParentRevisionId));
        Assert.Equal(added.Select(revision => (EntityId?)revision.Id), surface.Lines.Select(line => line.DiplomaticRevisionId));
        var preserved = surface with
        {
            Revisions = surface.Revisions.Take(before.Revisions.Count).ToArray(),
            Lines = surface.Lines.Select(line =>
                line with { DiplomaticRevisionId = before.Lines.Single(old => old.Id == line.Id).DiplomaticRevisionId }).ToArray(),
        };
        Assert.Equal(NativeJson.Save(project), NativeJson.Save(current with
        {
            Version = project.Version,
            Objects = [owner with { Surfaces = [preserved] }],
        }));
        using var noChange = await Save(body with
        {
            projectVersion = current.Version,
            rows = [first with { parentRevisionId = added[0].Id.ToString() }, second with { parentRevisionId = added[1].Id.ToString() }],
        });
        noChange.EnsureSuccessStatusCode();
        Assert.Empty((await noChange.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows").EnumerateArray());
        Assert.Equal(current.Version, store.LoadProject(Project)!.Version);
    }

    [Fact]
    public async Task Confirmation_recovers_only_the_exact_current_source_import_without_a_write()
    {
        using var factory = new Workspace();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (route, preview, initial, _) = await UploadImage(client, store);
        const string name = "σελίς.xml";
        var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(GoodPage)));

        using var empty = await Confirm(sha, name, preview.DerivativeId);
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);
        Assert.Equal(initial.Version, store.LoadProject(Project)!.Version);
        using var attached = await Attach(client, route, preview, name, "\ufeff" + GoodPage);
        attached.EnsureSuccessStatusCode();
        using var confirmed = await Confirm(sha, name, preview.DerivativeId);
        confirmed.EnsureSuccessStatusCode();
        Assert.True(confirmed.Headers.CacheControl?.NoStore);
        Assert.Equal(await attached.Content.ReadAsStringAsync(), await confirmed.Content.ReadAsStringAsync());
        var current = store.LoadProject(Project)!;
        Assert.Equal(initial.Version + 1, current.Version);
        using var wrongSha = await Confirm(new string('c', 64), name, preview.DerivativeId);
        using var wrongName = await Confirm(sha, "other.xml", preview.DerivativeId);
        using var staleCapture = await Confirm(sha, name, new string('0', 64));
        using var reader = await Confirm(sha, name, preview.DerivativeId, Reader);
        Assert.Equal(HttpStatusCode.NoContent, wrongSha.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, wrongName.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleCapture.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reader.StatusCode);
        Assert.Equal(current.Version, store.LoadProject(Project)!.Version);

        var obj = Assert.Single(current.Objects);
        var surface = Assert.Single(obj.Surfaces);
        var line = surface.Lines[0];
        var changed = line with { Baseline = [line.Baseline[0] with { Y = line.Baseline[0].Y + 1 }, .. line.Baseline.Skip(1)] };
        var newVersion = store.SaveProject(current with
        {
            Objects = [obj with { Surfaces = [surface with { Lines = [changed, .. surface.Lines.Skip(1)] }] }],
        });
        using var replaced = await Confirm(sha, name, preview.DerivativeId);
        Assert.Equal(HttpStatusCode.NoContent, replaced.StatusCode);
        var after = store.LoadProject(Project)!;
        Assert.Equal(newVersion, after.Version);
        var preserved = Assert.Single(after.Objects);
        Assert.Equal(sha, Assert.Single(preserved.Attachments).Sha256);
        Assert.Equal(changed.Baseline, Assert.Single(preserved.Surfaces).Lines[0].Baseline);
        Assert.Empty(Assert.Single(preserved.Surfaces).GeometryEdits);

        async Task<HttpResponseMessage> Confirm(string digest, string filename, string derivative, string key = Annotator)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                route + "/upload-page?frameRef=" + Uri.EscapeDataString(preview.SourceFrameRef) + "&attachmentSha256=" + digest);
            request.Headers.Add("X-Api-Key", key);
            request.Headers.Add("X-Leviathan-Page-Name", Uri.EscapeDataString(filename));
            request.Headers.IfMatch.Add(new EntityTagHeaderValue('"' + derivative + '"'));
            return await client.SendAsync(request);
        }
    }

    [Fact]
    public async Task Page_binding_admission_never_writes_on_bad_images_permissions_or_page_geometry()
    {
        using var factory = new Workspace();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (route, preview, original, _) = await UploadImage(client, store);
        var empty = Assert.Single(Assert.Single(original.Objects).Surfaces);

        await Rejected(route, preview, "p.xml", GoodPage, HttpStatusCode.Unauthorized, null);
        await Rejected(route, preview, "p.xml", GoodPage, HttpStatusCode.Forbidden, Reader);
        await Rejected(route.Replace($"/{Project}/", $"/{Foreign}/", StringComparison.Ordinal),
            preview, "p.xml", GoodPage, HttpStatusCode.Forbidden);
        await Rejected(route, preview with { DerivativeId = new string('1', 64) }, "p.xml", GoodPage, HttpStatusCode.PreconditionFailed);
        await Rejected(route, preview with { SourceFrameRef = "cap-other" }, "p.xml", GoodPage, HttpStatusCode.PreconditionFailed);
        await Rejected(route, preview, "../p.xml", GoodPage, HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace(ImageName, "other.png"), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace(ImageName, "../" + ImageName), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace("imageWidth=\"100\"", "imageWidth=\"101\""), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace("</PcGts>", "<Page/></PcGts>"), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace("7,17", "7.5,17"), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace("7,17", "179,17"), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", GoodPage.Replace("7,17", "x,17"), HttpStatusCode.UnprocessableEntity);
        await Rejected(route, preview, "p.xml", new string('x', TeiXml.MaxAttachmentBytes + 1), HttpStatusCode.RequestEntityTooLarge);
        var config = factory.Services.GetRequiredService<IConfiguration>();
        config["LeviathanText:Auth:ReadOnly"] = "true";
        await Rejected(route, preview, "p.xml", GoodPage, HttpStatusCode.Forbidden);
        config["LeviathanText:Auth:ReadOnly"] = "false";

        var untouched = store.LoadProject(Project)!;
        Assert.Equal(original.Version, untouched.Version);
        Assert.Empty(Assert.Single(untouched.Objects).Attachments);
        Assert.Empty(Assert.Single(Assert.Single(untouched.Objects).Surfaces).Lines);
        Assert.Empty(Assert.Single(Assert.Single(untouched.Objects).Surfaces).Regions);
        Assert.Equal(Assert.Single(empty.Captures), Assert.Single(Assert.Single(Assert.Single(untouched.Objects).Surfaces).Captures));

        async Task Rejected(string target, CaptureDisplayDescriptor shown, string filename, string xml, HttpStatusCode expected,
            string? auth = Annotator)
        {
            using var response = await Attach(client, target, shown, filename, xml, auth);
            Assert.Equal(expected, response.StatusCode);
        }
    }

    private static async Task<(string Route, CaptureDisplayDescriptor Preview, NativeProject Project, byte[] Source)>
        UploadImage(HttpClient client, LocalStore store)
    {
        store.SaveProject(new NativeProject { Id = Project, Name = "Blank authorized page", Objects = [] });
        store.SaveProject(new NativeProject { Id = Foreign, Name = "Separate project", Objects = [] });
        var editorAccount = store.CreateUser("Generated annotator", UserRole.Annotator, UserKeys.Hash(Annotator));
        var readerAccount = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash(Reader));
        store.AddProjectMember(Project, editorAccount.Id);
        store.AddProjectMember(Project, readerAccount.Id);
        using var pixels = new SKBitmap(100, 80);
        pixels.Erase(SKColors.White);
        using var img = pixels.Encode(SKEncodedImageFormat.Png, 100);
        byte[] source = img.ToArray();
        using var upload = UploadRequest($"/api/v1/projects/{Project}/upload-image", source, Annotator);
        upload.Headers.Add("X-Leviathan-Image-Name", Uri.EscapeDataString(ImageName));
        using var uploadReceipt = await client.SendAsync(upload);
        uploadReceipt.EnsureSuccessStatusCode();
        var saved = store.LoadProject(Project)!;
        var surface = Assert.Single(Assert.Single(saved.Objects).Surfaces);
        var route = $"/api/v1/projects/{Project}/surfaces/{surface.Id}/captures/{Assert.Single(surface.Captures).Id}";
        using var preview = new HttpRequestMessage(HttpMethod.Get, route + "/display");
        preview.Headers.Add("X-Api-Key", Annotator);
        using var response = await client.SendAsync(preview);
        response.EnsureSuccessStatusCode();
        return (route, (await response.Content.ReadFromJsonAsync<CaptureDisplayDescriptor>())!, saved, source);
    }

    private static async Task<HttpResponseMessage> Attach(HttpClient client, string route, CaptureDisplayDescriptor preview,
        string filename, string xml, string? key = Annotator)
    {
        using var request = UploadRequest(route + "/upload-page?frameRef=" + Uri.EscapeDataString(preview.SourceFrameRef),
            Encoding.UTF8.GetBytes(xml), key);
        request.Headers.Add("X-Leviathan-Page-Name", Uri.EscapeDataString(filename));
        request.Headers.IfMatch.Add(new EntityTagHeaderValue('"' + preview.DerivativeId + '"'));
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage UploadRequest(string route, byte[] content, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = new ByteArrayContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        if (key is not null) request.Headers.Add("X-Api-Key", key);
        return request;
    }

    private sealed class Workspace : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", ":memory:");
            builder.UseSetting("LeviathanText:Auth:ProjectMembership", "true");
        }
    }
}
