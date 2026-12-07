using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class ImageUploadHttpTests
{
    private const string EditorKey = "generated-image-upload-editor";
    private const string ReaderKey = "generated-image-upload-reader";
    private static readonly EntityId Project = new(EntityKind.Collection, "upload");
    private static readonly EntityId Other = new(EntityKind.Collection, "private");

    [Fact]
    public async Task Project_editor_uploads_exact_bytes_and_duplicate_requests_share_a_capture()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        using var pixels = new SKBitmap(91, 60);
        pixels.Erase(SKColors.AntiqueWhite);
        using var png = pixels.Encode(SKEncodedImageFormat.Png, 100);
        byte[] source = png.ToArray();
        const string filename = "ἄν + 24 & 25.png";

        await AssertRejected(client, Project, filename, source, HttpStatusCode.Unauthorized, key: null);
        await AssertRejected(client, Other, filename, source, HttpStatusCode.Forbidden);
        await AssertRejected(client, Project, filename, source, HttpStatusCode.Forbidden, key: ReaderKey);
        await AssertRejected(client, Project, "../" + filename, source, HttpStatusCode.BadRequest);
        await AssertRejected(client, Project, "C:\\fakepath\\" + filename, source, HttpStatusCode.BadRequest);
        await AssertRejected(client, Project, filename, source, HttpStatusCode.UnsupportedMediaType, contentType: "application/json");
        await AssertRejected(client, Project, filename, "not an image"u8.ToArray(), HttpStatusCode.UnprocessableEntity);
        await AssertRejected(client, Project, filename, source[..16], HttpStatusCode.UnprocessableEntity);
        Assert.Empty(store.LoadProject(Project)!.Objects);
        Assert.Empty(Directory.GetFiles(factory.UploadDirectory));

        var receipts = await Task.WhenAll(Upload(client, filename, source), Upload(client, filename, source));
        Assert.Equal(receipts[0].GetProperty("surfaceId").GetString(), receipts[1].GetProperty("surfaceId").GetString());
        Assert.Single(receipts, receipt => !receipt.GetProperty("reused").GetBoolean());
        string stored = Assert.Single(Directory.GetFiles(factory.UploadDirectory));
        Assert.Equal(".png", Path.GetExtension(stored));
        Assert.Equal(source, await File.ReadAllBytesAsync(stored));

        var obj = Assert.Single(store.LoadProject(Project)!.Objects);
        var surface = Assert.Single(obj.Surfaces);
        Assert.Equal(filename, surface.ExternalRefs[InterchangeService.UploadFilenameRef]);
        Assert.Equal("codex-page", surface.Kind);
        Assert.Empty(surface.Lines);
        Assert.Empty(surface.Regions);
        var capture = Assert.Single(surface.Captures);
        Assert.Equal(stored, capture.ImageLocation);
        Assert.Equal((91, 60), (capture.WidthPx, capture.HeightPx));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(source)), capture.Frame.ImageChecksum.Digest);
        Assert.Equal(capture.Id, capture.Frame.ImageRef);
        using var display = new HttpRequestMessage(HttpMethod.Get,
            $"/api/v1/projects/{Project}/surfaces/{surface.Id}/captures/{capture.Id}/display?includeImage=true");
        display.Headers.Add("X-Api-Key", ReaderKey);
        using var preview = await client.SendAsync(display);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        using var normalized = SKBitmap.Decode(await preview.Content.ReadAsByteArrayAsync());
        Assert.Equal((91, 60), (normalized.Width, normalized.Height));
        Assert.Equal(SKColors.AntiqueWhite, normalized.GetPixel(0, 0));
        Assert.Empty(store.LoadProject(Other)!.Objects);

        File.Delete(stored);
        using var absent = Request(Project, filename, source, EditorKey, "application/octet-stream");
        using var refused = await client.SendAsync(absent);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("saved_capture_unavailable", await refused.Content.ReadAsStringAsync());
        Assert.Equal(surface.Id, Assert.Single(Assert.Single(store.LoadProject(Project)!.Objects).Surfaces).Id);
        Assert.Empty(Directory.EnumerateFileSystemEntries(factory.UploadDirectory));
    }

    [Fact]
    public async Task Image_upload_refuses_undisplayable_sources_without_publishing_a_page()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);

        using var tiffImage = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(4, 2);
        using var tiff = new MemoryStream();
        tiffImage.Save(tiff, new SixLabors.ImageSharp.Formats.Tiff.TiffEncoder());
        await AssertRejected(client, Project, "fake.png", tiff.ToArray(), HttpStatusCode.UnprocessableEntity);
        using var wide = new SKBitmap(CaptureDisplayService.MaxSourceDimension + 1, 1);
        wide.Erase(SKColors.White);
        using var widePng = wide.Encode(SKEncodedImageFormat.Png, 100);
        await AssertRejected(client, Project, "wide.png", widePng.ToArray(), HttpStatusCode.UnprocessableEntity);

        Assert.Empty(store.LoadProject(Project)!.Objects);
        Assert.Empty(Directory.GetFiles(factory.UploadDirectory));
    }

    [Fact]
    public async Task Selected_layout_jobs_pin_the_current_source_and_reject_unknown_pages()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        using var pixels = new SKBitmap(91, 60);
        using var png = pixels.Encode(SKEncodedImageFormat.Png, 100);
        var receipt = await Upload(client, "queued.png", png.ToArray());
        var otherReceipt = await Upload(client, "other.png", png.ToArray());
        var surfaceId = receipt.GetProperty("surfaceId").GetString()!;
        var unselected = otherReceipt.GetProperty("surfaceId").GetString()!;
        var captureId = receipt.GetProperty("captureId").GetString();
        client.DefaultRequestHeaders.Add("X-Api-Key", EditorKey);

        using var invalid = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "layout.project", ownerId = "ignored", projectId = Project.ToString(), surfaceIds = new[] { surfaceId, "surf-missing" },
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Empty(store.LoadJobs());

        using var success = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "layout.project", ownerId = "ignored", projectId = Project.ToString(), surfaceIds = new[] { surfaceId },
            idempotencyKey = "selected-layout-test",
        });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        var queued = Assert.Single(store.LoadJobs());
        Assert.Equal(Project, queued.BoundProjectId);
        Assert.Equal(2, queued.Inputs.Count);
        Assert.Equal(Project, queued.Inputs[0].Entity);
        Assert.Equal(surfaceId, queued.Inputs[1].Entity.ToString());
        var capture = store.LoadProject(Project)!.Objects.SelectMany(item => item.Surfaces)
            .Single(surface => surface.Id.ToString() == surfaceId).Captures[0];
        Assert.Equal(captureId, capture.Id.ToString());
        Assert.Equal(ProjectPageJobSelection.LayoutFrameDigest(capture), queued.Inputs[1].Artifact.Digest);

        using var mismatched = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "layout.project", ownerId = "ignored", projectId = Project.ToString(), surfaceIds = new[] { unselected },
            idempotencyKey = "selected-layout-test",
        });
        Assert.Equal(HttpStatusCode.Conflict, mismatched.StatusCode);
        Assert.Equal(queued.Id, Assert.Single(store.LoadJobs()).Id);
    }

    [Fact]
    public async Task Pdf_upload_retains_one_original_and_all_ordered_pages_without_text()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);
        string filename = "Φύλλο 01 & 02.pdf";
        byte[] source = PdfBytes(2);

        async Task<HttpResponseMessage> Send(byte[] content, string? key = EditorKey,
            EntityId? project = null, string? name = null)
        {
            using var request = Request(project ?? Project, name ?? filename, content, key, "application/octet-stream", pdf: true);
            return await client.SendAsync(request);
        }

        using (var anonymous = await Send(source, null))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using (var reader = await Send(source, ReaderKey))
            Assert.Equal(HttpStatusCode.Forbidden, reader.StatusCode);
        using (var outside = await Send(source, project: Other))
            Assert.Equal(HttpStatusCode.Forbidden, outside.StatusCode);
        using (var path = await Send(source, name: "../" + filename))
            Assert.Equal(HttpStatusCode.BadRequest, path.StatusCode);
        using (var malformed = await Send(source[..16]))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, malformed.StatusCode);
        using (var manyPages = await Send(PdfBytes(51)))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, manyPages.StatusCode);
            Assert.Contains("50 pages", await manyPages.Content.ReadAsStringAsync());
        }
        Assert.Empty(store.LoadProject(Project)!.Objects);
        Assert.Empty(Directory.EnumerateFileSystemEntries(factory.UploadDirectory));

        var replies = await Task.WhenAll(Send(source), Send(source));
        var receipts = new List<JsonElement>();
        foreach (var reply in replies)
        {
            using (reply)
            {
                reply.EnsureSuccessStatusCode();
                receipts.Add(await reply.Content.ReadFromJsonAsync<JsonElement>());
            }
        }
        Assert.Single(receipts, receipt => !receipt.GetProperty("reused").GetBoolean());
        Assert.Equal(receipts[0].GetProperty("objectId").GetString(), receipts[1].GetProperty("objectId").GetString());
        Assert.Equal(receipts[0].GetProperty("pages").GetRawText(), receipts[1].GetProperty("pages").GetRawText());
        var obj = Assert.Single(store.LoadProject(Project)!.Objects);
        Assert.Equal(filename, obj.Metadata[InterchangeService.PdfUploadFilename]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(source)), obj.Metadata[InterchangeService.PdfUploadSourceChecksum]);
        Assert.Equal(new[] { "1", "2" }, obj.Surfaces.Select(surface => surface.ExternalRefs["pdf:page"]));
        var published = Assert.Single(Directory.EnumerateFileSystemEntries(factory.UploadDirectory));
        Assert.Equal(source, await File.ReadAllBytesAsync(Path.Combine(published, "source.pdf")));
        Assert.Equal(2, Directory.GetFiles(published, "*.png").Length);
        for (int i = 0; i < obj.Surfaces.Count; i++)
        {
            var surface = obj.Surfaces[i];
            var capture = Assert.Single(surface.Captures);
            var receipt = receipts[0].GetProperty("pages")[i];
            Assert.Equal(surface.Id.ToString(), receipt.GetProperty("surfaceId").GetString());
            Assert.Equal(capture.Id.ToString(), receipt.GetProperty("captureId").GetString());
            Assert.Equal("codex-page", surface.Kind);
            Assert.Empty(surface.Regions);
            Assert.Empty(surface.Lines);
            Assert.Empty(surface.Revisions);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(capture.ImageLocation!))),
                capture.Frame.ImageChecksum.Digest);
        }
        Assert.Empty(store.LoadProject(Other)!.Objects);
        File.Delete(obj.Surfaces[1].Captures[0].ImageLocation!);
        using var incomplete = await Send(source);
        Assert.Equal(HttpStatusCode.Conflict, incomplete.StatusCode);
        Assert.Contains("saved_capture_unavailable", await incomplete.Content.ReadAsStringAsync());
        Assert.Equal(obj.Id, Assert.Single(store.LoadProject(Project)!.Objects).Id);
        Assert.Equal(published, Assert.Single(Directory.EnumerateFileSystemEntries(factory.UploadDirectory)));
    }

    [Fact]
    public async Task Browser_pdf_uploads_register_distinct_page_names_for_a_combined_page_layout_archive()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        Seed(store);

        byte[] first = PdfBytes(1);
        byte[] second = PdfBytes(1, xOffset: 3);
        var firstReceipt = await Send("Alpha.pdf", first);
        var secondReceipt = await Send("Beta.pdf", second);
        var copyReceipt = await Send("Alpha copy.pdf", first);
        var retry = await Send("Alpha.pdf", first);
        Assert.All(new[] { firstReceipt, secondReceipt, copyReceipt }, result => Assert.False(result.GetProperty("reused").GetBoolean()));
        Assert.True(retry.GetProperty("reused").GetBoolean());
        Assert.Equal(firstReceipt.GetProperty("objectId").GetString(), retry.GetProperty("objectId").GetString());
        Assert.Equal(firstReceipt.GetProperty("pages").GetRawText(), retry.GetProperty("pages").GetRawText());

        var imported = store.LoadProject(Project)!;
        Assert.Equal(3, imported.Objects.Count);
        var pages = imported.Objects.Select(item => Assert.Single(item.Surfaces)).ToArray();
        var names = pages.Select(page => Path.GetFileName(Assert.Single(page.Captures).ImageLocation)!).ToArray();
        Assert.Equal(3, names.ToHashSet(StringComparer.OrdinalIgnoreCase).Count);
        for (int index = 0; index < pages.Length; index++)
        {
            var capture = Assert.Single(pages[index].Captures);
            byte[] source = index == 1 ? second : first;
            Assert.Equal(source, await File.ReadAllBytesAsync(Path.Combine(Path.GetDirectoryName(capture.ImageLocation!)!, "source.pdf")));
            Assert.StartsWith("pdf-" + Convert.ToHexStringLower(SHA256.HashData(source)), names[index]);
            Assert.EndsWith("-page-0001.png", names[index]);
        }

        var positioned = imported.Objects.Select((item, index) =>
        {
            var page = pages[index];
            var frame = page.Captures[0].Frame.ImageRef;
            var region = new NativeRegion
            {
                Id = new(EntityKind.Region, $"pdf-layout-{index}"), FrameRef = frame, LayoutSource = LayoutSource.Manual,
                Polygon = [new(1, 1), new(100, 1), new(100, 80), new(1, 80)],
            };
            var line = new NativeLine
            {
                Id = new(EntityKind.Line, $"pdf-layout-{index}"), FrameRef = frame, RegionId = region.Id,
                Polygon = [new(2, 4), new(95, 4), new(95, 12), new(2, 12)], Baseline = [new(2, 10), new(95, 10)],
            };
            return item with { Surfaces = [page with { Regions = [region], Lines = [line] }] };
        }).ToArray();
        long version = store.SaveProject(imported with { Objects = positioned });
        string[] targets = pages.Select(page => $"target={page.Id}~{page.Captures[0].Id}~{page.Captures[0].Frame.ImageRef}").ToArray();
        foreach (int index in Enumerable.Range(0, targets.Length))
            Assert.Equal(new[] { names[index] }, await Export([targets[index]]));
        Assert.Equal(names, await Export(targets));

        async Task<JsonElement> Send(string filename, byte[] bytes)
        {
            using var request = Request(Project, filename, bytes, EditorKey, "application/octet-stream", pdf: true);
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        async Task<string[]> Export(string[] selectedTargets)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"/api/v1/projects/{Project}/page-layout.zip?version={version}&{string.Join('&', selectedTargets)}");
            request.Headers.Add("X-Api-Key", ReaderKey);
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var archive = new ZipArchive(await response.Content.ReadAsStreamAsync());
            return archive.Entries.Select(entry =>
            {
                using var stream = entry.Open();
                var document = XDocument.Load(stream);
                return document.Descendants().Single(element => element.Name.LocalName == "Page").Attribute("imageFilename")!.Value;
            }).ToArray();
        }
    }

    private static byte[] PdfBytes(int pageCount, int xOffset = 0)
    {
        using var buffer = new MemoryStream();
        using var output = SKDocument.CreatePdf(buffer);
        using var paint = new SKPaint { Color = SKColors.Black, StrokeWidth = 2 };
        for (int i = 0; i < pageCount; i++)
        {
            using var page = output.BeginPage(120, 100 + i);
            page.Clear(SKColors.White);
            page.DrawLine(5 + i + xOffset, 5, 100, 50, paint);
            output.EndPage();
        }
        output.Close();
        return buffer.ToArray();
    }

    private static async Task<JsonElement> Upload(HttpClient client, string name, byte[] bytes)
    {
        using var request = Request(Project, name, bytes, EditorKey, "application/octet-stream");
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        return body.RootElement.Clone();
    }

    private static async Task AssertRejected(HttpClient client, EntityId project, string name, byte[] bytes,
        HttpStatusCode status, string? key = EditorKey, string contentType = "application/octet-stream")
    {
        using var request = Request(project, name, bytes, key, contentType);
        using var response = await client.SendAsync(request);
        Assert.Equal(status, response.StatusCode);
    }

    private static HttpRequestMessage Request(EntityId project, string name, byte[] bytes, string? key, string contentType,
        bool pdf = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{project}/upload-{(pdf ? "pdf" : "image")}")
        {
            Content = new ByteArrayContent(bytes),
        };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        request.Headers.Add(pdf ? "X-Leviathan-Pdf-Name" : "X-Leviathan-Image-Name", Uri.EscapeDataString(name));
        if (key is not null) request.Headers.Add("X-Api-Key", key);
        return request;
    }

    private static void Seed(LocalStore store)
    {
        foreach (var projectId in new[] { Project, Other })
            store.SaveProject(new NativeProject { Id = projectId, Name = "Generated upload test", Objects = [] });
        var editor = store.CreateUser("Generated editor", UserRole.Annotator, UserKeys.Hash(EditorKey));
        var reader = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(Project, editor.Id);
        store.AddProjectMember(Project, reader.Id);
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string _root = Directory.CreateTempSubdirectory("lt-upload-test-").FullName;
        public string UploadDirectory => Path.Combine(_root, "workspace.db.captures");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(_root, "workspace.db"));
            builder.UseSetting("LeviathanText:Auth:ProjectMembership", "true");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
    }
}
