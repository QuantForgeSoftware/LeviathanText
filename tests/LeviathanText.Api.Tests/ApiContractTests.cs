using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace LeviathanText.Api.Tests;

/// <summary>
/// HTTP behavior contract tests (interchange-and-api.md §2): versioned REST, contract
/// JSON conventions, idempotent job creation, loss-report presence, error vocabulary.
/// Uses the in-memory test host with an isolated store file.
/// </summary>
public sealed class ApiContractTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiContractTests(ApiFactory factory) => _factory = factory;

    private HttpClient NewClient() => _factory.CreateClient();

    [Fact]
    public async Task Root_reports_service_and_contract_version()
    {
        var response = await NewClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("LeviathanText", body!["service"]);
        Assert.Equal(ContractVersion.Current, body["contract"]);
    }

    [Fact]
    public async Task Local_mode_reports_an_unauthenticated_identity()
    {
        var body = await NewClient().GetStringAsync("/api/v1/me");
        Assert.Contains("\"authenticated\":false", body);
        Assert.Contains("\"name\":\"local\"", body);
    }

    [Fact]
    public async Task Create_and_list_and_load_project()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "http-pilot" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var id = createdBody!["id"];
        Assert.StartsWith("col-", id);

        var list = await client.GetAsync("/api/v1/projects");
        var listText = await list.Content.ReadAsStringAsync();
        Assert.Contains("http-pilot", listText);

        var load = await client.GetAsync($"/api/v1/projects/{id}");
        Assert.Equal(HttpStatusCode.OK, load.StatusCode);
        var json = await load.Content.ReadAsStringAsync();
        Assert.Contains("\"name\":\"http-pilot\"", json); // camelCase contract conventions
    }

    [Fact]
    public async Task Malformed_json_body_is_a_client_error()
    {
        var client = NewClient();
        var response = await client.PostAsync("/api/v1/projects",
            new StringContent("{not-json", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_identifier_is_a_client_error_not_a_server_fault()
    {
        var response = await NewClient().GetAsync("/api/v1/projects/not-an-entity-id");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("stageContractViolation", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Project_can_be_deleted_and_is_gone_from_listing()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "delete-e2e" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/projects/{project!["id"]}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/projects/{project["id"]}")).StatusCode);
        Assert.DoesNotContain("delete-e2e", await client.GetStringAsync("/api/v1/projects"));
    }

    [Fact]
    public async Task Unknown_project_returns_closed_vocabulary_error()
    {
        var client = NewClient();
        var response = await client.GetAsync("/api/v1/projects/col-doesnotexist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // InputMissing maps to 404 via the error middleware
    }

    [Fact]
    public async Task Providers_endpoint_lists_configured_providers_without_credential_names()
    {
        var client = NewClient();
        var response = await client.GetAsync("/api/v1/providers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("stub-provider", body);                 // configured in ApiFactory
        Assert.DoesNotContain("STUB_API_KEY", body);            // credential names never leave the server
        Assert.Contains("never sees or sends", body);
    }

    [Fact]
    public async Task Proposals_require_a_known_provider_config_ref()
    {
        var client = NewClient();
        // A real native target ensures this checks provider lookup, not unknown-target rejection.
        var project = ApiAttributionTests.Seed(_factory);
        var revision = project.Objects[0].Surfaces[0].Revisions[0];

        var response = await client.PostAsJsonAsync("/api/v1/proposals", new
        {
            targetRevisionId = revision.Id.ToString(),
            range = new { start = 0, end = 1 },
            task = "candidateReading",
            providerConfigRef = "unknown-provider",
            promptVersion = "v1",
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // InputMissing maps to 404 via the error middleware
        Assert.Contains("No configured provider", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Annotation_binds_to_current_revision_when_anchor_is_omitted()
    {
        // Imported fixture project through the real API, then annotate the first line.
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "annotate-e2e" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var fixture = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "LeviathanText.Formats.Tests", "Fixtures", "sample.page.xml"));
        var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-page", new { pageXmlPath = fixture });
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
        var surface = await imported.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.True(surface!.ContainsKey("lineCount"));

        var projectJson = await client.GetFromJsonAsync<Dictionary<string, object>>($"/api/v1/projects/{project["id"]}");
        var lineId = ExtractFirstLineId(projectJson!);

        var response = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/annotations", new
        {
            kind = "unclear",
            range = new { start = 0, end = 2 },
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("anchoredRevisionId", body);
        Assert.DoesNotContain("rev-00000000", body);
    }

    [Fact]
    public async Task Unknown_line_annotation_returns_404_via_error_middleware()
    {
        var client = NewClient();
        var response = await client.PostAsJsonAsync("/api/v1/lines/ln-missing/annotations", new
        {
            kind = "unclear",
            range = new { start = 0, end = 1 },
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("inputMissing", body); // closed-vocabulary code in the payload
    }

    private static string ExtractFirstLineId(Dictionary<string, object> projectJson)
    {
        var objects = (System.Text.Json.JsonElement)projectJson["objects"];
        return objects[0].GetProperty("surfaces")[0].GetProperty("lines")[0].GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task Searchable_pdf_endpoint_returns_a_pdf()
    {
        var client = NewClient();
        var (projectId, _, surfaceId) = await ImportFixtureAsync(client, "searchable-pdf-e2e");

        var response = await client.GetAsync(
            $"/api/v1/projects/{projectId}/surfaces/{surfaceId}/searchable-pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);

        var withReport = await client.GetStringAsync(
            $"/api/v1/projects/{projectId}/surfaces/{surfaceId}/searchable-pdf?report=true");
        Assert.Contains("\"lossReport\"", withReport);
    }

    [Fact]
    public async Task Advisory_annotation_kind_round_trips_through_the_api()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "advisory-annotation-e2e");
        var created = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/annotations", new
        {
            kind = "Translation",
            range = new { start = 0, end = 1 },
            alternativeText = "Lord",
            description = "advisory translation",
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var annotations = await client.GetStringAsync($"/api/v1/lines/{lineId}/annotations");
        Assert.Contains("translation", annotations);
        Assert.Contains("Lord", annotations);
    }

    [Fact]
    public async Task Project_searchable_pdf_returns_all_surfaces()
    {
        var client = NewClient();
        var (projectId, _, _) = await ImportFixtureAsync(client, "project-pdf-e2e");
        var response = await client.GetAsync($"/api/v1/projects/{projectId}/searchable-pdf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
    }

    [Fact]
    public async Task Project_edition_html_combines_surfaces()
    {
        var client = NewClient();
        var (projectId, _, _) = await ImportFixtureAsync(client, "project-edition-e2e");
        var response = await client.GetAsync($"/api/v1/projects/{projectId}/edition.html");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<html", html);
        Assert.Contains("surface-section", html);
    }

    [Fact]
    public async Task Edition_html_endpoint_returns_escaped_html_and_report()
    {
        var client = NewClient();
        var (projectId, _, surfaceId) = await ImportFixtureAsync(client, "edition-html-e2e");

        var response = await client.GetAsync(
            $"/api/v1/projects/{projectId}/surfaces/{surfaceId}/edition.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<html", html);
        Assert.Contains("edition-html", await client.GetStringAsync(
            $"/api/v1/projects/{projectId}/surfaces/{surfaceId}/edition.html?report=true"));
    }

    [Fact]
    public async Task Word_boundary_export_lists_the_proposed_division()
    {
        var client = NewClient();
        var (projectId, lineId, _) = await ImportFixtureAsync(client, "word-boundary-e2e");
        var created = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/annotations", new
        {
            kind = "WordBoundary",
            range = new { start = 2, end = 2 },
            description = "proposed break",
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var csv = await client.GetStringAsync($"/api/v1/projects/{projectId}/word-boundaries");

        Assert.Contains("lineId,revisionId,layer,scalarPosition,before,after,description", csv);
        Assert.Contains(lineId, csv);
        Assert.Contains("proposed break", csv);
    }

    [Fact]
    public async Task Line_geometry_round_trips_through_the_api()
    {
        var client = NewClient();
        var (projectId, lineId, surfaceId) = await ImportFixtureAsync(client, "geometry-e2e");
        Assert.NotNull(projectId);

        var response = await client.PutAsJsonAsync($"/api/v1/lines/{lineId}/geometry", new
        {
            polygon = new[]
            {
                new { x = 5.0, y = 5.0 }, new { x = 150.0, y = 5.0 },
                new { x = 150.0, y = 45.0 }, new { x = 5.0, y = 45.0 },
            },
            baseline = new[] { new { x = 6.0, y = 40.0 }, new { x = 148.0, y = 38.0 } },
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"baseline\"", body);

        var history = await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/geometry-history");
        Assert.Contains("lineGeometry", history);
        Assert.Contains("\"author\":\"api\"", history);
        using var historyJson = System.Text.Json.JsonDocument.Parse(history);
        var editId = historyJson.RootElement[historyJson.RootElement.GetArrayLength() - 1]
            .GetProperty("id").GetString()!;
        var restored = await client.PostAsJsonAsync(
            $"/api/v1/surfaces/{surfaceId}/geometry-history/{editId}/restore",
            new { authorId = "restorer" });
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Contains("restorer", await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/geometry-history"));

        // Invalid geometry is rejected with the closed vocabulary.
        var bad = await client.PutAsJsonAsync($"/api/v1/lines/{lineId}/geometry", new
        {
            polygon = new[] { new { x = 1.0, y = 1.0 } },
            baseline = Array.Empty<object>(),
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        Assert.Contains("stageContractViolation", await bad.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Line_geometry_rejects_a_stale_polygon_or_baseline_without_writing_history(bool baselineOnly)
    {
        var client = NewClient();
        var (_, lineId, surfaceId) = await ImportFixtureAsync(client, "geometry-conflict");
        var url = $"/api/v1/lines/{lineId}/geometry";
        var polygon = new[]
        {
            new { x = 5.0, y = 5.0 }, new { x = 150.0, y = 5.0 },
            new { x = 150.0, y = 45.0 }, new { x = 5.0, y = 45.0 },
        };
        var baseline = new[] { new { x = 6.0, y = 40.0 }, new { x = 148.0, y = 38.0 } };
        var expectedGeometry = new { polygon, baseline };
        var seed = await client.PutAsJsonAsync(url, expectedGeometry);
        Assert.Equal(HttpStatusCode.OK, seed.StatusCode); // legacy request

        var acceptedPolygon = baselineOnly ? polygon : polygon.Reverse().ToArray();
        var acceptedBaseline = baselineOnly ? baseline.Reverse().ToArray() : baseline;
        var accepted = await client.PutAsJsonAsync(url, new
        {
            polygon = acceptedPolygon, baseline = acceptedBaseline, expectedGeometry,
            authorId = "first-editor",
        });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var historyUrl = $"/api/v1/surfaces/{surfaceId}/geometry-history";
        var before = await client.GetStringAsync(historyUrl);

        var conflict = await client.PutAsJsonAsync(url, new
        {
            polygon, baseline, expectedGeometry, authorId = "stale-editor",
        });

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("revisionConflict", await conflict.Content.ReadAsStringAsync());
        Assert.Equal(before, await client.GetStringAsync(historyUrl));
    }

    [Fact]
    public async Task Orientation_is_explicit_metadata_and_round_trips_through_the_api()
    {
        var client = NewClient();
        var (projectId, lineId, surfaceId) = await ImportFixtureAsync(client, "orientation-e2e");
        var projectJson = await client.GetFromJsonAsync<Dictionary<string, object>>($"/api/v1/projects/{projectId}");
        var (regionId, _) = ExtractRegionAndLineIds(projectJson!);

        var response = await client.PutAsJsonAsync($"/api/v1/lines/{lineId}/orientation",
            new { direction = "rtl", script = "Grek", authorId = "tester" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"direction\":\"rtl\"", await response.Content.ReadAsStringAsync());

        Assert.Contains("\"direction\":\"rtl\"", await client.GetStringAsync($"/api/v1/lines/{lineId}"));
        Assert.Contains("\"script\":\"Grek\"", await client.GetStringAsync($"/api/v1/projects/{projectId}"));
        Assert.Contains("lineOrientation", await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/geometry-history"));
        Assert.Contains("direction:right-to-left", await client.GetStringAsync($"/api/v1/projects/{projectId}/surfaces/{surfaceId}/tei"));

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/v1/regions/{regionId}/orientation",
            new { direction = "verticalTopToBottom", script = "Grek" })).StatusCode);
        Assert.Contains("regionOrientation", await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/geometry-history"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PutAsJsonAsync($"/api/v1/lines/{lineId}/orientation",
            new { direction = "rtl", script = "not a code" })).StatusCode);
    }

    [Fact]
    public async Task Presence_heartbeats_are_scoped_to_a_surface()
    {
        var client = NewClient();
        var (_, _, surfaceId) = await ImportFixtureAsync(client, "presence-e2e");

        var touch = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/presence", new { editorId = "anna" });
        Assert.Equal(HttpStatusCode.OK, touch.StatusCode);
        Assert.Contains("anna", await touch.Content.ReadAsStringAsync());

        Assert.Contains("anna", await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/presence"));
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/surfaces/{surfaceId}/presence/anna")).StatusCode);
        Assert.DoesNotContain("anna", await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/presence"));
    }

    [Fact]
    public async Task Server_issued_sessions_scope_presence_and_can_be_revoked()
    {
        var client = NewClient();
        var (_, _, surfaceId) = await ImportFixtureAsync(client, "sessions-e2e");

        var created = await client.PostAsJsonAsync("/api/v1/sessions",
            new { surfaceId, ttlMinutes = 10 });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using var createdJson = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var sessionId = createdJson.RootElement.GetProperty("id").GetString()!;
        var nodeId = createdJson.RootElement.GetProperty("nodeId").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(nodeId));

        Assert.Contains(sessionId, await client.GetStringAsync($"/api/v1/sessions?surfaceId={surfaceId}"));
        Assert.Contains(sessionId, await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/sessions"));

        // Presence uses the session's principal name, not the client-supplied string.
        var touch = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/presence",
            new { editorId = "spoofed", sessionId });
        Assert.Equal(HttpStatusCode.OK, touch.StatusCode);
        var presence = await touch.Content.ReadAsStringAsync();
        Assert.Contains("local", presence);
        Assert.DoesNotContain("spoofed", presence);

        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsJsonAsync($"/api/v1/sessions/{sessionId}/heartbeat", new { ttlMinutes = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/sessions/{sessionId}")).StatusCode);
        Assert.DoesNotContain(sessionId, await client.GetStringAsync($"/api/v1/sessions?surfaceId={surfaceId}"));
    }

    [Fact]
    public async Task Line_order_endpoint_validates_and_returns_the_new_order()
    {
        var client = NewClient();
        await ImportFixtureAsync(client, "line-order-e2e");
        var lineOrderProjectId = await GetProjectIdAsync(client, "line-order-e2e");
        var projectJson = await client.GetFromJsonAsync<Dictionary<string, object>>(
            $"/api/v1/projects/{lineOrderProjectId}");
        var (regionId, lineIds) = ExtractRegionAndLineIds(projectJson!);

        // The full line set (reversed) is a valid order.
        var ok = await client.PutAsJsonAsync($"/api/v1/regions/{regionId}/line-order",
            new { lineIds = lineIds.Reverse().ToArray() });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var body = await ok.Content.ReadAsStringAsync();
        Assert.Contains(lineIds[^1], body); // first in the returned order is the last requested

        // Incomplete set is rejected with the closed code.
        var bad = await client.PutAsJsonAsync($"/api/v1/regions/{regionId}/line-order",
            new { lineIds = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
    }

    private static (string RegionId, string[] LineIds) ExtractRegionAndLineIds(Dictionary<string, object> projectJson)
    {
        var objects = (System.Text.Json.JsonElement)projectJson["objects"];
        var surface = objects[0].GetProperty("surfaces")[0];
        var region = surface.GetProperty("regions")[0];
        var regionId = region.GetProperty("id").GetString()!;
        var lineIds = surface.GetProperty("lines").EnumerateArray()
            .Select(l => l.GetProperty("id").GetString()!)
            .ToArray();
        return (regionId, lineIds);
    }

    private static async Task<string> GetProjectIdAsync(HttpClient client, string name)
    {
        var list = await client.GetFromJsonAsync<Dictionary<string, string>[]>("/api/v1/projects");
        return list!.Single(p => p["name"] == name)["id"];
    }

    [Fact]
    public async Task Reading_order_update_requires_every_region()
    {
        var client = NewClient();
        var (_, _, surfaceId) = await ImportFixtureAsync(client, "reading-order-e2e");
        Assert.Contains("surf-", surfaceId);

        var response = await client.PutAsJsonAsync($"/api/v1/surfaces/{surfaceId}/reading-order", new
        {
            regionIds = new[] { "reg-missing" },
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    private static async Task<(string ProjectId, string LineId, string SurfaceId)> ImportFixtureAsync(HttpClient client, string projectName)
    {
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = projectName });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var fixture = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "LeviathanText.Formats.Tests", "Fixtures", "sample.page.xml"));
        var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-page", new { pageXmlPath = fixture });
        var surface = await imported.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        var surfaceId = surface!["surfaceId"].ToString()!;

        var projectJson = await client.GetFromJsonAsync<Dictionary<string, object>>($"/api/v1/projects/{project["id"]}");
        var lineId = ExtractFirstLineId(projectJson!);
        return (project["id"], lineId, surfaceId);
    }

    [Fact]
    public async Task Line_payload_lists_every_layer_for_audit()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "layers-e2e");

        var body = await client.GetStringAsync($"/api/v1/lines/{lineId}");
        Assert.Contains("\"revisions\"", body);
        Assert.Contains("L1Diplomatic", body);
    }

    [Fact]
    public async Task Legacy_alto_import_creates_a_surface_with_lines_and_text()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "legacy-alto" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var dir = Path.Combine(Path.GetTempPath(), $"lt-alto-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var altoPath = Path.Combine(dir, "page.alto.xml");
        var imagePath = Path.Combine(dir, "page.png");
        await File.WriteAllTextAsync(altoPath, """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="100" HEIGHT="50"><PrintSpace>
                <TextBlock ID="b1"><TextLine ID="l1">
                  <Shape><Polygon POINTS="0,0 90,0 90,20 0,20"/></Shape>
                  <String CONTENT="αβγ"/>
                </TextLine></TextBlock>
              </PrintSpace></Page></Layout>
            </alto>
            """);
        await File.WriteAllBytesAsync(imagePath, [0x89, 0x50, 0x4E, 0x47]);

        var response = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-legacy",
            new { documentPath = altoPath, imagePath, format = "alto" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"lineCount\":1", body);

        // Missing paths are refused (payload validation, not a crash).
        var bad = await client.PostAsJsonAsync($"/api/v1/projects/{project["id"]}/import-legacy",
            new { documentPath = "relative.xml", imagePath, format = "alto" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public async Task Revision_history_accepts_camel_case_layer_names()
    {
        var client = NewClient();
        await ImportFixtureAsync(client, "revisions-e2e");
        var revisionsProjectId = await GetProjectIdAsync(client, "revisions-e2e");
        var projectJson = await client.GetFromJsonAsync<Dictionary<string, object>>(
            $"/api/v1/projects/{revisionsProjectId}");
        var lineId = ExtractFirstLineId(projectJson!);

        var camel = await client.GetAsync($"/api/v1/lines/{lineId}/revisions?layer=l1Diplomatic");
        Assert.Equal(HttpStatusCode.OK, camel.StatusCode);
        var exact = await client.GetAsync($"/api/v1/lines/{lineId}/revisions?layer=L1Diplomatic");
        Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
    }

    [Fact]
    public async Task Job_creation_is_idempotent_by_client_key()
    {
        var client = NewClient();
        var first = await client.PostAsJsonAsync("/api/v1/jobs", new { type = "pipeline.run", ownerId = "test", idempotencyKey = "shared-key" });
        var second = await client.PostAsJsonAsync("/api/v1/jobs", new { type = "pipeline.run", ownerId = "test", idempotencyKey = "shared-key" });

        var firstBody = await first.Content.ReadAsStringAsync();
        var secondBody = await second.Content.ReadAsStringAsync();
        Assert.Equal(firstBody, secondBody);
        Assert.Contains("\"pending\"", firstBody);
    }

    [Fact]
    public async Task Layout_job_carries_the_surface_as_its_input()
    {
        var client = NewClient();
        var (_, _, surfaceId) = await ImportFixtureAsync(client, "job-input-e2e");

        var response = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "layout.detect",
            ownerId = "test",
            idempotencyKey = "layout-input-1",
            surfaceId,
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(surfaceId, body);
        Assert.Contains("\"inputs\"", body);
    }

    [Fact]
    public async Task Image_only_import_then_layout_detection_roundtrip()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "image-only-e2e" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var imagePath = Path.Combine(Path.GetTempPath(), $"lt-api-image-{Guid.NewGuid():N}.png");
        using (var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(200, 120)))
        {
            surface.Canvas.Clear(SkiaSharp.SKColors.White);
            using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.Black };
            surface.Canvas.DrawRect(new SkiaSharp.SKRect(10, 20, 190, 40), paint);
            using var image = surface.Snapshot();
            using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            using var stream = File.OpenWrite(imagePath);
            data.SaveTo(stream);
        }

        try
        {
            var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-image",
                new { imagePath, kind = "inscription-face" });
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
            using var importedJson = System.Text.Json.JsonDocument.Parse(await imported.Content.ReadAsStringAsync());
            var surfaceId = importedJson.RootElement.GetProperty("surfaceId").GetString()!;

            var projectRoute = $"/api/v1/projects/{project["id"]}";
            var before = await client.GetStringAsync(projectRoute);
            using var native = System.Text.Json.JsonDocument.Parse(before);
            var frame = native.RootElement.GetProperty("objects")[0].GetProperty("surfaces")[0]
                .GetProperty("captures")[0].GetProperty("id").GetString();
            var columnsRoute = $"/api/v1/surfaces/{surfaceId}/detect-layout?columns=true&requireColumnSplit=true";
            var stale = await client.PostAsJsonAsync($"{columnsRoute}&frameRef=cap-other", new { });
            Assert.False(stale.IsSuccessStatusCode);
            Assert.Contains("frameUnregistered", await stale.Content.ReadAsStringAsync());
            var abstained = await client.PostAsJsonAsync($"{columnsRoute}&frameRef={frame}", new { });
            abstained.EnsureSuccessStatusCode();
            using var abstainedJson = System.Text.Json.JsonDocument.Parse(await abstained.Content.ReadAsStringAsync());
            Assert.Equal(0, abstainedJson.RootElement.GetProperty("lineCount").GetInt32());
            var invalidGutter = await client.PostAsJsonAsync($"{columnsRoute}&frameRef={frame}&columnGutterX=0", new { });
            Assert.Equal(HttpStatusCode.BadRequest, invalidGutter.StatusCode);
            var unconfiguredGutter = await client.PostAsJsonAsync($"{columnsRoute}&frameRef={frame}&columnGutterX=100", new { });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfiguredGutter.StatusCode);
            var conflictingGutters = await client.PostAsJsonAsync(
                $"{columnsRoute}&frameRef={frame}&columnGutterX=100&columnGutters=50&columnGutters=100", new { });
            Assert.Equal(HttpStatusCode.BadRequest, conflictingGutters.StatusCode);
            var unconfiguredGutters = await client.PostAsJsonAsync(
                $"{columnsRoute}&frameRef={frame}&columnGutters=50&columnGutters=100&columnGutters=150", new { });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfiguredGutters.StatusCode);
            var incompatibleFourColumnSearch = await client.PostAsJsonAsync(
                $"{columnsRoute}&frameRef={frame}&checkFourColumns=true&columnGutterX=100", new { });
            Assert.Equal(HttpStatusCode.BadRequest, incompatibleFourColumnSearch.StatusCode);
            var unconfiguredFourColumnSearch = await client.PostAsJsonAsync(
                $"{columnsRoute}&frameRef={frame}&checkFourColumns=true", new { });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfiguredFourColumnSearch.StatusCode);
            Assert.Equal(before, await client.GetStringAsync(projectRoute));

            var detected = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/detect-layout", new { });
            Assert.Equal(HttpStatusCode.OK, detected.StatusCode);
            Assert.Contains("lineCount", await detected.Content.ReadAsStringAsync());

            // Second detection refuses to overwrite the layout.
            var second = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/detect-layout", new { });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        }
        finally
        {
            File.Delete(imagePath);
        }
    }

    [Fact]
    public async Task Fused_line_review_returns_existing_ids_without_changing_project_or_image()
    {
        using var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "fused-line-review" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var id = project!["id"];
        var folder = Directory.CreateTempSubdirectory("lt-fused-review-api-");
        try
        {
            var imagePath = Path.Combine(folder.FullName, "scan.png");
            using (var canvas = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(200, 280)))
            {
                canvas.Canvas.Clear(SkiaSharp.SKColors.White);
                using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.Black };
                for (int y = 8; y < 258; y += 23)
                    canvas.Canvas.DrawRect(new SkiaSharp.SKRect(22, y, 178, y + 11), paint);
                using var snapshot = canvas.Snapshot();
                using var data = snapshot.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(imagePath, data.ToArray());
            }
            var xmlPath = Path.Combine(folder.FullName, "lines.xml");
            var rows = Enumerable.Range(0, 7).Select(i => (Top: i * 23, Bottom: i * 23 + 19))
                .Append((Top: 159, Bottom: 241))
                .Select((box, i) => $"""<TextLine id="line{i}"><Coords points="20,{box.Top} 180,{box.Top} 180,{box.Bottom} 20,{box.Bottom}"/><TextEquiv><Unicode>δοκιμή</Unicode></TextEquiv></TextLine>""");
            File.WriteAllText(xmlPath, $"""
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                <Page imageFilename="scan.png" imageWidth="200" imageHeight="280">
                <TextRegion id="body"><Coords points="0,0 200,0 200,280 0,280"/>{string.Concat(rows)}</TextRegion>
                </Page></PcGts>
                """);
            var imported = await client.PostAsJsonAsync($"/api/v1/projects/{id}/import-page", new { pageXmlPath = xmlPath });
            imported.EnsureSuccessStatusCode();
            var before = await client.GetStringAsync($"/api/v1/projects/{id}");
            var imageBefore = File.ReadAllBytes(imagePath);
            using var payload = System.Text.Json.JsonDocument.Parse(before);
            var native = payload.RootElement.GetProperty("objects")[0].GetProperty("surfaces")[0];
            var surface = native.GetProperty("id").GetString();
            var frame = native.GetProperty("regions")[0].GetProperty("frameRef").GetString();
            var expected = native.GetProperty("lines")[7].GetProperty("id").GetString();
            var route = $"/api/v1/projects/{id}/surfaces/{surface}/review-fused-lines";

            var result = await client.GetAsync($"{route}?frameRef={frame}");
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var review = System.Text.Json.JsonDocument.Parse(await result.Content.ReadAsStringAsync());
            var flagged = Assert.Single(review.RootElement.EnumerateArray());
            Assert.Equal(expected, flagged.GetProperty("lineId").GetString());
            Assert.Equal(8, flagged.GetProperty("position").GetInt32());
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.GetAsync($"{route}?frameRef=cap-wrong")).StatusCode);
            Assert.Equal(before, await client.GetStringAsync($"/api/v1/projects/{id}"));
            Assert.Equal(imageBefore, File.ReadAllBytes(imagePath));
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public async Task Manual_line_can_be_added_then_deleted_but_transcribed_lines_are_protected()
    {
        var client = NewClient();
        var (_, firstTranscribed, surfaceId) = await ImportFixtureAsync(client, "manual-line-e2e");

        var created = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/lines", new
        {
            polygon = new[]
            {
                new { x = 10.0, y = 70.0 }, new { x = 190.0, y = 70.0 },
                new { x = 190.0, y = 90.0 }, new { x = 10.0, y = 90.0 },
            },
            baseline = new[] { new { x = 10.0, y = 88.0 }, new { x = 190.0, y = 88.0 } },
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var newLineId = createdJson.RootElement.GetProperty("lineId").GetString()!;

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/lines/{newLineId}")).StatusCode);
        // Transcribed fixture line: deletion refused with the conflict code.
        var refused = await client.DeleteAsync($"/api/v1/lines/{firstTranscribed}");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("revisionConflict", await refused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Line_text_csv_import_applies_revisions_and_reports_bad_rows()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "csv-import-e2e");
        var projectId = await GetProjectIdAsync(client, "csv-import-e2e");
        var csv = $"line_id,text\n{lineId},\"νεα, γραφη\"\nln-missing,αβγ\n";

        var response = await client.PostAsJsonAsync($"/api/v1/projects/{projectId}/import-line-text",
            new { csvText = csv, layer = "L1Diplomatic", authorId = "reviewer-a" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"applied\":1", body);
        Assert.Contains("\"skipped\":1", body);

        var line = await client.GetStringAsync($"/api/v1/lines/{lineId}");
        Assert.Contains("νεα, γραφη", line);
        Assert.Contains("reviewer-a", line);
    }

    [Fact]
    public async Task Line_text_csv_import_chains_editorial_rows_without_changing_current_diplomatic_text()
    {
        using var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "csv-editorial-chain");
        var projectId = await GetProjectIdAsync(client, "csv-editorial-chain");
        var entity = EntityId.Parse(projectId, EntityKind.Collection);
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<LeviathanText.Formats.IProjectStore>();
        var before = store.LoadProject(entity)!;
        var obj = Assert.Single(before.Objects);
        var original = Assert.Single(obj.Surfaces);
        var originalLine = Assert.Single(original.Lines, line => line.Id.ToString() == lineId);
        Assert.NotNull(originalLine.DiplomaticRevisionId);
        Assert.DoesNotContain(original.Revisions, revision => revision.Layer == TextLayer.L2Editorial);
        const string first = "πρῶτον";
        const string second = "δεύτερον";

        using var response = await client.PostAsJsonAsync($"/api/v1/projects/{projectId}/import-line-text", new
        {
            csvText = $"line_id,text\n{lineId},{first}\n{lineId},{second}\n",
            layer = "L2Editorial", authorId = "generated-editor",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((2, 0), (body.RootElement.GetProperty("applied").GetInt32(), body.RootElement.GetProperty("skipped").GetInt32()));

        var after = store.LoadProject(entity)!;
        var surface = Assert.Single(Assert.Single(after.Objects).Surfaces);
        var appended = surface.Revisions.Skip(original.Revisions.Count).ToArray();
        Assert.Equal(new[] { first, second }, appended.Select(revision => revision.Text));
        Assert.All(appended, revision =>
        {
            Assert.Equal(originalLine.Id, revision.ScopeId);
            Assert.Equal(TextLayer.L2Editorial, revision.Layer);
            Assert.Equal("generated-editor", revision.Author.Id);
        });
        Assert.Null(appended[0].ParentRevisionId);
        Assert.Equal(appended[0].Id, appended[1].ParentRevisionId);
        var expected = before with
        {
            Version = before.Version + 2,
            Objects = [obj with { Surfaces = [original with { Revisions = [.. original.Revisions, .. appended] }] }],
        };
        Assert.Equal(LeviathanText.Formats.NativeJson.Save(expected), LeviathanText.Formats.NativeJson.Save(after));
    }

    [Theory]
    [InlineData("unknown-layer")]
    [InlineData("91")]
    [InlineData("L0RawRecognition,L1Diplomatic")]
    public async Task Revision_history_refuses_unknown_explicit_layers(string layer)
    {
        using var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "history-invalid-layer-" + layer);
        using var response = await client.GetAsync($"/api/v1/lines/{lineId}/revisions?layer={Uri.EscapeDataString(layer)}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("stageContractViolation", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("layer", body.RootElement.GetProperty("scope").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?layer=l1diplomatic")]
    [InlineData("?layer=1")]
    public async Task Revision_history_keeps_default_and_defined_diplomatic_selection(string query)
    {
        using var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "history-valid-layer-" + query.Length);
        using var response = await client.GetAsync($"/api/v1/lines/{lineId}/revisions{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var revision = Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal("L1Diplomatic", revision.GetProperty("layer").GetString());
    }

    [Fact]
    public async Task EpiDoc_bootstrap_imports_l2_reference_lines_and_places_geometry()
    {
        var client = NewClient();
        var project = await (await client.PostAsJsonAsync("/api/v1/projects", new { name = "epidoc-e2e" }))
            .Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var dir = Path.Combine(Path.GetTempPath(), $"lt-epidoc-api-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var xml = Path.Combine(dir, "record.xml");
        await File.WriteAllTextAsync(xml, """
            <TEI xmlns="http://www.tei-c.org/ns/1.0">
              <facsimile><graphic n="screen" url="ISic001151.jpg"/></facsimile>
              <text><body><div type="edition" subtype="primary"><ab>
                <lb n="1"/>Ὀπετρηία Λητώι χαῖρε
                <lb n="2"/>χρηστὴ καὶ εὐσεβής
              </ab></div></body></text>
            </TEI>
            """);
        var image = Path.Combine(dir, "stone.png");
        using (var bitmap = new SkiaSharp.SKBitmap(240, 160))
        {
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            canvas.Clear(SkiaSharp.SKColors.LightGray);
            using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.Black };
            canvas.DrawRect(new SkiaSharp.SKRect(10, 30, 230, 55), paint);
            canvas.DrawRect(new SkiaSharp.SKRect(10, 90, 230, 115), paint);
            using var data = SkiaSharp.SKImage.FromBitmap(bitmap).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            using var stream = File.OpenWrite(image);
            data.SaveTo(stream);
        }

        try
        {
            var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-epidoc",
                new { documentPath = xml, imagePath = image, kind = "inscription-face" });
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
            using var importedJson = System.Text.Json.JsonDocument.Parse(await imported.Content.ReadAsStringAsync());
            var surfaceId = importedJson.RootElement.GetProperty("surfaceId").GetString()!;
            Assert.Equal(2, importedJson.RootElement.GetProperty("lineCount").GetInt32());

            var unplacedJson = await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/unplaced-lines");
            Assert.Contains("χρηστὴ", unplacedJson);
            using var unplaced = System.Text.Json.JsonDocument.Parse(unplacedJson);
            var lineId = unplaced.RootElement[0].GetProperty("lineId").GetString()!;

            var placed = await client.PutAsJsonAsync($"/api/v1/lines/{lineId}/geometry", new
            {
                polygon = new[]
                {
                    new { x = 10.0, y = 25.0 }, new { x = 230.0, y = 25.0 },
                    new { x = 230.0, y = 60.0 }, new { x = 10.0, y = 60.0 },
                },
                baseline = new[] { new { x = 10.0, y = 58.0 }, new { x = 230.0, y = 58.0 } },
            });
            Assert.Equal(HttpStatusCode.OK, placed.StatusCode);

            using var after = System.Text.Json.JsonDocument.Parse(
                await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/unplaced-lines"));
            Assert.Equal(1, after.RootElement.GetArrayLength());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Tei_import_creates_layered_lines_and_exports_the_image_link()
    {
        var client = NewClient();
        var project = await (await client.PostAsJsonAsync("/api/v1/projects", new { name = "tei-e2e" }))
            .Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var dir = Path.Combine(Path.GetTempPath(), $"lt-tei-api-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var xml = Path.Combine(dir, "record.xml");
        await File.WriteAllTextAsync(xml, """
            <TEI xmlns="http://www.tei-c.org/ns/1.0">
              <teiHeader><fileDesc><titleStmt><title>API TEI</title></titleStmt>
                <publicationStmt><p>x</p></publicationStmt></fileDesc></teiHeader>
              <facsimile><surface xml:id="source-surface"><graphic n="screen" url="source.jpg" width="640" height="480"/></surface></facsimile>
              <text><body><div type="edition"><ab><lb n="1"/>αβ<supplied reason="editorial">γ</supplied></ab></div></body></text>
            </TEI>
            """);
        var image = Path.Combine(dir, "page.png");
        using (var bitmap = new SkiaSharp.SKBitmap(240, 160))
        {
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            canvas.Clear(SkiaSharp.SKColors.LightGray);
            using var data = SkiaSharp.SKImage.FromBitmap(bitmap).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            using var stream = File.OpenWrite(image);
            data.SaveTo(stream);
        }

        try
        {
            var imported = await client.PostAsJsonAsync($"/api/v1/projects/{project!["id"]}/import-tei",
                new { documentPath = xml, imagePath = image, kind = "inscription-face" });
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
            using var importedJson = System.Text.Json.JsonDocument.Parse(await imported.Content.ReadAsStringAsync());
            var surfaceId = importedJson.RootElement.GetProperty("surfaceId").GetString()!;
            Assert.Equal(1, importedJson.RootElement.GetProperty("lineCount").GetInt32());
            Assert.Equal(1, importedJson.RootElement.GetProperty("l2Count").GetInt32());
            Assert.Equal(1, importedJson.RootElement.GetProperty("attachments").GetArrayLength());
            var attachmentId = importedJson.RootElement.GetProperty("attachments")[0]
                .GetProperty("id").GetString()!;
            var attachment = await client.GetAsync($"/api/v1/projects/{project["id"]}/attachments/{attachmentId}");
            Assert.Equal(HttpStatusCode.OK, attachment.StatusCode);
            Assert.Contains("<TEI", await attachment.Content.ReadAsStringAsync());

            var crosswalk = await client.GetStringAsync($"/api/v1/projects/{project["id"]}/crosswalk");
            Assert.Contains("tei:surfaceId=source-surface", crosswalk);
            Assert.Contains(surfaceId, crosswalk);
            var lineCrosswalk = await client.GetStringAsync(
                $"/api/v1/projects/{project["id"]}/crosswalk?lines=true");
            Assert.Contains("lineId,lineSourceId,lineNumber", lineCrosswalk);
            var integrity = await client.GetStringAsync($"/api/v1/projects/{project["id"]}/integrity");
            Assert.Contains("[", integrity);
            var overlap = await client.GetStringAsync($"/api/v1/projects/{project["id"]}/overlap");
            Assert.Contains("[", overlap);
            var overlapCsv = await client.GetStringAsync(
                $"/api/v1/projects/{project["id"]}/overlap?format=csv");
            Assert.Contains("kind,value,entities,note", overlapCsv);
            var integrityCsv = await client.GetStringAsync(
                $"/api/v1/projects/{project["id"]}/integrity?format=csv");
            Assert.Contains("code,scope,message", integrityCsv);

            var tei = await client.GetStringAsync($"/api/v1/projects/{project["id"]}/surfaces/{surfaceId}/tei");
            Assert.Contains("<facsimile>", tei);
            Assert.Contains("source.jpg", tei);
            Assert.Contains("n=\"1\"", tei);
            Assert.Contains("<supplied", tei);

            var reportJson = await client.GetStringAsync($"/api/v1/projects/{project["id"]}/surfaces/{surfaceId}/tei?report=true");
            Assert.Contains("\"lossReport\"", reportJson);
            Assert.Contains("\"format\":\"tei-p5-epidoc-bounded\"", reportJson);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Annotation_retraction_hides_it_from_active_views_and_is_audited_in_csv()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "retraction-e2e");

        var added = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/annotations", new
        {
            kind = "unclear",
            range = new { start = 1, end = 3 },
            description = "misread",
        });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        using var addedJson = System.Text.Json.JsonDocument.Parse(await added.Content.ReadAsStringAsync());
        var annotationId = addedJson.RootElement.GetProperty("annotationId").GetString()!;

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/annotations/{annotationId}/retract",
            new { reviewer = "reviewer-a", reason = "wrong span" })).StatusCode);
        Assert.DoesNotContain("misread", await client.GetStringAsync($"/api/v1/lines/{lineId}/annotations"));
        Assert.Contains("retracted", await client.GetStringAsync($"/api/v1/projects/{await GetProjectIdAsync(client, "retraction-e2e")}/annotations.csv"));

        var again = await client.PostAsJsonAsync($"/api/v1/annotations/{annotationId}/retract",
            new { reviewer = "reviewer-b" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
    }

    [Fact]
    public async Task Review_ledger_supports_double_review_correction_and_adjudication_export()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "review-e2e");
        var projectId = await GetProjectIdAsync(client, "review-e2e");

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/review",
            new { reviewer = "reviewer-a", outcome = "accept", note = "clear" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/review",
            new { reviewer = "reviewer-b", outcome = "dispute", note = "damaged" })).StatusCode);

        var line = await client.GetStringAsync($"/api/v1/lines/{lineId}");
        Assert.Contains("\"reviews\"", line);
        Assert.Contains("reviewer-b", line);
        Assert.Contains("dispute", line);

        var summary = await client.GetStringAsync($"/api/v1/projects/{projectId}/review-summary");
        Assert.Contains("\"needsAdjudication\":1", summary);
        Assert.Contains("\"doubleReviewedLines\":1", summary);

        var adjudication = await client.GetStringAsync($"/api/v1/projects/{projectId}/adjudication.csv");
        Assert.Contains(lineId, adjudication);
        Assert.Contains("reviewer-a=Accept", adjudication);

        var corrected = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/review",
            new { reviewer = "reviewer-c", outcome = "correct", correctionText = "νεα γραφη" });
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        using var correctedJson = System.Text.Json.JsonDocument.Parse(await corrected.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(correctedJson.RootElement.GetProperty("correctedRevisionId").GetString()));

        var afterCorrection = await client.GetStringAsync($"/api/v1/lines/{lineId}");
        Assert.Contains("νεα γραφη", afterCorrection);
        Assert.Contains("correct", afterCorrection);

        // A decision opened against the pre-correction revision is stale, not silently applied.
        using var afterJson = System.Text.Json.JsonDocument.Parse(afterCorrection);
        var staleRevision = afterJson.RootElement.GetProperty("history")[0].GetProperty("id").GetString();
        var stale = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/review",
            new { reviewer = "reviewer-a", outcome = "accept", revisionId = staleRevision });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("revisionConflict", await stale.Content.ReadAsStringAsync());

        // Wrong payloads are rejected.
        var invalid = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/review",
            new { reviewer = "reviewer-a", outcome = "correct" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
    }

    [Fact]
    public async Task Runs_can_be_listed_and_read()
    {
        var client = NewClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/runs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/runs/run-missing")).StatusCode);
    }

    [Fact]
    public async Task Jobs_listing_returns_records_and_filters_by_status()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "noop",
            ownerId = "listing-test",
            idempotencyKey = "listing-" + Guid.NewGuid().ToString("N"),
        });
        using var document = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var jobId = document.RootElement.GetProperty("id").GetString()!;

        var all = await client.GetAsync("/api/v1/jobs");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Contains(jobId, await all.Content.ReadAsStringAsync());

        var pending = await client.GetAsync("/api/v1/jobs?status=Pending");
        Assert.Equal(HttpStatusCode.OK, pending.StatusCode);
        Assert.Contains(jobId, await pending.Content.ReadAsStringAsync());

        var camel = await client.GetAsync("/api/v1/jobs?status=pending");
        Assert.Equal(HttpStatusCode.OK, camel.StatusCode);

        var invalid = await client.GetAsync("/api/v1/jobs?status=Sideways");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Contains("stageContractViolation", await invalid.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Project_search_supports_literal_and_base_modes()
    {
        var client = NewClient();
        await ImportFixtureAsync(client, "search-e2e");
        var projectId = await GetProjectIdAsync(client, "search-e2e");

        var literal = await client.GetAsync($"/api/v1/projects/{projectId}/search?q=νθρωπ");
        Assert.Equal(HttpStatusCode.OK, literal.StatusCode);
        Assert.Contains("\"totalHits\":1", await literal.Content.ReadAsStringAsync());

        var baseMode = await client.GetAsync($"/api/v1/projects/{projectId}/search?q=ΑΝΘΡ&mode=base");
        Assert.Equal(HttpStatusCode.OK, baseMode.StatusCode);
        Assert.Contains("\"totalHits\":1", await baseMode.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Project_search_can_limit_hits_to_current_diplomatic_text()
    {
        using var client = NewClient();
        var (projectId, lineId, _) = await ImportFixtureAsync(client, "current-search-e2e");
        var search = $"/api/v1/projects/{projectId}/search";
        var revisions = $"/api/v1/lines/{lineId}/revisions";
        const string query = "κῆρυξ";
        const string currentScope = "scope=current-diplomatic";

        using var written = await client.PostAsJsonAsync(revisions,
            new { layer = "L1Diplomatic", text = "📖" + query, authorId = "tester" });
        Assert.Equal(HttpStatusCode.OK, written.StatusCode);
        using var writtenBody = System.Text.Json.JsonDocument.Parse(await written.Content.ReadAsStringAsync());
        var revisionId = writtenBody.RootElement.GetProperty("revisionId").GetString();
        using var current = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(
            $"{search}?q=ΚΗΡΥΞ&mode=base&{currentScope}"));
        var hit = Assert.Single(current.RootElement.GetProperty("hits").EnumerateArray());
        Assert.Equal(revisionId, hit.GetProperty("revisionId").GetString());
        Assert.Equal(1, hit.GetProperty("match").GetProperty("start").GetInt32());
        Assert.Equal(6, hit.GetProperty("match").GetProperty("end").GetInt32());

        using var cleared = await client.PostAsJsonAsync(revisions,
            new { layer = "L1Diplomatic", text = "", authorId = "tester", parentRevisionId = revisionId });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Contains("\"totalHits\":0", await client.GetStringAsync($"{search}?q={query}&{currentScope}"));
        var history = await client.GetStringAsync($"{search}?q={query}");
        Assert.Contains("\"totalHits\":1", history);
        Assert.Equal(history, await client.GetStringAsync($"{search}?q={query}&scope=all-revisions"));
        using var invalid = await client.GetAsync($"{search}?q={query}&scope=all-collections");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
    }

    [Fact]
    public async Task Untranscribed_line_can_be_split_and_merged_back()
    {
        var client = NewClient();
        var (_, transcribedLine, surfaceId) = await ImportFixtureAsync(client, "split-merge-e2e");

        var created = await client.PostAsJsonAsync($"/api/v1/surfaces/{surfaceId}/lines", new
        {
            polygon = new[]
            {
                new { x = 10.0, y = 100.0 }, new { x = 190.0, y = 100.0 },
                new { x = 190.0, y = 160.0 }, new { x = 10.0, y = 160.0 },
            },
            baseline = new[] { new { x = 10.0, y = 158.0 }, new { x = 190.0, y = 158.0 } },
        });
        using var createdJson = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var lineId = createdJson.RootElement.GetProperty("lineId").GetString()!;

        var split = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/split", new { y = 130.0 });
        Assert.Equal(HttpStatusCode.OK, split.StatusCode);
        using var splitJson = System.Text.Json.JsonDocument.Parse(await split.Content.ReadAsStringAsync());
        var topId = splitJson.RootElement.GetProperty("topLineId").GetString()!;
        var bottomId = splitJson.RootElement.GetProperty("bottomLineId").GetString()!;

        var merged = await client.PostAsJsonAsync($"/api/v1/lines/{topId}/merge", new { otherLineId = bottomId });
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);

        // Transcribed lines are protected.
        var refused = await client.PostAsJsonAsync($"/api/v1/lines/{transcribedLine}/split", new { y = 45.0 });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
    }

    [Fact]
    public async Task Fragment_grouping_api_persists_and_crosswalks()
    {
        var client = NewClient();
        var (projectId, _, surfaceId) = await ImportFixtureAsync(client, "fragment-e2e");
        using var project = System.Text.Json.JsonDocument.Parse(
            await client.GetStringAsync($"/api/v1/projects/{projectId}"));
        var objectId = project.RootElement.GetProperty("objects")[0].GetProperty("id").GetString()!;

        var created = await client.PostAsJsonAsync(
            $"/api/v1/projects/{projectId}/objects/{objectId}/fragments",
            new { externalRefs = new Dictionary<string, string> { ["TM"] = "12345" },
                surfaceIds = new[] { surfaceId } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var fragmentId = createdJson.RootElement.GetProperty("id").GetString()!;

        var list = await client.GetStringAsync(
            $"/api/v1/projects/{projectId}/objects/{objectId}/fragments");
        Assert.Contains(fragmentId, list);
        Assert.Contains("TM", list);
        var bySurface = await client.GetStringAsync($"/api/v1/surfaces/{surfaceId}/fragments");
        Assert.Contains(fragmentId, bySurface);
        var surfaceCreated = await client.PostAsJsonAsync(
            $"/api/v1/surfaces/{surfaceId}/fragments",
            new { externalRefs = new Dictionary<string, string> { ["inventory"] = "inv-1" } });
        Assert.Equal(HttpStatusCode.Created, surfaceCreated.StatusCode);
        var crosswalk = await client.GetStringAsync(
            $"/api/v1/projects/{projectId}/crosswalk?fragments=true");
        Assert.Contains("fragmentId", crosswalk);
        Assert.Contains(fragmentId, crosswalk);
    }

    [Fact]
    public async Task Imported_ids_are_scoped_per_project_so_global_line_endpoints_are_unambiguous()
    {
        var client = NewClient();
        var (_, lineA, _) = await ImportFixtureAsync(client, "scoping-a");
        var (_, lineB, _) = await ImportFixtureAsync(client, "scoping-b");
        Assert.NotEqual(lineA, lineB); // document-local PAGE ids are namespaced per import

        var projectA = await GetProjectIdAsync(client, "scoping-a");
        var projectB = await GetProjectIdAsync(client, "scoping-b");

        // Mutating B's line must not leak into A.
        var appended = await client.PostAsJsonAsync($"/api/v1/lines/{lineB}/revisions",
            new { layer = "L1Diplomatic", text = "abc", authorId = "tester" });
        Assert.Equal(HttpStatusCode.OK, appended.StatusCode);

        var reportA = await client.GetStringAsync($"/api/v1/projects/{projectA}/profile-report");
        var reportB = await client.GetStringAsync($"/api/v1/projects/{projectB}/profile-report");
        Assert.Contains("\"flagged\":0", reportA);
        Assert.Contains("\"flagged\":1", reportB);
    }

    [Fact]
    public async Task Revision_merge_endpoint_combines_disjoint_edits_and_refuses_overlap()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "merge-e2e");

        var first = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/revisions",
            new { layer = "L1Diplomatic", text = "αβγ", authorId = "writer-a" });
        using var firstJson = System.Text.Json.JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var baseRevision = firstJson.RootElement.GetProperty("revisionId").GetString()!;

        var remote = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/revisions",
            new { layer = "L1Diplomatic", text = "αβΓ", authorId = "writer-b", parentRevisionId = baseRevision });
        Assert.Equal(HttpStatusCode.OK, remote.StatusCode);

        var merged = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/revisions",
            new { layer = "L1Diplomatic", text = "Αβγ", authorId = "writer-a", parentRevisionId = baseRevision, merge = true });
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        using var mergedJson = System.Text.Json.JsonDocument.Parse(await merged.Content.ReadAsStringAsync());
        Assert.True(mergedJson.RootElement.GetProperty("merged").GetBoolean());
        var mergedRevision = mergedJson.RootElement.GetProperty("revisionId").GetString()!;
        Assert.Contains("ΑβΓ", await client.GetStringAsync($"/api/v1/lines/{lineId}"));

        // A later overlapping edit against the same base must fail, not pick a winner.
        var conflict = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/revisions",
            new { layer = "L1Diplomatic", text = "αBδ", authorId = "writer-a", parentRevisionId = baseRevision, merge = true });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("revisionConflict", await conflict.Content.ReadAsStringAsync());
        Assert.NotEqual(mergedRevision, baseRevision);
    }

    [Fact]
    public async Task Profile_report_flags_latin_characters_without_rewriting_text()
    {
        var client = NewClient();
        var (_, lineId, _) = await ImportFixtureAsync(client, "profile-report-e2e");
        var projectId = await GetProjectIdAsync(client, "profile-report-e2e");

        var clean = await client.GetAsync($"/api/v1/projects/{projectId}/profile-report");
        Assert.Equal(HttpStatusCode.OK, clean.StatusCode);
        var cleanBody = await clean.Content.ReadAsStringAsync();
        Assert.Contains("greek-diplomatic-1.0-draft", cleanBody);
        Assert.Contains("\"flagged\":0", cleanBody);

        // Append a Latin-bearing L1 revision: reported, and the stored text is untouched.
        var appended = await client.PostAsJsonAsync($"/api/v1/lines/{lineId}/revisions",
            new { layer = "L1Diplomatic", text = "abc", authorId = "tester" });
        Assert.Equal(HttpStatusCode.OK, appended.StatusCode);

        var flagged = await client.GetAsync($"/api/v1/projects/{projectId}/profile-report");
        var flaggedBody = await flagged.Content.ReadAsStringAsync();
        Console.WriteLine("PROFILE BODY: " + flaggedBody);
        Assert.Contains("\"flagged\":1", flaggedBody);
        Assert.Contains("LatinLetter", await flagged.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Project_bundle_returns_a_zip_with_a_manifest()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "bundle-e2e" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var response = await client.GetAsync($"/api/v1/projects/{project!["id"]}/bundle");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'P', bytes[0]); // PK zip signature
        Assert.Equal((byte)'K', bytes[1]);
    }

    [Fact]
    public async Task Bulk_import_job_carries_project_and_source_directory()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/projects", new { name = "import-job" });
        var project = await created.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        var response = await client.PostAsJsonAsync("/api/v1/jobs", new
        {
            type = "import.dir",
            ownerId = "test",
            idempotencyKey = "import-dir-1",
            projectId = project!["id"],
            sourceDirectory = "/tmp/page-xml",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(project["id"], body);
        Assert.Contains("dir:/tmp/page-xml", body);
    }

    [Fact]
    public async Task Job_events_stream_replays_created_event()
    {
        var client = NewClient();
        var created = await client.PostAsJsonAsync("/api/v1/jobs", new { type = "pipeline.run", ownerId = "test", idempotencyKey = "sse-key" });
        var jobBody = await created.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        var jobId = jobBody!["id"].ToString()!;

        // The SSE stream stays open by design; only headers are asserted here.
        // Replay/live-delivery semantics are covered by JobEventBusTests.
        var stream = await client.GetAsync($"/api/v1/jobs/{jobId}/events", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, stream.StatusCode);
        Assert.Contains("text/event-stream", stream.Content.Headers.ContentType?.MediaType ?? "");
    }
}

/// <summary>Test host factory with an isolated store file, one stub provider and a seeded revision.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string SeedRevisionId { get; } = "rev-seedchain01";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"leviathan-api-{Guid.NewGuid():N}.db");
        builder.UseSetting("LeviathanText:StorePath", dbPath);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LeviathanText:AiProviders:0:ProviderId"] = "stub-provider",
                ["LeviathanText:AiProviders:0:Host"] = "Hosted",
                ["LeviathanText:AiProviders:0:Protocol"] = "OpenAiChatCompletions",
                ["LeviathanText:AiProviders:0:Endpoint"] = "http://localhost:1/v1",
                ["LeviathanText:AiProviders:0:ModelId"] = "stub-model",
                ["LeviathanText:AiProviders:0:CredentialEnvironmentVariable"] = "STUB_API_KEY",
            });
        });
    }
}
