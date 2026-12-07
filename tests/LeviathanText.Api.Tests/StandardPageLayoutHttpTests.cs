using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace LeviathanText.Api.Tests;

public sealed class StandardPageLayoutHttpTests
{
    private const string AdminKey = "generated-page-layout-admin";
    private const string ReaderKey = "generated-page-layout-reader";
    private static readonly XNamespace Page = "http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15";

    [Fact]
    public async Task Reader_can_export_exact_current_layout_and_diplomatic_text_without_exposing_other_layers()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (project, surface) = Fixture("owned");
        var (other, privateSurface) = Fixture("private");
        store.SaveProject(project);
        store.SaveProject(other);
        var reader = store.CreateUser("Generated reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(project.Id, reader.Id);
        string before = ContractJson.ToJson(store.LoadProject(project.Id)!);
        string privateBefore = ContractJson.ToJson(store.LoadProject(other.Id)!);
        var primary = surface.Captures[0];
        const string registeredName = "ἄν + 24 & 25.png";
        string route = Route(project.Id, surface.Id, primary.Id, primary.Frame.ImageRef, registeredName);

        async Task<string> Get(string target, HttpStatusCode status, string? key = ReaderKey)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            if (key is not null) request.Headers.Add("X-Api-Key", key);
            using var response = await client.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
            if (status == HttpStatusCode.OK)
            {
                Assert.Equal("application/xml", response.Content.Headers.ContentType!.MediaType);
                Assert.True(response.Headers.CacheControl!.NoStore);
            }
            return await response.Content.ReadAsStringAsync();
        }

        await Get(route, HttpStatusCode.Unauthorized, key: null);
        await Get(Route(other.Id, privateSurface.Id, privateSurface.Captures[0].Id,
            privateSurface.Captures[0].Frame.ImageRef, registeredName), HttpStatusCode.Forbidden);
        await Get(Route(project.Id, privateSurface.Id, primary.Id, primary.Frame.ImageRef, registeredName), HttpStatusCode.NotFound);
        await Get(Route(project.Id, surface.Id, surface.Captures[1].Id,
            surface.Captures[1].Frame.ImageRef, registeredName), HttpStatusCode.UnprocessableEntity);
        await Get(Route(project.Id, surface.Id, primary.Id, new(EntityKind.Capture, "stale"), registeredName),
            HttpStatusCode.UnprocessableEntity);
        await Get(Route(project.Id, surface.Id, primary.Id, primary.Frame.ImageRef, "../plate.png"), HttpStatusCode.BadRequest);
        await Get(Route(project.Id, surface.Id, primary.Id, primary.Frame.ImageRef, new string('x', 256)), HttpStatusCode.BadRequest);

        string xml = await Get(route, HttpStatusCode.OK);
        var page = XDocument.Parse(xml).Root!.Element(Page + "Page")!;
        Assert.Equal(registeredName, (string?)page.Attribute("imageFilename"));
        Assert.Equal("80", (string?)page.Attribute("imageWidth"));
        Assert.Equal("60", (string?)page.Attribute("imageHeight"));
        Assert.Equal("2,6 5,6", (string?)page.Descendants(Page + "Baseline").Single().Attribute("points"));
        Assert.Equal("ἄν,", page.Descendants(Page + "Unicode").Single().Value);
        Assert.Equal(before, ContractJson.ToJson(store.LoadProject(project.Id)!));
        Assert.Equal(privateBefore, ContractJson.ToJson(store.LoadProject(other.Id)!));
    }

    [Fact]
    public async Task Collection_page_list_retains_source_ids_without_returning_transcriptions_or_geometry()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (project, surface) = Fixture("collection-page-list");
        var owner = project.Objects[0];
        surface = surface with { ExternalRefs = new Dictionary<string, string>
            { [InterchangeService.UploadFilenameRef] = "σελίς.jpg", ["pdf:page"] = "2", ["private:collection"] = "source-note" } };
        owner = owner with { Surfaces = [surface], Metadata = new Dictionary<string, string>
            { ["pdf:browserFilename"] = "paired.pdf", ["private:owner"] = "owner-note" } };
        project = project with { Objects = [owner] };
        long version = store.SaveProject(project);
        var (privateProject, _) = Fixture("private-page-list");
        store.SaveProject(privateProject);
        var reader = store.CreateUser("Page list reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(project.Id, reader.Id);

        async Task<HttpResponseMessage> Read(EntityId id, bool compact, bool authenticate = true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{id}");
            if (compact) request.Headers.Add("X-Leviathan-Project-View", "pages");
            if (authenticate) request.Headers.Add("X-Api-Key", ReaderKey);
            return await client.SendAsync(request);
        }

        using var anonymous = await Read(project.Id, compact: true, authenticate: false);
        using var foreign = await Read(privateProject.Id, compact: true);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        using var compact = await Read(project.Id, compact: true);
        Assert.Equal(HttpStatusCode.OK, compact.StatusCode);
        Assert.True(compact.Headers.CacheControl?.NoStore);
        Assert.Contains("X-Leviathan-Project-View", compact.Headers.Vary);
        using var pageList = JsonDocument.Parse(await compact.Content.ReadAsStreamAsync());
        Assert.Equal(version, pageList.RootElement.GetProperty("version").GetInt64());
        var listedOwner = Assert.Single(pageList.RootElement.GetProperty("objects").EnumerateArray());
        var listedPage = Assert.Single(listedOwner.GetProperty("surfaces").EnumerateArray());
        var listedLine = Assert.Single(listedPage.GetProperty("lines").EnumerateArray());
        Assert.Equal("paired.pdf", listedOwner.GetProperty("metadata").GetProperty("pdf:browserFilename").GetString());
        Assert.Equal("σελίς.jpg", listedPage.GetProperty("externalRefs").GetProperty(InterchangeService.UploadFilenameRef).GetString());
        Assert.Equal("2", listedPage.GetProperty("externalRefs").GetProperty("pdf:page").GetString());
        Assert.Equal(surface.Lines[0].Id.ToString(), listedLine.GetProperty("id").GetString());
        Assert.False(listedLine.TryGetProperty("polygon", out _));
        Assert.False(listedPage.TryGetProperty("revisions", out _));
        Assert.Equal(surface.Captures.Select(capture => capture.Frame.ImageRef.ToString()),
            listedPage.GetProperty("captures").EnumerateArray().Select(capture => capture.GetProperty("frame").GetProperty("imageRef").GetString()));
        Assert.Equal(surface.Captures[0].Frame.ImageChecksum.Digest, listedPage.GetProperty("captures")[0]
            .GetProperty("frame").GetProperty("imageChecksum").GetProperty("digest").GetString());

        using var original = await Read(project.Id, compact: false);
        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        Assert.Contains("X-Leviathan-Project-View", original.Headers.Vary);
        using var full = JsonDocument.Parse(await original.Content.ReadAsStreamAsync());
        var allData = full.RootElement.GetProperty("objects")[0].GetProperty("surfaces")[0];
        Assert.Equal(3, allData.GetProperty("revisions").GetArrayLength());
        Assert.Equal(4, allData.GetProperty("lines")[0].GetProperty("polygon").GetArrayLength());
    }

    [Fact]
    public async Task Geometry_surface_view_is_read_only_and_returns_only_the_requested_native_surface()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (project, first) = Fixture("geometry-first");
        var (other, second) = Fixture("geometry-second");
        var (_, sibling) = Fixture("geometry-sibling");
        string attachment = new('a', 64);
        var ownerWithSibling = project.Objects[0] with
        {
            Surfaces = [first, sibling],
            Metadata = new Dictionary<string, string> { ["page:sourceSha256"] = attachment, ["internal"] = "omitted" },
        };
        project = project with { Objects = [ownerWithSibling, other.Objects[0]] };
        long version = store.SaveProject(project);
        string before = ContractJson.ToJson(store.LoadProject(project.Id)!);
        var reader = store.CreateUser("Geometry view reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(project.Id, reader.Id);

        async Task<HttpResponseMessage> Read(string header)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{project.Id}");
            request.Headers.Add("X-Api-Key", ReaderKey);
            request.Headers.Add("X-Leviathan-Project-View", header);
            return await client.SendAsync(request);
        }

        foreach (var selected in new[] { first, second })
        {
            using var exact = await Read($"surface={selected.Id}");
            Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
            Assert.True(exact.Headers.CacheControl?.NoStore);
            using var view = JsonDocument.Parse(await exact.Content.ReadAsStreamAsync());
            Assert.Equal(version, view.RootElement.GetProperty("version").GetInt64());
            var owner = Assert.Single(view.RootElement.GetProperty("objects").EnumerateArray());
            Assert.Equal(selected.Id == first.Id ? 2 : 1, owner.GetProperty("surfaceCount").GetInt32());
            var metadata = owner.GetProperty("metadata");
            Assert.False(metadata.TryGetProperty("internal", out _));
            if (selected.Id == first.Id) Assert.Equal(attachment, metadata.GetProperty("page:sourceSha256").GetString());
            else Assert.False(metadata.TryGetProperty("page:sourceSha256", out _));
            var native = Assert.Single(owner.GetProperty("surfaces").EnumerateArray());
            Assert.Equal(ContractJson.ToJson(selected), ContractJson.ToJson(ContractJson.FromJson<NativeSurface>(native.GetRawText())!));
        }
        using var missing = await Read("surface=surf-unknown");
        using var wrongKind = await Read("surface=ln-unknown");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrongKind.StatusCode);
        Assert.Equal(before, ContractJson.ToJson(store.LoadProject(project.Id)!));

        var duplicate = second with { Lines = [second.Lines[0] with { Id = first.Lines[0].Id }] };
        store.SaveProject(project with
        {
            Version = version,
            Objects = [ownerWithSibling, other.Objects[0] with { Surfaces = [duplicate] }],
        });
        using var ambiguous = await Read($"surface={first.Id}");
        Assert.Equal(HttpStatusCode.Conflict, ambiguous.StatusCode);
        Assert.True(ambiguous.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Registered_page_name_is_suggested_and_rechecked_when_a_reader_downloads()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (project, surface) = Fixture("registered");
        const string filename = "Ἀρχή + 24.png";
        var original = surface.Captures[0];
        var raw = original with { Frame = original.Frame with { ImageRef = original.Id } };
        var assigned = surface with
        {
            ExternalRefs = new Dictionary<string, string> { [InterchangeService.UploadFilenameRef] = filename },
            Captures = [raw, surface.Captures[1]],
            Lines = surface.Lines.Select(line => line with { FrameRef = raw.Id }).ToArray(),
            Regions = surface.Regions.Select(region => region with { FrameRef = raw.Id }).ToArray(),
        };
        var owner = project.Objects[0] with { Surfaces = [assigned] };
        project = project with { Objects = [owner] };
        long version = store.SaveProject(project);
        var reader = store.CreateUser("Generated registered PAGE reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(project.Id, reader.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", ReaderKey);
        string export = Route(project.Id, surface.Id, raw.Id, raw.Id, filename) + "&requireRegisteredName=true";

        Assert.Equal(filename, await SuggestedFilename());
        using var exact = await client.GetAsync(export);
        exact.EnsureSuccessStatusCode();
        var page = XDocument.Parse(await exact.Content.ReadAsStringAsync()).Descendants(Page + "Page").Single();
        Assert.Equal(filename, (string?)page.Attribute("imageFilename"));
        Assert.Equal(version, store.LoadProject(project.Id)!.Version);

        var (other, sibling) = Fixture("registered-collision");
        var ambiguousName = sibling with
        {
            ExternalRefs = new Dictionary<string, string>
                { [InterchangeService.UploadFilenameRef] = filename.Normalize().ToLowerInvariant() },
        };
        store.SaveProject(project with { Version = version, Objects = [owner, other.Objects[0] with { Surfaces = [ambiguousName] }] });
        Assert.Null(await SuggestedFilename());
        using var stale = await client.GetAsync(export);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var alternate = await client.GetAsync(Route(project.Id, surface.Id, raw.Id, raw.Id, "receiver.png"));
        alternate.EnsureSuccessStatusCode();
        var renamed = XDocument.Parse(await alternate.Content.ReadAsStringAsync()).Descendants(Page + "Page").Single();
        Assert.Equal("receiver.png", (string?)renamed.Attribute("imageFilename"));

        async Task<string?> SuggestedFilename()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{project.Id}");
            request.Headers.Add("X-Leviathan-Project-View", $"surface={surface.Id}");
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
            return json.RootElement.GetProperty("registeredPageLayoutFilename").GetString();
        }
    }

    [Fact]
    public async Task Machine_mode_is_explicit_and_refuses_an_unknown_model_or_changed_original_geometry()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var projects = scope.ServiceProvider.GetRequiredService<ProjectService>();
        var project = projects.Create("Generated machine handoff fixture");
        var markup = Path.Combine(factory.Root, "source.xml");
        File.WriteAllText(markup, $$"""
            <PcGts xmlns="{{Page}}"><Page imageFilename="source.jpg" imageWidth="80" imageHeight="60">
              <TextRegion id="region_original"><Coords points="1,1 79,1 79,59 1,59"/>
                <TextLine id="line_original"><Coords points="2,3 70,3 70,8 2,8"/><Baseline points="2,7 70,7"/>
                  <TextEquiv><Unicode>λόγος</Unicode></TextEquiv>
                </TextLine>
              </TextRegion>
            </Page></PcGts>
            """);
        var (owner, _) = new InterchangeService(projects).ImportPage(project, markup);
        var surface = Assert.Single(owner.Surfaces);
        var capture = Assert.Single(surface.Captures);
        var line = Assert.Single(surface.Lines);
        const string model = "generated/model+native";
        var raw = new TextRevision
        {
            Id = new(EntityKind.TranscriptionRevision, "selected-origin"), ScopeId = line.Id,
            Layer = TextLayer.L0RawRecognition, Text = "λόγος·",
            Author = new AgentRef { Id = "generated-model", IsModel = true, ModelIdentity = model },
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
        surface = surface with { Revisions = [.. surface.Revisions, raw] };
        project = store.LoadProject(project.Id)! with { Objects = [owner with { Surfaces = [surface] }] };
        store.SaveProject(project);
        var reader = store.CreateUser("Generated handoff reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(project.Id, reader.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", ReaderKey);

        string route = Route(project.Id, surface.Id, capture.Id, capture.Frame.ImageRef, "recipient plate.jpg");
        string selected = "&rawModel=" + Uri.EscapeDataString(model);
        using var standard = await client.GetAsync(route);
        standard.EnsureSuccessStatusCode();
        var diplomatic = XDocument.Parse(await standard.Content.ReadAsStringAsync());
        Assert.Equal("λόγος", diplomatic.Descendants(Page + "Unicode").Single().Value);
        Assert.Empty(diplomatic.Descendants(Page + "MetadataItem"));

        using var machine = await client.GetAsync(route + selected);
        machine.EnsureSuccessStatusCode();
        Assert.True(machine.Headers.CacheControl!.NoStore);
        var xml = XDocument.Parse(await machine.Content.ReadAsStringAsync());
        Assert.Equal("recipient plate.jpg", (string?)xml.Descendants(Page + "Page").Single().Attribute("imageFilename"));
        Assert.Equal("line_original", (string?)xml.Descendants(Page + "TextLine").Single().Attribute("id"));
        Assert.Equal("λόγος·", xml.Descendants(Page + "Unicode").Single().Value);
        Assert.Equal(model, (string?)xml.Descendants(Page + "MetadataItem").Single().Attribute("value"));
        using var unknown = await client.GetAsync(route + "&rawModel=unknown");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        using var empty = await client.GetAsync(route + "&rawModel=");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var multiple = await client.GetAsync(route + selected + selected);
        Assert.Equal(HttpStatusCode.BadRequest, multiple.StatusCode);
        using var stale = await client.GetAsync(Route(project.Id, surface.Id, capture.Id, new(EntityKind.Capture, "old"), "recipient plate.jpg") + selected);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stale.StatusCode);

        var stored = store.LoadProject(project.Id)!;
        Assert.Equal(ContractJson.ToJson(surface.Revisions), ContractJson.ToJson(stored.Objects[0].Surfaces[0].Revisions));
        var changed = surface with { Lines = [line with { Baseline = [new(2, 6), new(70, 6)] }] };
        store.SaveProject(stored with { Objects = [owner with { Surfaces = [changed] }] });
        using var edited = await client.GetAsync(route + selected);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, edited.StatusCode);
        Assert.Contains("do not match the imported PAGE attachment", await edited.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Selection_downloads_only_bound_standard_XML_from_one_current_project()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (seed, _) = Fixture("zip");
        var (second, _) = Fixture("zip-second");
        var (another, foreign) = Fixture("outside-zip");
        var firstObject = Registered(seed.Objects[0], "Codex A & 1.jpg");
        var secondObject = Registered(second.Objects[0], "ἄν 2.jpg");
        store.SaveProject(seed with { Objects = [firstObject, secondObject] });
        store.SaveProject(another);
        var reader = store.CreateUser("Generated PAGE ZIP reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(seed.Id, reader.Id);
        var saved = store.LoadProject(seed.Id)!;
        var before = ContractJson.ToJson(saved);
        var first = firstObject.Surfaces[0];
        var last = secondObject.Surfaces[0];
        var selected = new[] { Target(first), Target(last) };
        string path = ArchivePath(saved.Id, saved.Version, selected);

        using var unauthorized = await Send(path, auth: null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var privateProject = await Send(ArchivePath(another.Id, 1, Target(foreign)));
        Assert.Equal(HttpStatusCode.Forbidden, privateProject.StatusCode);
        using var wrongProject = await Send(ArchivePath(saved.Id, saved.Version, selected[0], Target(foreign)));
        Assert.Equal(HttpStatusCode.NotFound, wrongProject.StatusCode);
        using var wrongFrame = await Send(ArchivePath(saved.Id, saved.Version,
            $"{first.Id}~{first.Captures[0].Id}~cap-other", selected[1]));
        Assert.Equal(HttpStatusCode.PreconditionFailed, wrongFrame.StatusCode);
        using var secondary = await Send(ArchivePath(saved.Id, saved.Version,
            $"{first.Id}~{first.Captures[1].Id}~{first.Captures[1].Frame.ImageRef}", selected[1]));
        Assert.Equal(HttpStatusCode.PreconditionFailed, secondary.StatusCode);
        using var wrongVersion = await Send(ArchivePath(saved.Id, saved.Version - 1, selected));
        Assert.Equal(HttpStatusCode.PreconditionFailed, wrongVersion.StatusCode);
        using var empty = await Send(ArchivePath(saved.Id, saved.Version));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var duplicate = await Send(ArchivePath(saved.Id, saved.Version, selected[0], selected[0]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, duplicate.StatusCode);
        using var tooMany = await Send(ArchivePath(saved.Id, saved.Version, Enumerable.Repeat(selected[0], 13).ToArray()));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);

        using var response = await Send(path);
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/zip", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var output = new MemoryStream(await response.Content.ReadAsByteArrayAsync());
        using var archive = new ZipArchive(output);
        Assert.Equal(new[] { "001.page.xml", "002.page.xml" }, archive.Entries.Select(entry => entry.FullName));
        string[] names = ["Codex A & 1.jpg", "ἄν 2.jpg"];
        for (int index = 0; index < archive.Entries.Count; index++)
        {
            using var text = new StreamReader(archive.Entries[index].Open());
            var member = XDocument.Parse(await text.ReadToEndAsync());
            Assert.Equal(names[index], (string?)member.Descendants(Page + "Page").Single().Attribute("imageFilename"));
            Assert.Equal("ἄν,", member.Descendants(Page + "Unicode").Single().Value);
            Assert.Empty(member.Descendants(Page + "MetadataItem"));
        }
        Assert.Equal(before, ContractJson.ToJson(store.LoadProject(saved.Id)!));

        var collision = Registered(secondObject, "codex a & 1.JPG");
        store.SaveProject(saved with { Objects = [firstObject, collision] });
        var duplicateName = store.LoadProject(saved.Id)!;
        using var ambiguousFilename = await Send(ArchivePath(saved.Id, duplicateName.Version, selected));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ambiguousFilename.StatusCode);

        async Task<HttpResponseMessage> Send(string target, string? auth = ReaderKey)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            if (auth is not null) request.Headers.Add("X-Api-Key", auth);
            return await client.SendAsync(request);
        }

        static string Target(NativeSurface surface) =>
            $"{surface.Id}~{surface.Captures[0].Id}~{surface.Captures[0].Frame.ImageRef}";
        static string ArchivePath(EntityId project, long version, params string[] items) =>
            $"/api/v1/projects/{project}/page-layout.zip?version={version}"
            + string.Concat(items.Select(item => "&target=" + Uri.EscapeDataString(item)));
        static NativeObject Registered(NativeObject obj, string name)
        {
            var surface = obj.Surfaces[0] with
            {
                ExternalRefs = new Dictionary<string, string> { [InterchangeService.UploadFilenameRef] = name },
            };
            return obj with { Surfaces = [surface] };
        }
    }

    [Fact]
    public async Task Selected_source_package_pairs_exact_registered_png_jpeg_and_PAGE_without_mutating_project()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (seed, _) = Fixture("with-images");
        var (other, foreign) = Fixture("with-images-private");
        var (second, _) = Fixture("with-images-second");
        string pngName = "ἄν 2.png", jpegName = "Codex A & 1.jpeg";
        var (png, pngBytes) = PackagedSource(seed.Objects[0], factory.Root, pngName, SKEncodedImageFormat.Png);
        var (jpeg, jpegBytes) = PackagedSource(second.Objects[0], factory.Root, jpegName, SKEncodedImageFormat.Jpeg);
        store.SaveProject(seed with { Objects = [png, jpeg] });
        store.SaveProject(other);
        var reader = store.CreateUser("Generated archive reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(seed.Id, reader.Id);
        var saved = store.LoadProject(seed.Id)!;
        string before = ContractJson.ToJson(saved);
        string[] chosen = [ArchiveTarget(jpeg.Surfaces[0]), ArchiveTarget(png.Surfaces[0])];
        string route = ArchiveRoute(saved, true, chosen);

        using var unauthorized = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        client.DefaultRequestHeaders.Add("X-Api-Key", ReaderKey);
        using var forbidden = await client.GetAsync(ArchiveRoute(store.LoadProject(other.Id)!, true, ArchiveTarget(foreign)));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var outside = await client.GetAsync(ArchiveRoute(saved, true, ArchiveTarget(foreign)));
        Assert.Equal(HttpStatusCode.NotFound, outside.StatusCode);
        using var stale = await client.GetAsync(ArchiveRoute(saved with { Version = saved.Version - 1 }, true, chosen));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var staleFrame = await client.GetAsync(ArchiveRoute(saved, true, $"{png.Surfaces[0].Id}~{png.Surfaces[0].Captures[0].Id}~cap-unavailable"));
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleFrame.StatusCode);

        using var package = await client.GetAsync(route);
        package.EnsureSuccessStatusCode();
        Assert.Equal("application/zip", package.Content.Headers.ContentType!.MediaType);
        Assert.True(package.Headers.CacheControl!.NoStore);
        using var packaged = new ZipArchive(new MemoryStream(await package.Content.ReadAsByteArrayAsync()));
        Assert.Equal([$"images/{jpegName}", "page/001.page.xml", $"images/{pngName}", "page/002.page.xml"],
            packaged.Entries.Select(entry => entry.FullName));
        Assert.Equal(jpegBytes, await ReadMember(packaged.Entries[0]));
        Assert.Equal(pngBytes, await ReadMember(packaged.Entries[2]));

        using var standalone = await client.GetAsync(ArchiveRoute(saved, false, chosen));
        standalone.EnsureSuccessStatusCode();
        using var xmlOnly = new ZipArchive(new MemoryStream(await standalone.Content.ReadAsByteArrayAsync()));
        Assert.Equal(["001.page.xml", "002.page.xml"], xmlOnly.Entries.Select(entry => entry.FullName));
        for (int index = 0; index < 2; index++)
        {
            var includedPage = await ReadPage(packaged.Entries[2 * index + 1]);
            var existing = await ReadPage(xmlOnly.Entries[index]);
            Assert.True(XNode.DeepEquals(existing, includedPage));
            Assert.Equal(index == 0 ? jpegName : pngName, includedPage.Descendants(Page + "Page").Single().Attribute("imageFilename")!.Value);
            Assert.Equal("ἄν,", includedPage.Descendants(Page + "Unicode").Single().Value);
        }
        Assert.Equal(before, ContractJson.ToJson(store.LoadProject(seed.Id)!));
    }

    [Fact]
    public async Task Selected_source_package_refuses_drift_nonlocal_unverified_large_and_ambiguous_sources()
    {
        using var factory = new Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
        var (seed, _) = Fixture("image-refusals");
        var (next, _) = Fixture("image-refusals-second");
        var (first, original) = PackagedSource(seed.Objects[0], factory.Root, "First.png", SKEncodedImageFormat.Png);
        var (second, _) = PackagedSource(next.Objects[0], factory.Root, "Second.png", SKEncodedImageFormat.Png);
        store.SaveProject(seed with { Objects = [first, second] });
        var reader = store.CreateUser("Generated archive reader", UserRole.Reader, UserKeys.Hash(ReaderKey));
        store.AddProjectMember(seed.Id, reader.Id);
        client.DefaultRequestHeaders.Add("X-Api-Key", ReaderKey);
        var primary = first.Surfaces[0].Captures[0];

        File.WriteAllBytes(primary.ImageLocation, [137, 80, 78, 71, 13, 10, 26, 10, 1]);
        await Refuse(first, "recorded SHA-256");
        File.WriteAllBytes(primary.ImageLocation, original);
        await Refuse(ChangeCapture(primary with { ImageLocation = "https://example.invalid/path.png" }), "absolute local image path");
        await Refuse(ChangeCapture(primary with { Frame = primary.Frame with
        {
            ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
        } }), "recorded source SHA-256");
        string link = Path.Combine(factory.Root, "alias.png");
        if (!OperatingSystem.IsWindows())
        {
            File.CreateSymbolicLink(link, primary.ImageLocation);
            await Refuse(ChangeCapture(primary with { ImageLocation = link }), "symlink");
        }
        string oversized = Path.Combine(factory.Root, "oversized.png");
        using (var stream = File.Create(oversized)) stream.SetLength(CaptureDisplayService.MaxEncodedBytes + 1);
        await Refuse(ChangeCapture(primary with { ImageLocation = oversized }), "16-MiB");
        await Refuse(Rename(first, "First.jpeg"), "PNG or JPEG format");
        await Refuse(Rename(first, "NUL.png"), "portable PNG or JPEG filename");
        await Refuse(Rename(first, "SECOND.PNG"), "indistinguishable");

        // A refused source package never affects the conventional XML-only archive.
        using var old = await client.GetAsync(ArchiveRoute(store.LoadProject(seed.Id)!, false, ArchiveTarget(first.Surfaces[0])));
        old.EnsureSuccessStatusCode();

        NativeObject ChangeCapture(NativeCapture replacement) => first with
        {
            Surfaces = [first.Surfaces[0] with { Captures = [replacement, first.Surfaces[0].Captures[1]] }],
        };

        async Task Refuse(NativeObject changed, string message)
        {
            var project = store.LoadProject(seed.Id)!;
            store.SaveProject(project with { Objects = [changed, second] });
            var saved = store.LoadProject(seed.Id)!;
            string before = ContractJson.ToJson(saved);
            using var refused = await client.GetAsync(ArchiveRoute(saved, true, ArchiveTarget(changed.Surfaces[0]), ArchiveTarget(second.Surfaces[0])));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
            Assert.Contains(message, await refused.Content.ReadAsStringAsync());
            Assert.Equal(before, ContractJson.ToJson(store.LoadProject(seed.Id)!));
        }
    }

    private static (NativeObject Object, byte[] Bytes) PackagedSource(NativeObject item, string root, string filename, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(80, 60);
        bitmap.Erase(format == SKEncodedImageFormat.Png ? SKColors.BurlyWood : SKColors.AliceBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 100);
        byte[] bytes = encoded.ToArray();
        string file = Path.Combine(root, filename);
        File.WriteAllBytes(file, bytes);
        var renamed = Rename(item, filename);
        var surface = renamed.Surfaces[0];
        var primary = surface.Captures[0];
        var capture = primary with
        {
            ImageLocation = file,
            Frame = primary.Frame with { ImageChecksum = new Checksum
            {
                Algorithm = "sha256", Digest = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            } },
        };
        return (renamed with { Surfaces = [surface with { Captures = [capture, surface.Captures[1]] }] }, bytes);
    }

    private static NativeObject Rename(NativeObject item, string filename) => item with
    {
        Surfaces = [item.Surfaces[0] with
        {
            ExternalRefs = new Dictionary<string, string> { [InterchangeService.UploadFilenameRef] = filename },
        }],
    };

    private static async Task<byte[]> ReadMember(ZipArchiveEntry entry)
    {
        using var content = new MemoryStream();
        await using var member = entry.Open();
        await member.CopyToAsync(content);
        return content.ToArray();
    }

    private static async Task<XDocument> ReadPage(ZipArchiveEntry entry)
    {
        await using var member = entry.Open();
        using var reader = new StreamReader(member);
        var page = XDocument.Parse(await reader.ReadToEndAsync());
        foreach (var timestamp in page.Descendants().Where(element => element.Name.LocalName is "Created" or "LastChange"))
            timestamp.Value = "fixed";
        return page;
    }

    private static string ArchiveTarget(NativeSurface surface) =>
        $"{surface.Id}~{surface.Captures[0].Id}~{surface.Captures[0].Frame.ImageRef}";

    private static string ArchiveRoute(NativeProject project, bool includeImages, params string[] chosen) =>
        $"/api/v1/projects/{project.Id}/{(includeImages ? "page-source-layout" : "page-layout")}.zip?version={project.Version}"
        + string.Concat(chosen.Select(item => "&target=" + Uri.EscapeDataString(item)));

    private static string Route(EntityId project, EntityId surface, EntityId capture, EntityId frame, string name) =>
        $"/api/v1/projects/{project}/surfaces/{surface}/captures/{capture}/page-layout"
        + $"?frameRef={frame}&imageFilename={Uri.EscapeDataString(name)}";

    private static (NativeProject Project, NativeSurface Surface) Fixture(string key)
    {
        EntityId captureId = new(EntityKind.Capture, key);
        EntityId frame = new(EntityKind.Derivative, key);
        EntityId revision = new(EntityKind.TranscriptionRevision, key);
        var capture = new NativeCapture
        {
            Id = captureId, WidthPx = 80, HeightPx = 60, ImageLocation = "original.png",
            Frame = new CoordinateFrame { ImageRef = frame,
                ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } },
        };
        var alternate = capture with { Id = new(EntityKind.Capture, key + "-alternate") };
        alternate = alternate with { Frame = alternate.Frame with { ImageRef = alternate.Id } };
        var region = new NativeRegion
        {
            Id = new(EntityKind.Region, key), FrameRef = frame, ReadingOrderIndex = 0,
            Polygon = [new(1, 1), new(9, 1), new(9, 9), new(1, 9)],
        };
        var line = new NativeLine
        {
            Id = new(EntityKind.Line, key), RegionId = region.Id, FrameRef = frame, DiplomaticRevisionId = revision,
            Polygon = [new(2, 3), new(5, 3), new(5, 7), new(2, 7)], Baseline = [new(2, 6), new(5, 6)],
        };
        var l1 = new TextRevision
        {
            Id = revision, ScopeId = line.Id, Layer = TextLayer.L1Diplomatic, Text = "ἄν,",
            Author = new AgentRef { Id = "generated-transcriber", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch,
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, key), Kind = "codex-page", Captures = [capture, alternate],
            Regions = [region], Lines = [line], Revisions = [l1,
                l1 with { Id = new(EntityKind.TranscriptionRevision, key + "-raw"),
                    Layer = TextLayer.L0RawRecognition, Text = "raw" },
                l1 with { Id = new(EntityKind.TranscriptionRevision, key + "-editorial"),
                    Layer = TextLayer.L2Editorial, Text = "editorial" }],
        };
        return (new NativeProject
        {
            Id = new(EntityKind.Collection, key), Name = "Generated PAGE fixture", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, key), Surfaces = [surface],
            }],
        }, surface);
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("lt-page-layout-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", Path.Combine(Root, "workspace.db"));
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LeviathanText:Auth:ApiKey"] = AdminKey,
                ["LeviathanText:Auth:ProjectMembership"] = "true",
                ["LeviathanText:Auth:ReadOnly"] = "true",
            }));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
