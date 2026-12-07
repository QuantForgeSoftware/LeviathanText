using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeviathanText.Api.Tests;

public sealed partial class CaptureDisplayHttpTests
{
    private static byte[] ArchivePage(string file, int width = 40) => Encoding.UTF8.GetBytes($"""
        <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
          <Page imageFilename="{file}" imageWidth="{width}" imageHeight="24">
            <TextRegion id="common-region"><Coords points="0,0 40,0 40,24 0,24"/>
              <TextLine id="common-line"><Coords points="3,4 37,4 37,20 3,20"/><Baseline points="3,19 37,19"/>
                <TextEquiv><Unicode>ἀληθῶς</Unicode></TextEquiv>
              </TextLine>
            </TextRegion>
          </Page>
        </PcGts>
        """);

    private static byte[] MakeSourceZip(params (string Name, byte[] Bytes)[] entries)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in entries)
            {
                using var member = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
                member.Write(bytes);
            }
        }
        return output.ToArray();
    }

    private static byte[] NativeSourceZip(int secondWidth = 40) => MakeSourceZip(
        ("images/a.png", Bytes(false)), ("page/001.page.xml", ArchivePage("a.png")),
        ("images/b.jpg", Bytes(true)), ("page/002.page.xml", ArchivePage("b.jpg", secondWidth)));

    private static byte[] FlatSourceZip(string firstPageImage = "a.png", string firstMetsImage = "a.png") => MakeSourceZip(
        ("a.png", Bytes(false)), ("a.xml", ArchivePage(firstPageImage)), ("b.jpg", Bytes(true)), ("b.xml", ArchivePage("b.jpg")),
        ("METS.xml", Encoding.UTF8.GetBytes($"""
            <mets xmlns="http://www.loc.gov/METS/" xmlns:xlink="http://www.w3.org/1999/xlink">
              <fileSec><fileGrp USE="image"><file ID="image1"><FLocat xlink:href="{firstMetsImage}"/></file>
                <file ID="image2"><FLocat xlink:href="b.jpg"/></file></fileGrp>
                <fileGrp USE="export"><file ID="export1"><FLocat xlink:href="a.xml"/></file>
                <file ID="export2"><FLocat xlink:href="b.xml"/></file></fileGrp>
              </fileSec><structMap TYPE="physical"><div TYPE="document">
                <div TYPE="page"><fptr FILEID="image2"/><fptr FILEID="export2"/></div>
                <div TYPE="page"><fptr FILEID="image1"/><fptr FILEID="export1"/></div>
              </div></structMap>
            </mets>
            """)));

    private static HttpRequestMessage SourceZipRequest(EntityId projectId, byte[] archive, bool preview = true, string? expected = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{projectId}/upload-page-source-zip"
            + (preview ? "?preview=true" : "")) { Content = new ByteArrayContent(archive) };
        request.Content.Headers.ContentType = new("application/octet-stream");
        if (expected is not null) request.Headers.TryAddWithoutValidation("If-Match", '"' + expected + '"');
        return request;
    }

    private static string SourceZipHash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Source_zip_preview_and_atomic_import_preserve_order_bytes_associations_and_old_pages(bool stock)
    {
        using var factory = NewFactory(true, true); using var client = factory.CreateClient(); var initial = Seed(factory);
        using var scope = factory.Services.CreateScope(); var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var editor = store.CreateUser("generated archive editor", UserRole.Annotator, UserKeys.Hash(MemberKey));
        store.AddProjectMember(initial.Id, editor.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", MemberKey);
        byte[] archive = stock ? FlatSourceZip() : NativeSourceZip();
        string sha = SourceZipHash(archive);
        string[] expectedOrder = stock ? ["b.jpg", "a.png"] : ["a.png", "b.jpg"];
        string before = Snapshot(factory, initial.Id.ToString());

        using var inspect = SourceZipRequest(initial.Id, archive); using var preview = await client.SendAsync(inspect);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True(preview.Headers.CacheControl!.NoStore);
        using var previewJson = JsonDocument.Parse(await preview.Content.ReadAsByteArrayAsync());
        var blob = previewJson.RootElement;
        Assert.Equal(sha, blob.GetProperty("archiveSha256").GetString());
        Assert.Equal(stock ? "escriptorium-page" : "leviathan-page", blob.GetProperty("format").GetString());
        Assert.Equal(expectedOrder, blob.GetProperty("pages").EnumerateArray().Select(page => page.GetProperty("imageFilename").GetString()));
        Assert.All(blob.GetProperty("pages").EnumerateArray(), page => Assert.Equal(1, page.GetProperty("lineCount").GetInt32()));
        Assert.Equal(before, Snapshot(factory, initial.Id.ToString()));

        using var commit = SourceZipRequest(initial.Id, archive, preview: false, expected: sha);
        using var written = await client.SendAsync(commit);
        Assert.Equal(HttpStatusCode.OK, written.StatusCode);
        using var json = JsonDocument.Parse(await written.Content.ReadAsByteArrayAsync());
        string manifest = blob.GetProperty("manifestSha256").GetString()!;
        Assert.Equal(manifest, json.RootElement.GetProperty("manifestSha256").GetString());
        var project = store.LoadProject(initial.Id)!;
        Assert.Equal(initial.Version + 1, project.Version);
        Assert.Equal(3, project.Objects.Count);
        Assert.Equal(NativeJson.Save(initial), NativeJson.Save(project with { Version = initial.Version, Objects = [project.Objects[0]] }));
        var objects = project.Objects.Skip(1).ToArray();
        var sourceManifest = Assert.Single(objects[0].Attachments, item => item.Role == "page-source-archive-manifest");
        Assert.Equal(manifest, sourceManifest.Sha256);
        Assert.Equal(manifest, SourceZipHash(Encoding.UTF8.GetBytes(sourceManifest.Content)));
        Assert.Equal(stock ? 1 : 0, objects[0].Attachments.Count(item => item.Role == "original-page-archive-mets"));
        Assert.DoesNotContain(objects[1].Attachments, item => item.Role == "page-source-archive-manifest");
        Assert.Equal(2, objects.SelectMany(item => item.Surfaces).SelectMany(surface => surface.Lines).Select(line => line.Id).Distinct().Count());
        foreach (var (owner, image) in objects.Zip(expectedOrder))
        {
            var surface = Assert.Single(owner.Surfaces);
            var capture = Assert.Single(surface.Captures);
            Assert.Equal(capture.Id, capture.Frame.ImageRef);
            Assert.Equal(capture.Id, Assert.Single(surface.Lines).FrameRef);
            Assert.Equal(image, surface.ExternalRefs["upload:filename"]);
            var bytes = Bytes(image.EndsWith(".jpg", StringComparison.Ordinal));
            Assert.Equal(bytes, File.ReadAllBytes(capture.ImageLocation));
            Assert.Equal(SourceZipHash(bytes), capture.Frame.ImageChecksum.Digest);
            var original = Assert.Single(owner.Attachments, item => item.Role == "original-page-markup");
            Assert.Equal(ArchivePage(image), Encoding.UTF8.GetBytes(original.Content));
            Assert.Equal("ἀληθῶς", Assert.Single(surface.Revisions).Text);
            Assert.Equal(Assert.Single(surface.Revisions).Id, Assert.Single(surface.Lines).DiplomaticRevisionId);
        }

        using var retry = SourceZipRequest(initial.Id, archive, preview: false, expected: sha);
        using var reused = await client.SendAsync(retry);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        using var reuseJson = JsonDocument.Parse(await reused.Content.ReadAsByteArrayAsync());
        Assert.True(reuseJson.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(json.RootElement.GetProperty("pages").ToString(), reuseJson.RootElement.GetProperty("pages").ToString());
        Assert.Equal(NativeJson.Save(project), Snapshot(factory, initial.Id.ToString()));
    }

    [Theory]
    [InlineData("second-page-size", "imageWidth")]
    [InlineData("missing-image", "missing")]
    [InlineData("duplicate-case", "unambiguous")]
    [InlineData("traversal", "ZIP")]
    [InlineData("mets-mismatch", "different images")]
    [InlineData("mets-remote", "different images")]
    [InlineData("corrupt", "checksum mismatch")]
    [InlineData("many-entries", "12 PAGE")]
    public async Task Source_zip_refuses_bad_pairs_without_publishing_even_the_valid_first_page(string mode, string message)
    {
        using var factory = NewFactory(); using var client = factory.CreateClient(); var initial = Seed(factory);
        byte[] a = Bytes(false), b = Bytes(true);
        byte[] input = mode switch
        {
            "second-page-size" => NativeSourceZip(secondWidth: 39),
            "missing-image" => MakeSourceZip(("images/a.png", a), ("page/001.page.xml", ArchivePage("missing.png"))),
            "duplicate-case" => MakeSourceZip(("images/a.png", a), ("images/A.png", a)),
            "traversal" => MakeSourceZip(("images/../a.png", a), ("page/001.page.xml", ArchivePage("a.png"))),
            "mets-mismatch" => FlatSourceZip(firstPageImage: "b.jpg"),
            "mets-remote" => FlatSourceZip(firstMetsImage: "https://example.invalid/a.png"),
            "corrupt" => NativeSourceZip(),
            "many-entries" => MakeSourceZip(Enumerable.Range(1, 26).Select(i => ($"file-{i}", a)).ToArray()),
            _ => throw new NotSupportedException(),
        };
        if (mode == "corrupt")
        {
            int actual = input.AsSpan().IndexOf(b);
            Assert.True(actual >= 0);
            input[actual + 16] ^= 32;
        }
        string before = Snapshot(factory, initial.Id.ToString());
        using var request = SourceZipRequest(initial.Id, input, preview: false, expected: SourceZipHash(input));
        using var denied = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, denied.StatusCode);
        Assert.Contains(message, await denied.Content.ReadAsStringAsync());
        Assert.Equal(before, Snapshot(factory, initial.Id.ToString()));
        Assert.Empty(Directory.GetDirectories(_root, "page-archive-*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Source_zip_requires_write_access_before_interpreting_payload_and_exact_preview_on_confirm()
    {
        using var factory = NewFactory(true, true); using var client = factory.CreateClient(); var initial = Seed(factory);
        using var scope = factory.Services.CreateScope(); var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var reader = store.CreateUser("generated reader", UserRole.Reader, UserKeys.Hash(MemberKey));
        store.AddProjectMember(initial.Id, reader.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", MemberKey);
        using (var request = SourceZipRequest(initial.Id, [3, 1, 2]))
        using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Api-Key"); client.DefaultRequestHeaders.Add("X-Api-Key", AdminKey);
        byte[] archive = NativeSourceZip();
        using (var request = SourceZipRequest(initial.Id, archive, preview: false))
        using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using (var request = SourceZipRequest(initial.Id, archive, preview: false, expected: new string('0', 64)))
        using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.PreconditionFailed, response.StatusCode);
        Assert.Equal(initial.Version, store.LoadProject(initial.Id)!.Version);
    }

    [Fact]
    public async Task Simultaneous_source_zip_imports_commit_once_and_refuse_retry_if_a_saved_source_changes()
    {
        using var factory = NewFactory(); using var client = factory.CreateClient(); var initial = Seed(factory);
        byte[] archive = NativeSourceZip(); string sha = SourceZipHash(archive);
        using var first = SourceZipRequest(initial.Id, archive, preview: false, expected: sha);
        using var next = SourceZipRequest(initial.Id, archive, preview: false, expected: sha);
        var written = await Task.WhenAll(client.SendAsync(first), client.SendAsync(next));
        var uses = new List<bool>();
        foreach (var response in written)
        {
            using var reply = response;
            Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
            using var json = JsonDocument.Parse(await reply.Content.ReadAsByteArrayAsync());
            uses.Add(json.RootElement.GetProperty("reused").GetBoolean());
        }
        Assert.Equal([false, true], uses.Order());
        using var scope = factory.Services.CreateScope(); var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var project = store.LoadProject(initial.Id)!;
        Assert.Equal(initial.Version + 1, project.Version);
        Assert.Single(Directory.GetDirectories(_root, "page-archive-*", SearchOption.AllDirectories));
        File.WriteAllBytes(project.Objects[2].Surfaces[0].Captures[0].ImageLocation, [7, 8]);
        using var retry = SourceZipRequest(initial.Id, archive, preview: false, expected: sha);
        using var refused = await client.SendAsync(retry);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(NativeJson.Save(project), Snapshot(factory, initial.Id.ToString()));
        Assert.Single(Directory.GetDirectories(_root, "page-archive-*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Source_zip_staged_images_are_removed_if_membership_is_revoked_during_image_admission()
    {
        var gate = new Gate();
        using var parent = NewFactory(true, true);
        using var factory = parent.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICaptureDisplayService>();
            services.AddSingleton<ICaptureDisplayService>(new HeldArchiveImageAdmission(gate));
        }));
        using var client = factory.CreateClient(); using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var initial = new ProjectService(store).Create("generated archive control");
        var editor = store.CreateUser("generated archive editor", UserRole.Annotator, UserKeys.Hash(MemberKey));
        store.AddProjectMember(initial.Id, editor.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", MemberKey);
        var before = NativeJson.Save(store.LoadProject(initial.Id)!);
        byte[] archive = NativeSourceZip();
        using var request = SourceZipRequest(initial.Id, archive, preview: false, expected: SourceZipHash(archive));
        var pending = client.SendAsync(request);
        try
        {
            await gate.Rendered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Single(Directory.GetDirectories(_root, "page-archive-*", SearchOption.AllDirectories));
            store.RemoveProjectMember(initial.Id, editor.Id);
            gate.Resume.TrySetResult();
            using var denied = await pending.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.Equal(before, NativeJson.Save(store.LoadProject(initial.Id)!));
            Assert.Empty(Directory.GetDirectories(_root, "page-archive-*", SearchOption.AllDirectories));
        }
        finally { gate.Resume.TrySetResult(); }
    }

    private sealed class HeldArchiveImageAdmission(Gate gate) : ICaptureDisplayService, IDisposable
    {
        private readonly CaptureDisplayService capture = new();

        public async Task<(Checksum Checksum, string Extension)> ValidateUploadAsync(string path, CancellationToken cancellationToken)
        {
            var verified = await capture.ValidateUploadAsync(path, cancellationToken);
            gate.Rendered.TrySetResult();
            await gate.Resume.Task.WaitAsync(cancellationToken);
            return verified;
        }

        public Task<CaptureDisplayResult> RenderAsync(NativeProject project, EntityId surface, EntityId image, CancellationToken token = default) =>
            capture.RenderAsync(project, surface, image, token);

        public Task<CaptureDisplayResult> RenderThumbnailAsync(NativeProject project, EntityId surface, EntityId image, CancellationToken token = default) =>
            capture.RenderThumbnailAsync(project, surface, image, token);

        public void Dispose() => capture.Dispose();
    }
}
