using LeviathanText.Contracts;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class IiifCommandTests
{
    [Fact]
    public void PresentationTwo_page_import_keeps_order_whole_canvas_images_and_source_provenance()
    {
        const string source = """
            {
              "@context": ["https://example.invalid/extension", "http://iiif.io/api/presentation/2/context.json"],
              "@id": "https://example.invalid/manifest",
              "@type": "sc:Manifest",
              "label": "Publisher manuscript",
              "attribution": [
                {"@value": "Sammlung", "@language": "de"},
                {"@value": "Publisher attribution", "@language": "en"}
              ],
              "license": "https://example.invalid/book-rights",
              "sequences": [
                {"@type": "sc:Sequence", "canvases": [
                  {"@id": "https://example.invalid/c/9", "@type": "sc:Canvas", "label": "9v",
                   "images": [
                     {"motivation":"sc:painting","on":"https://example.invalid/c/9#xywh=0,0,10,10",
                      "resource":{"@type":"dctypes:Image","@id":"https://example.invalid/detail.jpg"}},
                     {"motivation":"sc:painting","on":"https://example.invalid/c/9",
                      "resource":{"@type":"dctypes:Image","@id":"file:///must-not-bind.jpg"}},
                     {"motivation":"sc:painting","on":"https://example.invalid/c/9",
                      "resource":{"@type":"dctypes:Image","@id":"https://example.invalid/9.jpg",
                      "service":{"@id":"https://example.invalid/i/9"}}}
                   ]},
                  {"@id": "https://example.invalid/c/missing", "@type": "sc:Canvas", "images": []},
                  {"@id": "https://example.invalid/c/2", "@type": "sc:Canvas",
                   "label": [{"@value":"Folium 2","@language":"en"}],
                   "attribution": {"@value":"Source for f. 2"},
                   "license": "https://example.invalid/page-rights",
                   "images": [
                     {"motivation":"sc:painting","on":"https://example.invalid/c/2",
                      "resource":{"@type":"dctypes:Image","@id":"https://example.invalid/2.jpg"}}
                   ]}
                ]},
                {"@id":"https://example.invalid/alternate-sequence","@type":"sc:Sequence"}
              ]
            }
            """;
        var directory = Directory.CreateTempSubdirectory("lt-iiif-2-pages-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            var manifest = Path.Combine(directory.FullName, "manifest.json");
            File.WriteAllText(manifest, source);
            var original = Console.Out;
            using var output = new StringWriter();
            string project;
            try
            {
                Console.SetOut(output);
                Assert.Equal(0, Program.Main(["--store", database, "project", "new", "IIIF 2 pages"]));
                project = output.ToString().Trim();
                output.GetStringBuilder().Clear();
                Assert.Equal(0, Program.Main(["--store", database, "import", "iiif", project, manifest, "--pages"]));
            }
            finally { Console.SetOut(original); }

            Assert.Contains(", pages 2, captures 2", output.ToString());
            Assert.Contains("1 canvas(es) without supported image bodies skipped", output.ToString());
            Assert.Equal(source, File.ReadAllText(manifest));
            using var store = LocalStore.OpenExisting(database, readOnly: true);
            var obj = Assert.Single(store.LoadProject(EntityId.Parse(project, EntityKind.Collection))!.Objects);
            Assert.Equal("https://example.invalid/manifest", obj.ExternalRefs["iiif-manifest"]);
            Assert.Equal("https://example.invalid/book-rights", obj.Metadata["iiif:rights"]);
            Assert.Equal(new[] { "9v", "Folium 2" }, obj.Surfaces.Select(page => page.ExternalRefs["iiif:label"]));
            Assert.Equal(new[] { "https://example.invalid/9.jpg", "https://example.invalid/2.jpg" },
                obj.Surfaces.Select(page => Assert.Single(page.Captures).ImageLocation));
            var first = Assert.Single(obj.Surfaces[0].Captures);
            Assert.Equal("https://example.invalid/c/9", obj.Surfaces[0].ExternalRefs[$"iiif:canvas:{first.Id}"]);
            Assert.Equal(first.ImageLocation, obj.Surfaces[0].ExternalRefs[$"iiif:image:{first.Id}"]);
            Assert.Equal("https://example.invalid/i/9", obj.Surfaces[0].ExternalRefs[$"iiif:service:{first.Id}"]);
            Assert.Equal("Publisher attribution", first.RightsEvidenceRef);
            var other = Assert.Single(obj.Surfaces[1].Captures);
            Assert.Equal("Source for f. 2", other.RightsEvidenceRef);
            Assert.Equal("https://example.invalid/page-rights", obj.Surfaces[1].ExternalRefs["iiif:rights"]);
            Assert.All(obj.Surfaces, page => Assert.Equal("codex-page", page.Kind));
            Assert.NotEqual(first.Frame.ImageRef, other.Frame.ImageRef);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("none")]
    public void Local_import_prints_declared_rights_and_attribution_separately(string language)
    {
        const string rights = "https://rights.generated.invalid/Exact-License";
        const string attribution = "Generated attribution";
        var source = $$"""
            {
              "@context": "https://iiif.io/api/presentation/3/context.json",
              "id": "https://generated.invalid/manifest", "type": "Manifest",
              "rights": "https://rights.generated.invalid/Exact-License",
              "requiredStatement": { "label": { "en": ["Attribution"] }, "value": { "{{language}}": ["Generated attribution"] } },
              "items": [{ "id": "https://generated.invalid/canvas", "type": "Canvas",
                "items": [{ "items": [
                  { "body": { "id": "https://generated.invalid/image.png", "type": "Image" } }
                ] }]
              }]
            }
            """;
        var directory = Directory.CreateTempSubdirectory("lt-iiif-cli-rights-");
        try
        {
            var database = Path.Combine(directory.FullName, "store.db");
            var manifest = Path.Combine(directory.FullName, "manifest.json");
            File.WriteAllText(manifest, source);
            var original = Console.Out;
            using var output = new StringWriter();
            string project;
            try
            {
                Console.SetOut(output);
                Assert.Equal(0, Program.Main(["--store", database, "project", "new", "Generated IIIF"]));
                project = output.ToString().Trim();
                output.GetStringBuilder().Clear();
                Assert.Equal(0, Program.Main(["--store", database, "import", "iiif", project, manifest]));
            }
            finally { Console.SetOut(original); }

            var lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            Assert.StartsWith("imported object ", lines[0]);
            Assert.Equal(new[] { $"attribution: {attribution}", $"declared rights: {rights}" }, lines.Skip(1));
            Assert.Equal(source, File.ReadAllText(manifest));
            using var store = LocalStore.OpenExisting(database, readOnly: true);
            var persisted = store.LoadProject(EntityId.Parse(project, EntityKind.Collection))!;
            var obj = Assert.Single(persisted.Objects);
            Assert.Equal(rights, obj.Metadata["iiif:rights"]);
            Assert.Equal(attribution, Assert.Single(Assert.Single(obj.Surfaces).Captures).RightsEvidenceRef);
        }
        finally { directory.Delete(recursive: true); }
    }
}
