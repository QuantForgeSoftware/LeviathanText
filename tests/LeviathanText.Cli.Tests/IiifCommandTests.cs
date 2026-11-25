using LeviathanText.Contracts;
using LeviathanText.Infrastructure;

namespace LeviathanText.Cli.Tests;

public sealed class IiifCommandTests
{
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
