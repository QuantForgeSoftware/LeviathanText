using System.Net;
using System.Net.Http.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeviathanText.Api.Tests;

public sealed class WorkspaceWriteCommitAuthorizationTests
{
    private const string AccountKey = "generated-revision-account-key";
    private const string BootstrapKey = "generated-revision-bootstrap-key";

    [Theory]
    [InlineData("revision", "rotate")]
    [InlineData("merge", "rotate")]
    [InlineData("revision", "remove-membership")]
    [InlineData("merge", "remove-membership")]
    [InlineData("revision", "replace-bootstrap")]
    [InlineData("merge", "replace-bootstrap")]
    [InlineData("revision", "readonly")]
    [InlineData("merge", "readonly")]
    [InlineData("revision", "account")]
    [InlineData("merge", "account")]
    [InlineData("revision", "bootstrap")]
    [InlineData("merge", "bootstrap")]
    [InlineData("revision", "local")]
    [InlineData("merge", "local")]
    [InlineData("annotate", "rotate")]
    [InlineData("retract", "rotate")]
    [InlineData("annotate", "remove-membership")]
    [InlineData("retract", "remove-membership")]
    [InlineData("annotate", "replace-bootstrap")]
    [InlineData("retract", "replace-bootstrap")]
    [InlineData("annotate", "readonly")]
    [InlineData("retract", "readonly")]
    [InlineData("annotate", "account")]
    [InlineData("retract", "account")]
    [InlineData("annotate", "bootstrap")]
    [InlineData("retract", "bootstrap")]
    [InlineData("annotate", "local")]
    [InlineData("retract", "local")]
    [InlineData("review", "downgrade")]
    [InlineData("correct", "downgrade")]
    [InlineData("review", "rotate")]
    [InlineData("correct", "rotate")]
    [InlineData("review", "remove-membership")]
    [InlineData("correct", "remove-membership")]
    [InlineData("review", "replace-bootstrap")]
    [InlineData("correct", "replace-bootstrap")]
    [InlineData("review", "readonly")]
    [InlineData("correct", "readonly")]
    [InlineData("review", "account")]
    [InlineData("correct", "account")]
    [InlineData("review", "admin")]
    [InlineData("correct", "admin")]
    [InlineData("review", "bootstrap")]
    [InlineData("correct", "bootstrap")]
    [InlineData("review", "local")]
    [InlineData("correct", "local")]
    [InlineData("scoped-correct", "downgrade")]
    [InlineData("scoped-correct", "rotate")]
    [InlineData("scoped-correct", "remove-membership")]
    [InlineData("scoped-correct", "readonly")]
    [InlineData("scoped-correct", "account")]
    [InlineData("geometry", "read-role")]
    [InlineData("line-orientation", "read-role")]
    [InlineData("region-orientation", "read-role")]
    [InlineData("geometry", "rotate")]
    [InlineData("line-orientation", "rotate")]
    [InlineData("region-orientation", "rotate")]
    [InlineData("geometry", "remove-membership")]
    [InlineData("line-orientation", "remove-membership")]
    [InlineData("region-orientation", "remove-membership")]
    [InlineData("geometry", "replace-bootstrap")]
    [InlineData("line-orientation", "replace-bootstrap")]
    [InlineData("region-orientation", "replace-bootstrap")]
    [InlineData("geometry", "readonly")]
    [InlineData("line-orientation", "readonly")]
    [InlineData("region-orientation", "readonly")]
    [InlineData("geometry", "account")]
    [InlineData("line-orientation", "account")]
    [InlineData("region-orientation", "account")]
    [InlineData("geometry", "bootstrap")]
    [InlineData("line-orientation", "bootstrap")]
    [InlineData("region-orientation", "bootstrap")]
    [InlineData("geometry", "local")]
    [InlineData("line-orientation", "local")]
    [InlineData("region-orientation", "local")]
    [InlineData("split", "rotate")]
    [InlineData("merge-lines", "rotate")]
    [InlineData("delete", "rotate")]
    [InlineData("restore", "rotate")]
    [InlineData("split", "remove-membership")]
    [InlineData("merge-lines", "remove-membership")]
    [InlineData("delete", "remove-membership")]
    [InlineData("restore", "remove-membership")]
    [InlineData("split", "read-role")]
    [InlineData("merge-lines", "read-role")]
    [InlineData("delete", "read-role")]
    [InlineData("restore", "read-role")]
    [InlineData("split", "account")]
    [InlineData("merge-lines", "account")]
    [InlineData("delete", "account")]
    [InlineData("restore", "account")]
    [InlineData("split", "bootstrap")]
    [InlineData("merge-lines", "bootstrap")]
    [InlineData("delete", "bootstrap")]
    [InlineData("restore", "bootstrap")]
    [InlineData("split", "local")]
    [InlineData("merge-lines", "local")]
    [InlineData("delete", "local")]
    [InlineData("restore", "local")]
    [InlineData("create-line", "rotate")]
    [InlineData("region-order", "rotate")]
    [InlineData("line-order", "rotate")]
    [InlineData("create-line", "remove-membership")]
    [InlineData("region-order", "remove-membership")]
    [InlineData("line-order", "remove-membership")]
    [InlineData("create-line", "read-role")]
    [InlineData("region-order", "read-role")]
    [InlineData("line-order", "read-role")]
    [InlineData("create-line", "account")]
    [InlineData("region-order", "account")]
    [InlineData("line-order", "account")]
    [InlineData("create-line", "bootstrap")]
    [InlineData("region-order", "bootstrap")]
    [InlineData("line-order", "bootstrap")]
    [InlineData("create-line", "local")]
    [InlineData("region-order", "local")]
    [InlineData("line-order", "local")]
    [InlineData("surface-fragment", "rotate")]
    [InlineData("object-fragment", "rotate")]
    [InlineData("surface-fragment", "remove-membership")]
    [InlineData("object-fragment", "remove-membership")]
    [InlineData("surface-fragment", "read-role")]
    [InlineData("object-fragment", "read-role")]
    [InlineData("surface-fragment", "account")]
    [InlineData("object-fragment", "account")]
    [InlineData("surface-fragment", "bootstrap")]
    [InlineData("object-fragment", "bootstrap")]
    [InlineData("surface-fragment", "local")]
    [InlineData("object-fragment", "local")]
    [InlineData("detect-layout", "rotate")]
    [InlineData("detect-layout", "remove-membership")]
    [InlineData("detect-layout", "read-role")]
    [InlineData("detect-layout", "readonly")]
    [InlineData("detect-layout", "replace-bootstrap")]
    [InlineData("detect-layout", "account")]
    [InlineData("detect-layout", "bootstrap")]
    [InlineData("detect-layout", "local")]
    public async Task Save_requires_current_write_access(string route, string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-revision-admission-");
        try
        {
            var local = change == "local";
            var isCorrection = route is "correct" or "scoped-correct";
            var isReview = route == "review" || isCorrection;
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var projectId = new EntityId(EntityKind.Collection, "generated-admission");
            var project = Project(projectId, route);
            string? imagePath = null;
            byte[]? imageBefore = null;
            if (route == "detect-layout")
            {
                imagePath = Path.Combine(directory.FullName, "generated-layout.png");
                project = WithLayoutFixture(project, imagePath);
                imageBefore = File.ReadAllBytes(imagePath);
                Assert.True(factory.Services.GetRequiredService<LayoutModelRegistry>().IsEmpty);
            }
            store.SaveProject(project);
            var isFragment = route is "surface-fragment" or "object-fragment";
            var decoyId = new EntityId(EntityKind.Collection, "generated-decoy");
            (string Name, string Contract, string Json, long Version)? decoyRow = null;
            if (isFragment)
            {
                var decoy = Project(decoyId);
                if (route == "surface-fragment")
                {
                    var obj = decoy.Objects[0];
                    decoy = decoy with
                    {
                        Objects = [obj with { Surfaces = [obj.Surfaces[0] with { Id = new EntityId(EntityKind.Surface, "generated-decoy") }] }],
                    };
                }
                store.SaveProject(decoy);
                decoyRow = ProjectRow(database, decoyId);
            }
            string? accountId = null;
            if (!local)
            {
                var role = change == "admin" ? UserRole.Admin : isReview ? UserRole.Reviewer : UserRole.Annotator;
                accountId = store.CreateUser("generated-revision", role, UserKeys.Hash(AccountKey)).Id;
                if (role != UserRole.Admin) store.AddProjectMember(projectId, accountId);
            }
            var before = store.LoadProject(projectId)!;
            var beforeRow = ProjectRow(database, projectId);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                var configuration = factory.Services.GetRequiredService<IConfiguration>();
                switch (change)
                {
                    case "read-role": ChangeRole(database, accountId!, UserRole.Annotator, UserRole.Reader); break;
                    case "downgrade": Downgrade(database, accountId!); break;
                    case "rotate": store.UpdateUserKey(accountId!, UserKeys.Hash("generated-rotated-key")); break;
                    case "remove-membership": store.RemoveProjectMember(projectId, accountId!); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                }
            };
            using var response = route switch
            {
                "detect-layout" => await client.PostAsJsonAsync("/api/v1/surfaces/surf-generated-admission/detect-layout", new { }),
                "surface-fragment" => await client.PostAsJsonAsync("/api/v1/surfaces/surf-generated-admission/fragments",
                    new { externalRefs = new Dictionary<string, string> { ["inventory"] = "generated" } }),
                "object-fragment" => await client.PostAsJsonAsync("/api/v1/projects/col-generated-admission/objects/obj-generated-admission/fragments",
                    new { surfaceIds = new[] { "surf-generated-admission" }, metadata = new Dictionary<string, string> { ["label"] = "generated" } }),
                "create-line" => await client.PostAsJsonAsync("/api/v1/surfaces/surf-generated-admission/lines", new
                {
                    regionId = "reg-generated-admission",
                    polygon = new[] { new PointD(1, 1), new PointD(8, 1), new PointD(8, 5), new PointD(1, 5) },
                    baseline = new[] { new PointD(2, 4), new PointD(7, 4) },
                }),
                "region-order" => await client.PutAsJsonAsync("/api/v1/surfaces/surf-generated-admission/reading-order", new
                {
                    regionIds = new[] { "reg-generated-second", "reg-generated-admission" },
                    expectedRegionIds = new[] { "reg-generated-admission", "reg-generated-second" },
                }),
                "line-order" => await client.PutAsJsonAsync("/api/v1/regions/reg-generated-admission/line-order", new
                {
                    lineIds = new[] { "ln-generated-second", "ln-generated-free", "ln-generated-admission" },
                    expectedLineIds = new[] { "ln-generated-admission", "ln-generated-free", "ln-generated-second" },
                }),
                "split" => await client.PostAsJsonAsync("/api/v1/lines/ln-generated-free/split", new { y = 6 }),
                "merge-lines" => await client.PostAsJsonAsync("/api/v1/lines/ln-generated-free/merge",
                    new { otherLineId = "ln-generated-second" }),
                "delete" => await client.DeleteAsync("/api/v1/lines/ln-generated-free"),
                "restore" => await client.PostAsJsonAsync("/api/v1/surfaces/surf-generated-admission/geometry-history/ge-generated/restore",
                    new { authorId = "generated-author" }),
                "geometry" => await client.PutAsJsonAsync("/api/v1/lines/ln-generated-admission/geometry", new
                {
                    polygon = new[] { new PointD(1, 1), new PointD(8, 1), new PointD(8, 5), new PointD(1, 5) },
                    baseline = new[] { new PointD(2, 4), new PointD(7, 4) },
                    expectedGeometry = new { polygon = Array.Empty<PointD>(), baseline = Array.Empty<PointD>() },
                }),
                "line-orientation" => await client.PutAsJsonAsync("/api/v1/lines/ln-generated-admission/orientation",
                    new { direction = "rtl", script = "Grek" }),
                "region-orientation" => await client.PutAsJsonAsync("/api/v1/regions/reg-generated-admission/orientation",
                    new { direction = "rtl", script = "Grek" }),
                "review" or "correct" or "scoped-correct" => await client.PostAsJsonAsync(
                    route == "scoped-correct"
                        ? $"/api/v1/projects/{projectId}/lines/ln-generated-admission/review"
                        : "/api/v1/lines/ln-generated-admission/review", new
                {
                    reviewer = "generated-author", outcome = isCorrection ? "correct" : "accept",
                    revisionId = "rev-generated-admission", correctionText = isCorrection ? "changed" : null,
                }),
                "annotate" => await client.PostAsJsonAsync("/api/v1/lines/ln-generated-admission/annotations", new
                {
                    id = "ann-generated-new", kind = "unclear", range = new { start = 0, end = 1 },
                    anchoredRevisionId = "rev-generated-admission",
                }),
                "retract" => await client.PostAsJsonAsync("/api/v1/annotations/ann-generated-existing/retract",
                    new { reviewer = "generated-author" }),
                _ => await client.PostAsJsonAsync("/api/v1/lines/ln-generated-admission/revisions", new
                {
                    layer = "l1Diplomatic", text = "changed", authorId = "generated-author",
                    parentRevisionId = "rev-generated-admission", merge = route == "merge",
                }),
            };
            Assert.Equal(1, entered);
            var after = store.LoadProject(projectId)!;
            if (isFragment) Assert.Equal(decoyRow, ProjectRow(database, decoyId));
            if (imagePath is not null) Assert.Equal(imageBefore, File.ReadAllBytes(imagePath));
            if (change is "account" or "admin" or "bootstrap" or "local")
            {
                Assert.Equal(route switch
                {
                    "delete" => HttpStatusCode.NoContent,
                    "create-line" or "surface-fragment" or "object-fragment" => HttpStatusCode.Created,
                    _ => HttpStatusCode.OK,
                }, response.StatusCode);
                Assert.Equal(before.Version + 1, after.Version);
                var surface = after.Objects[0].Surfaces[0];
                if (isReview)
                {
                    var decision = Assert.Single(surface.ReviewDecisions);
                    Assert.Equal(isCorrection ? ReviewOutcome.Correct : ReviewOutcome.Accept, decision.Outcome);
                    if (isCorrection) Assert.Contains(surface.Revisions, revision => revision.Text == "changed");
                    else Assert.Single(surface.Revisions);
                }
                else if (route == "detect-layout")
                {
                    Assert.Equal(LayoutSource.Automatic, Assert.Single(surface.Regions).LayoutSource);
                    using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    Assert.Equal(surface.Id.ToString(), json.RootElement.GetProperty("surfaceId").GetString());
                    Assert.Equal(surface.Lines.Count, json.RootElement.GetProperty("lineCount").GetInt32());
                    Assert.Equal("ProjectionProfileLayout", json.RootElement.GetProperty("method").GetString());
                }
                else if (isFragment)
                {
                    var fragment = Assert.Single(after.Objects[0].Fragments);
                    Assert.Equal("surf-generated-admission", Assert.Single(fragment.SurfaceIds).ToString());
                    using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    Assert.Equal(fragment.Id.ToString(), json.RootElement.GetProperty("id").GetString());
                    if (route == "object-fragment")
                    {
                        Assert.Equal("generated", fragment.Metadata["label"]);
                        Assert.Equal(after.Version, json.RootElement.GetProperty("version").GetInt64());
                        Assert.Equal($"/api/v1/projects/{projectId}/objects/{after.Objects[0].Id}/fragments/{fragment.Id}",
                            response.Headers.Location?.OriginalString);
                    }
                    else
                    {
                        Assert.Equal("generated", fragment.ExternalRefs["inventory"]);
                        Assert.Equal($"/api/v1/surfaces/surf-generated-admission/fragments/{fragment.Id}",
                            response.Headers.Location?.OriginalString);
                    }
                }
                else if (route == "create-line")
                {
                    var line = surface.Lines[1];
                    Assert.Equal(2, surface.Lines.Count);
                    Assert.Equal($"/api/v1/lines/{line.Id}", response.Headers.Location?.OriginalString);
                    Assert.Equal("reg-generated-admission", line.RegionId.ToString());
                    Assert.Equal(GeometryEditKind.LineAdded, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route == "region-order")
                {
                    Assert.Equal(new[] { "reg-generated-second", "reg-generated-admission" },
                        surface.Regions.OrderBy(region => region.ReadingOrderIndex).Select(region => region.Id.ToString()));
                    Assert.Equal(GeometryEditKind.RegionOrder, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route == "line-order")
                {
                    Assert.Equal(new[] { "ln-generated-second", "ln-generated-free", "ln-generated-admission" },
                        surface.Lines.Select(line => line.Id.ToString()));
                    Assert.Equal(GeometryEditKind.LineOrder, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route is "split" or "merge-lines" or "delete" or "restore")
                {
                    var expected = route switch
                    {
                        "split" => (4, 1, GeometryEditKind.LineSplit),
                        "merge-lines" => (2, 1, GeometryEditKind.LineMerged),
                        "delete" => (2, 1, GeometryEditKind.LineDeleted),
                        _ => (3, 2, GeometryEditKind.LineGeometry),
                    };
                    Assert.Equal(expected, (surface.Lines.Count, surface.GeometryEdits.Count, surface.GeometryEdits[^1].Kind));
                    if (route == "restore") Assert.Empty(surface.Lines[1].Polygon);
                }
                else if (route == "geometry")
                {
                    Assert.Equal(4, surface.Lines[0].Polygon.Count);
                    Assert.Equal(2, surface.Lines[0].Baseline.Count);
                    Assert.Equal(GeometryEditKind.LineGeometry, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route == "line-orientation")
                {
                    Assert.Equal(TextDirection.Rtl, surface.Lines[0].Direction);
                    Assert.Equal("Grek", surface.Lines[0].Script);
                    Assert.Equal(GeometryEditKind.LineOrientation, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route == "region-orientation")
                {
                    Assert.Equal(TextDirection.Rtl, surface.Regions[0].Direction);
                    Assert.Equal("Grek", surface.Regions[0].Script);
                    Assert.Equal(GeometryEditKind.RegionOrientation, Assert.Single(surface.GeometryEdits).Kind);
                }
                else if (route == "annotate") Assert.Contains(surface.Annotations, annotation => annotation.Id.ToString() == "ann-generated-new");
                else if (route == "retract") Assert.Equal("ann-generated-existing", Assert.Single(surface.AnnotationRetractions).AnnotationId.ToString());
                else Assert.Contains(surface.Revisions, revision => revision.Text == "changed");
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, before.Version, NativeJson.Save(before)),
                    (response.StatusCode, after.Version, NativeJson.Save(after)));
                Assert.Equal(beforeRow, ProjectRow(database, projectId));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("annotator")]
    [InlineData("reviewer")]
    [InlineData("admin")]
    [InlineData("bootstrap")]
    [InlineData("local")]
    [InlineData("rotate")]
    [InlineData("disable")]
    [InlineData("read-role")]
    [InlineData("replace-bootstrap")]
    [InlineData("readonly")]
    [InlineData("local-becomes-shared")]
    [InlineData("membership-disabled")]
    public async Task Create_checks_current_access_and_publishes_creator_membership(string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-project-create-");
        try
        {
            var local = change is "local" or "local-becomes-shared";
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var configuration = factory.Services.GetRequiredService<IConfiguration>();
            if (change == "membership-disabled") configuration["LeviathanText:Auth:ProjectMembership"] = "false";
            var role = change switch { "reviewer" => UserRole.Reviewer, "admin" => UserRole.Admin, _ => UserRole.Annotator };
            var accountId = local || bootstrap ? null : store.CreateUser("generated-creator", role, UserKeys.Hash(AccountKey)).Id;
            var decoyId = new EntityId(EntityKind.Collection, "generated-create-decoy");
            store.SaveProject(Project(decoyId));
            var decoy = ProjectRow(database, decoyId);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(accountId!, UserKeys.Hash("generated-rotated-key")); break;
                    case "disable": store.DisableUser(accountId!); break;
                    case "read-role": ChangeRole(database, accountId!, UserRole.Annotator, UserRole.Reader); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                    case "local-becomes-shared": store.CreateUser("generated-new-user", UserRole.Admin, UserKeys.Hash(AccountKey)); break;
                }
            };
            using var response = await client.PostAsJsonAsync("/api/v1/projects", new { name = "Generated creation" });
            Assert.Equal(1, entered);
            Assert.Equal(decoy, ProjectRow(database, decoyId));
            if (change is "annotator" or "reviewer" or "admin" or "bootstrap" or "local" or "membership-disabled")
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var id = EntityId.Parse(body.RootElement.GetProperty("id").GetString()!, EntityKind.Collection);
                Assert.Equal($"/api/v1/projects/{id}", response.Headers.Location?.OriginalString);
                Assert.Equal("Generated creation", body.RootElement.GetProperty("name").GetString());
                var saved = store.LoadProject(id)!;
                Assert.Equal(1L, saved.Version);
                Assert.Empty(saved.Objects);
                Assert.Equal(local ? [] : new[] { bootstrap ? "usr-bootstrap" : accountId! }, store.LoadProjectMembers(id));
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, 1, 0),
                    (response.StatusCode, store.ListProjects().Count, CountMemberships(database)));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public async Task Creator_membership_failure_leaves_no_project_or_membership()
    {
        var directory = Directory.CreateTempSubdirectory("lt-project-create-rollback-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local: false);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            store.CreateUser("generated-creator", UserRole.Annotator, UserKeys.Hash(AccountKey));
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TRIGGER generated_fail_creator_membership BEFORE INSERT ON project_members
                    BEGIN SELECT RAISE(ABORT, 'generated creator membership fault'); END;
                    """;
                command.ExecuteNonQuery();
            }
            using var response = await client.PostAsJsonAsync("/api/v1/projects", new { name = "Generated rollback" });
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal((0, 0), (store.ListProjects().Count, CountMemberships(database)));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void SQLite_project_creation_is_insert_only_and_checks_current_credential()
    {
        var directory = Directory.CreateTempSubdirectory("lt-create-collision-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            var key = UserKeys.Hash(AccountKey);
            var creator = store.CreateUser("generated-creator", UserRole.Annotator, key);
            var existing = new EntityId(EntityKind.Collection, "generated-create-collision");
            store.SaveProject(Project(existing));
            var before = ProjectRow(database, existing);
            var collision = Assert.Throws<LeviathanException>(() => store.CreateProjectAuthorized(
                Project(existing) with { Name = "Generated collision" }, creator.Id, key, bootstrap: false));
            Assert.Equal(ErrorCode.RevisionConflict, collision.Error.Code);
            Assert.Equal(before, ProjectRow(database, existing));
            Assert.Equal(0, CountMemberships(database));

            var fresh = new EntityId(EntityKind.Collection, "generated-create-fresh");
            var replacement = UserKeys.Hash("generated-replacement");
            store.UpdateUserKey(creator.Id, replacement);
            Assert.Throws<ProjectWriteAccessDeniedException>(() =>
                store.CreateProjectAuthorized(Project(fresh), creator.Id, key, bootstrap: false));
            Assert.Null(store.LoadProject(fresh));
            Assert.Equal(0, CountMemberships(database));
            Assert.Equal(1L, store.CreateProjectAuthorized(Project(fresh), creator.Id, replacement, bootstrap: false));
            Assert.Equal(new[] { creator.Id }, store.LoadProjectMembers(fresh));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static int CountMemberships(string database)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = database, Mode = SqliteOpenMode.ReadOnly }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM project_members";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("bootstrap")]
    [InlineData("local")]
    [InlineData("rotate")]
    [InlineData("disable")]
    [InlineData("downgrade")]
    [InlineData("replace-bootstrap")]
    [InlineData("readonly")]
    public async Task Delete_requires_current_admin_access(string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-project-delete-");
        try
        {
            var local = change == "local";
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var selected = new EntityId(EntityKind.Collection, "generated-delete");
            var decoy = new EntityId(EntityKind.Collection, "generated-decoy");
            store.SaveProject(Project(selected));
            store.SaveProject(Project(decoy));
            var accountId = local ? null : store.CreateUser("generated-admin", UserRole.Admin, UserKeys.Hash(AccountKey)).Id;
            store.AddProjectMember(selected, "usr-generated-dependent");
            var invite = store.CreateInvite(selected, UserRole.Annotator, "generated-invite-hash", DateTimeOffset.UtcNow.AddHours(1));
            var before = ProjectRow(database, selected);
            var decoyBefore = ProjectRow(database, decoy);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                var configuration = factory.Services.GetRequiredService<IConfiguration>();
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(accountId!, UserKeys.Hash("generated-rotated-key")); break;
                    case "disable": store.DisableUser(accountId!); break;
                    case "downgrade": ChangeRole(database, accountId!, UserRole.Admin, UserRole.Reviewer); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                }
            };
            using var response = await client.DeleteAsync($"/api/v1/projects/{selected}");
            Assert.Equal(1, entered);
            Assert.Equal(decoyBefore, ProjectRow(database, decoy));
            Assert.Equal(new[] { "usr-generated-dependent" }, store.LoadProjectMembers(selected));
            Assert.Equal(invite, Assert.Single(store.ListInvites(selected)));
            if (change is "admin" or "bootstrap" or "local")
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
                Assert.Null(store.LoadProject(selected));
                using var missing = await client.DeleteAsync($"/api/v1/projects/{selected}");
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, true), (response.StatusCode, store.LoadProject(selected) is not null));
                Assert.Equal(before, ProjectRow(database, selected));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void SQLite_delete_requires_current_admin_role_and_credential()
    {
        var directory = Directory.CreateTempSubdirectory("lt-delete-role-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            var keyHash = UserKeys.Hash(AccountKey);
            var account = store.CreateUser("generated-admin", UserRole.Admin, keyHash);
            var id = new EntityId(EntityKind.Collection, "generated-delete-role");
            store.SaveProject(Project(id));
            var before = ProjectRow(database, id);
            ChangeRole(database, account.Id, UserRole.Admin, UserRole.Reviewer);
            Assert.Throws<ProjectWriteAccessDeniedException>(() => store.DeleteProjectAuthorized(id, account.Id, keyHash));
            ChangeRole(database, account.Id, UserRole.Reviewer, UserRole.Admin);
            var replacement = UserKeys.Hash("generated-replacement");
            store.UpdateUserKey(account.Id, replacement);
            Assert.Throws<ProjectWriteAccessDeniedException>(() => store.DeleteProjectAuthorized(id, account.Id, keyHash));
            Assert.Throws<ProjectWriteAccessDeniedException>(() => store.DeleteProjectAuthorized(id, account.Id, null));
            Assert.Equal(before, ProjectRow(database, id));
            store.DeleteProjectAuthorized(id, account.Id, replacement);
            Assert.Null(store.LoadProject(id));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("bootstrap")]
    [InlineData("local")]
    [InlineData("rotate")]
    [InlineData("disable")]
    [InlineData("downgrade")]
    [InlineData("replace-bootstrap")]
    [InlineData("readonly")]
    public async Task Page_import_requires_current_admin_access(string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-page-commit-");
        try
        {
            var local = change == "local";
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var id = new EntityId(EntityKind.Collection, "generated-page");
            store.SaveProject(Project(id));
            var account = local || bootstrap ? null : store.CreateUser("generated-admin", UserRole.Admin, UserKeys.Hash(AccountKey));
            var before = ProjectRow(database, id);
            var path = Path.Combine(directory.FullName, "generated.page.xml");
            await File.WriteAllTextAsync(path, """
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="generated-absent.png" imageWidth="64" imageHeight="40">
                    <TextRegion id="region">
                      <Coords points="0,0 64,0 64,40 0,40"/>
                      <TextLine id="line">
                        <Coords points="1,3 45,3 45,12 1,12"/>
                        <Baseline points="1,10 45,10"/>
                        <TextEquiv><Unicode>Generated PAGE text</Unicode></TextEquiv>
                      </TextLine>
                    </TextRegion>
                  </Page>
                </PcGts>
                """);
            var xml = await File.ReadAllBytesAsync(path);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                var configuration = factory.Services.GetRequiredService<IConfiguration>();
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(account!.Id, UserKeys.Hash("generated-rotated-key")); break;
                    case "disable": store.DisableUser(account!.Id); break;
                    case "downgrade": ChangeRole(database, account!.Id, UserRole.Admin, UserRole.Reviewer); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                }
            };
            using var response = await client.PostAsJsonAsync($"/api/v1/projects/{id}/import-page", new { pageXmlPath = path });
            Assert.Equal(1, entered);
            Assert.Equal(xml, await File.ReadAllBytesAsync(path));
            if (change is "admin" or "bootstrap" or "local")
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var project = store.LoadProject(id)!;
                Assert.Equal(2L, project.Version);
                var imported = project.Objects[1];
                var surface = Assert.Single(imported.Surfaces);
                Assert.Single(surface.Lines);
                Assert.Equal("Generated PAGE text", Assert.Single(surface.Revisions).Text);
                Assert.Equal(System.Text.Encoding.UTF8.GetString(xml), Assert.Single(imported.Attachments).Content);
                using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal(imported.Id.ToString(), json.RootElement.GetProperty("objectId").GetString());
                Assert.Equal(surface.Id.ToString(), json.RootElement.GetProperty("surfaceId").GetString());
                Assert.Equal(1, json.RootElement.GetProperty("lineCount").GetInt32());
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, before), (response.StatusCode, ProjectRow(database, id)));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void SQLite_admin_save_refuses_current_reviewer_but_allows_ordinary_save()
    {
        var directory = Directory.CreateTempSubdirectory("lt-admin-save-role-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            var key = UserKeys.Hash(AccountKey);
            var account = store.CreateUser("generated-admin", UserRole.Admin, key);
            var id = new EntityId(EntityKind.Collection, "generated-admin-save");
            store.SaveProject(Project(id));
            var before = ProjectRow(database, id);
            var update = store.LoadProject(id)! with { Name = "Generated updated project" };
            ChangeRole(database, account.Id, UserRole.Admin, UserRole.Reviewer);
            Assert.Throws<ProjectWriteAccessDeniedException>(() => store.SaveProjectAdminAuthorized(update, account.Id, key));
            Assert.Equal(before, ProjectRow(database, id));
            Assert.Equal(2L, store.SaveProjectAuthorized(update, account.Id, false, key));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("import-tei", "admin")]
    [InlineData("import-epidoc", "admin")]
    [InlineData("import-tei", "bootstrap")]
    [InlineData("import-epidoc", "bootstrap")]
    [InlineData("import-tei", "local")]
    [InlineData("import-epidoc", "local")]
    [InlineData("import-tei", "rotate")]
    [InlineData("import-epidoc", "rotate")]
    [InlineData("import-tei", "disable")]
    [InlineData("import-epidoc", "disable")]
    [InlineData("import-tei", "downgrade")]
    [InlineData("import-epidoc", "downgrade")]
    [InlineData("import-tei", "replace-bootstrap")]
    [InlineData("import-epidoc", "replace-bootstrap")]
    [InlineData("import-tei", "readonly")]
    [InlineData("import-epidoc", "readonly")]
    public async Task Tei_family_import_requires_current_admin_access(string route, string change)
    {
        const string graphic = "https://generated.invalid/image.png";
        var directory = Directory.CreateTempSubdirectory("lt-tei-epidoc-commit-");
        try
        {
            var local = change == "local";
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var id = new EntityId(EntityKind.Collection, "generated-tei-family");
            store.SaveProject(Project(id));
            var account = local || bootstrap ? null : store.CreateUser("generated-admin", UserRole.Admin, UserKeys.Hash(AccountKey));
            var before = ProjectRow(database, id);
            var documentPath = Path.Combine(directory.FullName, "source.xml");
            var imagePath = Path.Combine(directory.FullName, "image.png");
            var source = $"""
                <TEI xmlns="http://www.tei-c.org/ns/1.0">
                  <facsimile><graphic n="screen" url="{graphic}"/></facsimile>
                  <text><body><div type="edition"><ab><lb n="1"/>Generated reading</ab></div></body></text>
                </TEI>
                """;
            await File.WriteAllTextAsync(documentPath, source);
            _ = WithLayoutFixture(Project(id), imagePath);
            var image = await File.ReadAllBytesAsync(imagePath);
            var document = await File.ReadAllBytesAsync(documentPath);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                var configuration = factory.Services.GetRequiredService<IConfiguration>();
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(account!.Id, UserKeys.Hash("generated-rotated-key")); break;
                    case "disable": store.DisableUser(account!.Id); break;
                    case "downgrade": ChangeRole(database, account!.Id, UserRole.Admin, UserRole.Reviewer); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                }
            };
            using var response = await client.PostAsJsonAsync($"/api/v1/projects/{id}/{route}", new { documentPath, imagePath });
            Assert.Equal(1, entered);
            Assert.Equal(document, await File.ReadAllBytesAsync(documentPath));
            Assert.Equal(image, await File.ReadAllBytesAsync(imagePath));
            if (change is "admin" or "bootstrap" or "local")
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var project = store.LoadProject(id)!;
                Assert.Equal(2L, project.Version);
                var imported = project.Objects[1];
                var surface = Assert.Single(imported.Surfaces);
                Assert.Single(surface.Lines);
                Assert.Equal("Generated reading", Assert.Single(surface.Revisions).Text);
                Assert.Equal(source, Assert.Single(imported.Attachments).Content);
                Assert.Equal(imagePath, Assert.Single(surface.Captures).ImageLocation);
                using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal(imported.Id.ToString(), json.RootElement.GetProperty("objectId").GetString());
                Assert.Equal(surface.Id.ToString(), json.RootElement.GetProperty("surfaceId").GetString());
                Assert.Equal(graphic, json.RootElement.GetProperty("imageUrl").GetString());

                if (route == "import-tei")
                {
                    var beforeDuplicate = ProjectRow(database, id);
                    factory.BeforeSave = () => entered++;
                    using var skipped = await client.PostAsJsonAsync($"/api/v1/projects/{id}/{route}", new
                    {
                        documentPath, imagePath = Path.Combine(directory.FullName, "missing.png"), skipDuplicate = true,
                    });
                    Assert.Equal(HttpStatusCode.OK, skipped.StatusCode);
                    using var duplicate = System.Text.Json.JsonDocument.Parse(await skipped.Content.ReadAsStringAsync());
                    Assert.True(duplicate.RootElement.GetProperty("skipped").GetBoolean());
                    Assert.Equal(imported.Id.ToString(), duplicate.RootElement.GetProperty("objectId").GetString());
                    Assert.Equal(surface.Id.ToString(), duplicate.RootElement.GetProperty("surfaceId").GetString());
                    Assert.Equal(1, entered);
                    Assert.Equal(beforeDuplicate, ProjectRow(database, id));
                    Assert.Equal(document, await File.ReadAllBytesAsync(documentPath));
                    Assert.Equal(image, await File.ReadAllBytesAsync(imagePath));
                }
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, before), (response.StatusCode, ProjectRow(database, id)));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("import-image", "admin")]
    [InlineData("import-legacy", "admin")]
    [InlineData("import-image", "bootstrap")]
    [InlineData("import-legacy", "bootstrap")]
    [InlineData("import-image", "local")]
    [InlineData("import-legacy", "local")]
    [InlineData("import-image", "rotate")]
    [InlineData("import-legacy", "rotate")]
    [InlineData("import-image", "disable")]
    [InlineData("import-legacy", "disable")]
    [InlineData("import-image", "downgrade")]
    [InlineData("import-legacy", "downgrade")]
    [InlineData("import-image", "replace-bootstrap")]
    [InlineData("import-legacy", "replace-bootstrap")]
    [InlineData("import-image", "readonly")]
    [InlineData("import-legacy", "readonly")]
    public async Task Image_and_legacy_import_require_current_admin_access(string route, string change)
    {
        var directory = Directory.CreateTempSubdirectory("lt-image-legacy-commit-");
        try
        {
            var local = change == "local";
            var bootstrap = change is "bootstrap" or "replace-bootstrap";
            var database = Path.Combine(directory.FullName, "store.db");
            using var factory = new Factory(database, local);
            using var client = factory.CreateClient();
            if (!local) client.DefaultRequestHeaders.Add("X-Api-Key", bootstrap ? BootstrapKey : AccountKey);
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<LocalStore>();
            var id = new EntityId(EntityKind.Collection, "generated-image-legacy");
            store.SaveProject(Project(id));
            var account = local || bootstrap ? null : store.CreateUser("generated-admin", UserRole.Admin, UserKeys.Hash(AccountKey));
            var before = ProjectRow(database, id);
            var documentPath = Path.Combine(directory.FullName, "source.xml");
            var imagePath = Path.Combine(directory.FullName, "image.png");
            const string source = """
                <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
                  <Layout><Page WIDTH="64" HEIGHT="40"><PrintSpace>
                    <TextBlock ID="b1"><TextLine ID="l1">
                      <Shape><Polygon POINTS="1,3 45,3 45,12 1,12"/></Shape>
                      <String CONTENT="Generated reading"/>
                    </TextLine></TextBlock>
                  </PrintSpace></Page></Layout>
                </alto>
                """;
            await File.WriteAllTextAsync(documentPath, source);
            _ = WithLayoutFixture(Project(id), imagePath);
            var image = await File.ReadAllBytesAsync(imagePath);
            var document = await File.ReadAllBytesAsync(documentPath);
            var entered = 0;
            factory.BeforeSave = () =>
            {
                entered++;
                var configuration = factory.Services.GetRequiredService<IConfiguration>();
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(account!.Id, UserKeys.Hash("generated-rotated-key")); break;
                    case "disable": store.DisableUser(account!.Id); break;
                    case "downgrade": ChangeRole(database, account!.Id, UserRole.Admin, UserRole.Reviewer); break;
                    case "replace-bootstrap": configuration["LeviathanText:Auth:ApiKey"] = "generated-new-bootstrap"; break;
                    case "readonly": configuration["LeviathanText:Auth:ReadOnly"] = "true"; break;
                }
            };
            using var response = await client.PostAsJsonAsync($"/api/v1/projects/{id}/{route}", new { documentPath, imagePath, format = "alto" });
            Assert.Equal(1, entered);
            Assert.Equal(document, await File.ReadAllBytesAsync(documentPath));
            Assert.Equal(image, await File.ReadAllBytesAsync(imagePath));
            if (change is "admin" or "bootstrap" or "local")
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var project = store.LoadProject(id)!;
                Assert.Equal(2L, project.Version);
                var imported = project.Objects[1];
                var surface = Assert.Single(imported.Surfaces);
                var capture = Assert.Single(surface.Captures);
                Assert.Equal(imagePath, capture.ImageLocation);
                Assert.Equal((64, 40), (capture.WidthPx, capture.HeightPx));
                using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal(imported.Id.ToString(), json.RootElement.GetProperty("objectId").GetString());
                Assert.Equal(surface.Id.ToString(), json.RootElement.GetProperty("surfaceId").GetString());
                if (route == "import-image")
                {
                    Assert.Empty(surface.Regions);
                    Assert.Empty(surface.Lines);
                    Assert.Empty(imported.Attachments);
                    Assert.Equal(capture.Id.ToString(), json.RootElement.GetProperty("captureId").GetString());
                }
                else
                {
                    Assert.Single(surface.Lines);
                    Assert.Equal("Generated reading", Assert.Single(surface.Revisions).Text);
                    Assert.Equal(source, Assert.Single(imported.Attachments).Content);
                    Assert.Equal(1, json.RootElement.GetProperty("lineCount").GetInt32());
                }

                var unchanged = ProjectRow(database, id);
                using var relative = await client.PostAsJsonAsync($"/api/v1/projects/{id}/{route}",
                    new { documentPath, imagePath = "relative.png", format = "alto" });
                Assert.Equal(HttpStatusCode.BadRequest, relative.StatusCode);
                using var missing = await client.PostAsJsonAsync($"/api/v1/projects/{id}/{route}",
                    new { documentPath, imagePath = Path.Combine(directory.FullName, "missing.png"), format = "alto" });
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
                Assert.Equal(1, entered);
                Assert.Equal(unchanged, ProjectRow(database, id));
            }
            else
            {
                Assert.Equal((HttpStatusCode.Forbidden, before), (response.StatusCode, ProjectRow(database, id)));
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void SQLite_requires_review_role_only_when_requested()
    {
        var directory = Directory.CreateTempSubdirectory("lt-review-role-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            using var store = new LocalStore(database);
            var keyHash = UserKeys.Hash(AccountKey);
            var reviewer = store.CreateUser("generated-reviewer", UserRole.Reviewer, keyHash);
            var id = new EntityId(EntityKind.Collection, "generated-review-role");
            store.SaveProject(Project(id));
            store.AddProjectMember(id, reviewer.Id);
            var before = store.LoadProject(id)!;
            var candidate = before with { Name = "Generated change" };
            Downgrade(database, reviewer.Id);

            Assert.Throws<ProjectWriteAccessDeniedException>(() =>
                store.SaveProjectAuthorized(candidate, reviewer.Id, true, keyHash, requireReviewer: true));
            var afterRefusal = store.LoadProject(id)!;
            Assert.Equal(before.Version, afterRefusal.Version);
            Assert.Equal(NativeJson.Save(before), NativeJson.Save(afterRefusal));
            Assert.Equal(before.Version + 1, store.SaveProjectAuthorized(candidate, reviewer.Id, true, keyHash));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("account", 1, "rotate")]
    [InlineData("account", 2, "remove-membership")]
    [InlineData("account", 2, "read-role")]
    [InlineData("account", 0, "")]
    [InlineData("bootstrap", 0, "")]
    [InlineData("local", 0, "")]
    public async Task Csv_text_import_stops_on_commit_authorization_loss(string access, int denyAt, string change)
    {
        var root = Directory.CreateTempSubdirectory("lt-csv-commit-auth-");
        try
        {
            var database = Path.Combine(root.FullName, "store.db");
            using var factory = new Factory(database, access == "local");
            using var client = factory.CreateClient();
            if (access != "local")
                client.DefaultRequestHeaders.Add("X-Api-Key", access == "bootstrap" ? BootstrapKey : AccountKey);
            using var store = new LocalStore(database);
            EntityId projectId = new(EntityKind.Collection, "generated-csv");
            store.SaveProject(Project(projectId));
            string? accountId = null;
            if (access == "account")
            {
                accountId = store.CreateUser("generated-csv", UserRole.Annotator, UserKeys.Hash(AccountKey)).Id;
                store.AddProjectMember(projectId, accountId);
            }
            var original = ProjectRow(database, projectId);
            var atDenial = original;
            int attempts = 0;
            void BeforeSave()
            {
                factory.BeforeSave = BeforeSave;
                if (++attempts != denyAt) return;
                atDenial = ProjectRow(database, projectId);
                switch (change)
                {
                    case "rotate": store.UpdateUserKey(accountId!, UserKeys.Hash("generated-rotated-key")); break;
                    case "remove-membership": store.RemoveProjectMember(projectId, accountId!); break;
                    case "read-role": ChangeRole(database, accountId!, UserRole.Annotator, UserRole.Reader); break;
                }
            }
            factory.BeforeSave = BeforeSave;
            const string csv = "line_id,text\nmalformed\nln-generated-admission,first\nln-generated-admission,second\n\nln-generated-admission,third\nshort";
            using var response = await client.PostAsJsonAsync($"/api/v1/projects/{projectId}/import-line-text",
                new { csvText = csv, layer = "L1Diplomatic", authorId = "generated CSV author" });
            var current = ProjectRow(database, projectId);
            int committed = denyAt == 0 ? 3 : denyAt - 1;
            var status = denyAt == 1 ? HttpStatusCode.Forbidden : HttpStatusCode.OK;
            Assert.True(response.StatusCode == status && attempts == (denyAt == 0 ? 3 : denyAt)
                && current.Version == original.Version + committed,
                $"Expected {status}, {committed} commits and {(denyAt == 0 ? 3 : denyAt)} attempts. "
                + $"Actual {response.StatusCode}, {current.Version - original.Version} commits and {attempts} attempts.");
            if (denyAt > 0) Assert.Equal(atDenial, current);

            using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var json = body.RootElement;
            if (denyAt == 1)
            {
                Assert.Equal(original, current);
                Assert.Equal("forbidden", json.GetProperty("code").GetString());
                Assert.False(json.TryGetProperty("rows", out _));
                return;
            }
            Assert.Equal(committed, json.GetProperty("applied").GetInt32());
            Assert.Equal(denyAt == 2 ? 1 : 2, json.GetProperty("skipped").GetInt32());
            var rows = json.GetProperty("rows").EnumerateArray().ToArray();
            Assert.Equal(denyAt == 2 ? 2 : 5, rows.Length);
            Assert.Equal("row has too few columns", rows[0].GetProperty("reason").GetString());
            Assert.True(rows[1].GetProperty("applied").GetBoolean());
            if (denyAt == 2)
            {
                Assert.True(json.GetProperty("stopped").GetBoolean());
                Assert.Equal("write_access_lost", json.GetProperty("stopReason").GetString());
                Assert.Equal(4, json.GetProperty("stoppedAtRow").GetInt32());
                Assert.Equal(2, json.GetProperty("unattempted").GetInt32());
            }
            else
            {
                Assert.Equal(new[] { "applied", "skipped", "rows" }, json.EnumerateObject().Select(property => property.Name));
            }
            var beforeSurface = NativeJson.Load(original.Json).Objects[0].Surfaces[0];
            var afterSurface = NativeJson.Load(current.Json).Objects[0].Surfaces[0];
            var appended = afterSurface.Revisions.Skip(beforeSurface.Revisions.Count).ToArray();
            Assert.Equal(new[] { "first", "second", "third" }.Take(committed), appended.Select(revision => revision.Text));
            Assert.All(appended, revision => Assert.Equal("generated CSV author", revision.Author.Id));
            Assert.Equal(beforeSurface.Lines[0].DiplomaticRevisionId, appended[0].ParentRevisionId);
            Assert.Equal(appended[^1].Id, afterSurface.Lines[0].DiplomaticRevisionId);
            Assert.Equal(appended[0].Id.ToString(), rows[1].GetProperty("reason").GetString());
        }
        finally { root.Delete(recursive: true); }
    }

    private static void Downgrade(string database, string accountId) =>
        ChangeRole(database, accountId, UserRole.Reviewer, UserRole.Annotator);

    private static void ChangeRole(string database, string accountId, UserRole from, UserRole to)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE users SET role = $to WHERE id = $id AND role = $from";
        command.Parameters.AddWithValue("$id", accountId);
        command.Parameters.AddWithValue("$from", from.ToString());
        command.Parameters.AddWithValue("$to", to.ToString());
        Assert.Equal(1, command.ExecuteNonQuery());
    }

    private static (string Name, string Contract, string Json, long Version) ProjectRow(string database, EntityId id)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = database, Mode = SqliteOpenMode.ReadOnly }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, contract_version, json, version FROM projects WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString());
        using var row = command.ExecuteReader();
        Assert.True(row.Read());
        return (row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt64(3));
    }

    private static NativeProject Project(EntityId id, string? route = null)
    {
        EntityId regionId = new(EntityKind.Region, "generated-admission");
        EntityId lineId = new(EntityKind.Line, "generated-admission");
        EntityId revisionId = new(EntityKind.TranscriptionRevision, "generated-admission");
        var freeId = new EntityId(EntityKind.Line, "generated-free");
        var lines = new List<NativeLine> { new() { Id = lineId, RegionId = regionId, FrameRef = default, DiplomaticRevisionId = revisionId } };
        if (route is "split" or "merge-lines" or "delete" or "restore" or "line-order")
        {
            var free = new NativeLine
            {
                Id = freeId, RegionId = regionId, FrameRef = default,
                Polygon = [new PointD(1, 1), new PointD(9, 1), new PointD(9, 11), new PointD(1, 11)],
            };
            lines.Add(free);
            lines.Add(free with { Id = new EntityId(EntityKind.Line, "generated-second") });
        }
        var regions = new List<NativeRegion> { new() { Id = regionId, FrameRef = default } };
        if (route == "region-order")
            regions.Add(new NativeRegion { Id = new EntityId(EntityKind.Region, "generated-second"), FrameRef = default });
        return new NativeProject
        {
            Id = id, Name = "Generated admission fixture", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated-admission"), Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated-admission"), Kind = "generated", Captures = [],
                    Regions = regions,
                    Lines = lines,
                    GeometryEdits = route == "restore" ? [new GeometryEdit
                    {
                        Id = "ge-generated", Kind = GeometryEditKind.LineGeometry, Author = "generated",
                        LineId = freeId, At = DateTimeOffset.UnixEpoch, Before = "{\"polygon\":[],\"baseline\":[]}",
                    }] : [],
                    Annotations = [new Annotation
                    {
                        Id = new EntityId(EntityKind.Annotation, "generated-existing"),
                        Kind = AnnotationKind.Unclear, AnchoredRevisionId = revisionId, Range = new ScalarRange(0, 1),
                    }],
                    Revisions = [new TextRevision { Id = revisionId, ScopeId = lineId, Layer = TextLayer.L1Diplomatic,
                        Text = "abcde", Author = new AgentRef { Id = "generated-source", IsModel = false }, CreatedAt = DateTimeOffset.UnixEpoch }],
                }],
            }],
        };
    }

    private static NativeProject WithLayoutFixture(NativeProject project, string path)
    {
        using var bitmap = new SkiaSharp.SKBitmap(64, 40);
        using var canvas = new SkiaSharp.SKCanvas(bitmap);
        using var ink = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.Black };
        canvas.Clear(SkiaSharp.SKColors.White);
        canvas.DrawRect(8, 8, 48, 6, ink);
        canvas.DrawRect(8, 24, 48, 6, ink);
        using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, png.ToArray());
        var id = new EntityId(EntityKind.Capture, "generated-layout");
        var capture = new NativeCapture
        {
            Id = id, ImageLocation = path, WidthPx = bitmap.Width, HeightPx = bitmap.Height,
            Frame = new CoordinateFrame
            {
                ImageRef = id,
                ImageChecksum = new Checksum
                {
                    Algorithm = "sha256",
                    Digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant(),
                },
            },
        };
        var obj = project.Objects[0];
        var surface = new NativeSurface
        {
            Id = obj.Surfaces[0].Id, Kind = "generated", Captures = [capture], Regions = [], Lines = [],
        };
        return project with { Objects = [obj with { Surfaces = [surface] }] };
    }

    private sealed class BeforeSaveStore(IProjectStore inner, Action beforeSave) : IProjectStore
    {
        public NativeProject? LoadProject(EntityId id) => inner.LoadProject(id);
        public IReadOnlyList<(EntityId Id, string Name)> ListProjects() => inner.ListProjects();
        public long SaveProject(NativeProject project) { beforeSave(); return inner.SaveProject(project); }
        public void DeleteProject(EntityId id) { beforeSave(); inner.DeleteProject(id); }
    }

    private sealed class Factory(string path, bool local) : WebApplicationFactory<Program>
    {
        public Action? BeforeSave;
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("LeviathanText:StorePath", path);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LeviathanText:Auth:ApiKey"] = local ? "" : BootstrapKey,
                ["LeviathanText:Auth:ProjectMembership"] = "true",
                ["LeviathanText:Auth:ReadOnly"] = "false",
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<LayoutModelRegistry>();
                services.AddSingleton(_ => new LayoutModelRegistry(new ConfigurationBuilder().Build(),
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<LayoutModelRegistry>.Instance));
                services.RemoveAll<IProjectStore>();
                services.AddScoped<IProjectStore>(sp => new BeforeSaveStore(
                    sp.GetRequiredService<RequestProjectStore>(), () => Interlocked.Exchange(ref BeforeSave, null)?.Invoke()));
            });
        }
    }
}
