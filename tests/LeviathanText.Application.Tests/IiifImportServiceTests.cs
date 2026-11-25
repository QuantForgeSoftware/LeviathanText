using LeviathanText.Application;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

/// <summary>
/// Bounded IIIF import through the Application layer, using the real I.Sicily manifest
/// fixture. Views stay separate captures; attribution is preserved; nothing is fetched.
/// </summary>
public sealed class IiifImportServiceTests
{
    private static string FixturePath =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "isic001151.manifest.json");

    [Fact]
    public void Generated_manifest_preserves_canvas_identity_for_each_persisted_capture()
    {
        const string manifestJson = """
            {
              "@context": "https://iiif.io/api/presentation/3/context.json",
              "id": "https://generated.invalid/manifest",
              "type": "Manifest",
              "label": { "none": ["Generated — Ἐπιγραφή"] },
              "requiredStatement": { "label": { "en": ["Attribution"] }, "value": { "en": ["Generated attribution"] } },
              "items": [
                { "id": "https://generated.invalid/canvas/recto", "type": "Canvas", "items": [
                  { "id": "https://generated.invalid/page/recto", "type": "AnnotationPage", "items": [
                    { "id": "https://generated.invalid/annotation/recto", "type": "Annotation", "motivation": "painting",
                      "target": "https://generated.invalid/canvas/recto", "body": { "id": "https://generated.invalid/recto.png", "type": "Image" } }
                  ] }
                ] },
                { "id": "https://generated.invalid/canvas/verso", "type": "Canvas", "items": [
                  { "id": "https://generated.invalid/page/verso", "type": "AnnotationPage", "items": [
                    { "id": "https://generated.invalid/annotation/verso", "type": "Annotation", "motivation": "painting",
                      "target": "https://generated.invalid/canvas/verso", "body": { "id": "https://generated.invalid/verso.png", "type": "Image" } }
                  ] }
                ] }
              ]
            }
            """;
        var directory = Directory.CreateTempSubdirectory("lt-iiif-canvas-identity-");
        try
        {
            var path = Path.Combine(directory.FullName, "manifest.json");
            File.WriteAllText(path, manifestJson);
            using var store = new LeviathanText.Infrastructure.LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var project = projects.Create("Generated IIIF canvas views");
            var (_, manifest, warnings) = new InterchangeService(projects).ImportIiif(project, path);
            Assert.Empty(warnings);
            var persisted = projects.Load(project.Id);
            Assert.Equal(2L, persisted.Version);
            var obj = Assert.Single(persisted.Objects);
            Assert.Equal(manifest.ManifestId, obj.ExternalRefs["iiif-manifest"]);
            Assert.Equal("Generated — Ἐπιγραφή", manifest.ManifestLabel);
            Assert.Equal(manifest.ManifestLabel, obj.Metadata.GetValueOrDefault("iiif:label"));
            var surface = Assert.Single(obj.Surfaces);
            Assert.Equal(2, surface.Captures.Count);
            var expected = manifest.Canvases.Select(canvas => canvas.CanvasId);
            Assert.Equal(expected, surface.Captures.Select(capture => surface.ExternalRefs.GetValueOrDefault($"iiif:canvas:{capture.Id}")));
            Assert.Equal(manifest.Canvases.Select(canvas => Assert.Single(canvas.Images).ImageUrl),
                surface.Captures.Select(capture => capture.ImageLocation));
            Assert.All(surface.Captures, capture =>
            {
                Assert.Equal(capture.Id, capture.Frame.ImageRef);
                Assert.Equal("Generated attribution", capture.RightsEvidenceRef);
            });
            var canonical = NativeJson.Save(persisted);
            var bundle = Path.Combine(directory.FullName, "generated.zip");
            ProjectBundle.Export(persisted, bundle);
            using var archive = System.IO.Compression.ZipFile.OpenRead(bundle);
            using var reader = new StreamReader(archive.GetEntry("project.json")!.Open());
            Assert.Equal(canonical, reader.ReadToEnd());
            using var crosswalk = new StreamReader(archive.GetEntry("crosswalk.csv")!.Open());
            var csv = crosswalk.ReadToEnd();
            foreach (var capture in surface.Captures)
                Assert.Contains($"iiif:canvas:{capture.Id}={surface.ExternalRefs[$"iiif:canvas:{capture.Id}"]}", csv);
            Assert.Equal(manifestJson, File.ReadAllText(path));
            Assert.Equal(canonical, NativeJson.Save(projects.Load(project.Id)));

            var mirror = Path.Combine(directory.FullName, "mirror.json");
            var mirrorJson = manifestJson.Replace("https://generated.invalid/manifest",
                "https://generated.invalid/mirror-manifest", StringComparison.Ordinal);
            File.WriteAllText(mirror, mirrorJson);
            _ = new InterchangeService(projects).ImportIiif(persisted, mirror);
            var both = projects.Load(project.Id);
            var canonicalBoth = NativeJson.Save(both);
            var overlap = CorpusOverlap.Audit(both);
            Assert.Equal(expected.Order(StringComparer.Ordinal),
                overlap.Where(row => row.Kind == "iiif-canvas-id").Select(row => row.Value).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(overlap, row => row.Kind is "external-ref" or "image-checksum");
            Assert.All(both.Objects, item => Assert.Equal(manifest.ManifestLabel, item.Metadata["iiif:label"]));
            Assert.Equal(3L, both.Version);
            Assert.Equal(canonicalBoth, NativeJson.Save(projects.Load(project.Id)));
            Assert.Equal(mirrorJson, File.ReadAllText(mirror));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Generated_manifest_without_canvas_id_keeps_existing_no_import_behavior()
    {
        var directory = Directory.CreateTempSubdirectory("lt-iiif-missing-canvas-id-");
        try
        {
            var path = Path.Combine(directory.FullName, "manifest.json");
            const string json = """
                {
                  "@context": "https://iiif.io/api/presentation/3/context.json", "type": "Manifest",
                  "items": [{ "type": "Canvas", "items": [{ "items": [
                    { "body": { "id": "https://generated.invalid/unbound.png", "type": "Image" } }
                  ] }] }]
                }
                """;
            File.WriteAllText(path, json);
            using var store = new LeviathanText.Infrastructure.LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var project = projects.Create("Generated missing canvas ID");
            var (imported, manifest, warnings) = new InterchangeService(projects).ImportIiif(project, path);
            Assert.Empty(manifest.Canvases);
            var surface = Assert.Single(imported.Surfaces);
            Assert.Empty(surface.Captures);
            Assert.Empty(surface.ExternalRefs);
            Assert.NotEmpty(warnings);
            Assert.Equal(NativeJson.Save(project), NativeJson.Save(projects.Load(project.Id)));
            Assert.Equal(json, File.ReadAllText(path));
        }
        finally { directory.Delete(recursive: true); }
    }

    [SkippableFact]
    public void Manifest_imports_as_one_object_with_separate_capture_per_view()
    {
        Skip.IfNot(File.Exists(FixturePath), "manifest fixture missing");

        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var project = projects.Create("iiif-application-test");
        var interchange = new InterchangeService(projects);

        var (imported, manifest, warnings) = interchange.ImportIiif(project, FixturePath);

        var surface = Assert.Single(imported.Surfaces);
        Assert.True(surface.Captures.Count >= 4, $"expected multiple views, got {surface.Captures.Count}");
        Assert.All(surface.Captures, c => Assert.Contains("cantaloupe.classics.ox.ac.uk", c.ImageLocation));
        Assert.All(surface.Captures, c => Assert.Equal(manifest.RightsStatement, c.RightsEvidenceRef));
        Assert.Contains("Photo J. Prag", manifest.RightsStatement);
        Assert.Contains("iiif-manifest", imported.ExternalRefs.Keys);

        // Views are NOT coordinate-merged: each capture is its own frame.
        Assert.Equal(surface.Captures.Count, surface.Captures.Select(c => c.Frame.ImageRef).Distinct().Count());
        Assert.Empty(warnings);

        // Persisted: reload finds the object.
        var reloaded = projects.Load(project.Id);
        Assert.Single(reloaded.Objects);
    }

    [SkippableFact]
    public void Manifest_without_canvases_imports_nothing_and_warns()
    {
        Skip.IfNot(File.Exists(FixturePath), "manifest fixture missing");
        var emptyManifest = Path.Combine(Path.GetTempPath(), $"empty-{Guid.NewGuid():N}.json");
        File.WriteAllText(emptyManifest, """{"@context":"http://iiif.io/api/presentation/3/context.json","id":"x","type":"Manifest","items":[]}""");

        try
        {
            var store = new InMemoryStore();
            var projects = new ProjectService(store);
            var project = projects.Create("iiif-empty-test");
            var (imported, _, warnings) = new InterchangeService(projects).ImportIiif(project, emptyManifest);

            Assert.Empty(imported.Surfaces[0].Captures);
            Assert.NotEmpty(warnings);
            Assert.Empty(projects.Load(project.Id).Objects); // nothing persisted
        }
        finally
        {
            File.Delete(emptyManifest);
        }
    }
}
