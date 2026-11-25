using System.Text.Json.Nodes;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Application.Tests;

public sealed class IiifDeclaredRightsTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Local_manifest_retains_declared_rights_separately_from_attribution(bool rightsPresent, bool attributionPresent)
    {
        const string rights = "https://rights.generated.invalid/Exact-License";
        const string attribution = "Generated attribution";
        var manifestJson = JsonNode.Parse("""
            {
              "@context": "https://iiif.io/api/presentation/3/context.json",
              "id": "https://generated.invalid/manifest",
              "type": "Manifest",
              "items": [{
                "id": "https://generated.invalid/canvas", "type": "Canvas",
                "items": [{ "id": "https://generated.invalid/page", "type": "AnnotationPage", "items": [
                  { "id": "https://generated.invalid/annotation", "type": "Annotation", "motivation": "painting",
                    "target": "https://generated.invalid/canvas", "body": { "id": "https://generated.invalid/image.png", "type": "Image" } }
                ] }]
              }]
            }
            """)!.AsObject();
        if (rightsPresent) manifestJson["rights"] = rights;
        if (attributionPresent)
            manifestJson["requiredStatement"] = new JsonObject
            {
                ["label"] = new JsonObject { ["en"] = new JsonArray("Attribution") },
                ["value"] = new JsonObject { ["en"] = new JsonArray(attribution) },
            };
        var source = manifestJson.ToJsonString();
        var directory = Directory.CreateTempSubdirectory("lt-iiif-declared-rights-");
        try
        {
            var manifest = Path.Combine(directory.FullName, "manifest.json");
            File.WriteAllText(manifest, source);
            using var store = new LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var original = projects.Create("Generated IIIF rights");
            var (_, parsed, warnings) = new InterchangeService(projects).ImportIiif(original, manifest);
            Assert.Empty(warnings);
            Assert.Equal(attributionPresent ? attribution : null, parsed.RightsStatement);
            var loaded = projects.Load(original.Id);
            var obj = Assert.Single(loaded.Objects);
            Assert.Equal(rightsPresent ? rights : null, obj.Metadata.GetValueOrDefault("iiif:rights"));
            Assert.DoesNotContain("iiif:rights", obj.ExternalRefs.Keys);
            var capture = Assert.Single(Assert.Single(obj.Surfaces).Captures);
            Assert.Equal(attributionPresent ? attribution : null, capture.RightsEvidenceRef);
            Assert.Equal("https://generated.invalid/image.png", capture.ImageLocation);
            var canonical = NativeJson.Save(loaded);
            Assert.Equal(canonical, NativeJson.Save(NativeJson.Load(canonical)));
            Assert.Equal(source, File.ReadAllText(manifest));
            if (rightsPresent)
            {
                var other = Path.Combine(directory.FullName, "other-manifest.json");
                File.WriteAllText(other, source.Replace("https://generated.invalid/", "https://second.generated.invalid/",
                    StringComparison.Ordinal));
                new InterchangeService(projects).ImportIiif(loaded, other);
                var combined = projects.Load(original.Id);
                Assert.All(combined.Objects, item => Assert.Equal(rights, item.Metadata["iiif:rights"]));
                Assert.DoesNotContain(CorpusOverlap.Audit(combined), row => row.Value.Contains(rights, StringComparison.Ordinal));
            }
        }
        finally { directory.Delete(recursive: true); }
    }
}
