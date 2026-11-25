using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class AltoOptionalTagImportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Optional_tag_duplicates_preserve_text_geometry_and_original_markup(bool conflicting)
    {
        var directory = Directory.CreateTempSubdirectory("lt-alto-optional-tags-");
        try
        {
            var source = $"""
                <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
                  <Tags>
                    <OtherTag ID="language" TYPE="language" LABEL="grc"/>
                    <OtherTag ID="language" TYPE="language" LABEL="{(conflicting ? "lat" : "grc")}"/>
                    <OtherTag ID="kind" TYPE="type" LABEL="heading"/>
                  </Tags>
                  <Layout><Page WIDTH="40" HEIGHT="24" TAGREFS="language"><PrintSpace>
                    <TextBlock ID="region" HPOS="0" VPOS="0" WIDTH="40" HEIGHT="24">
                      <TextLine ID="line" HPOS="1" VPOS="2" WIDTH="28" HEIGHT="10" TAGREFS="language kind">
                        <String CONTENT="Generated reading"/>
                      </TextLine>
                    </TextBlock>
                  </PrintSpace></Page></Layout>
                </alto>
                """;
            var xml = Path.Combine(directory.FullName, "page.alto.xml");
            File.WriteAllText(xml, source);
            var image = Path.Combine(directory.FullName, "page.png");
            using (var bitmap = new SKBitmap(40, 24))
            using (var png = bitmap.Encode(SKEncodedImageFormat.Png, 100))
                File.WriteAllBytes(image, png.ToArray());
            var imageBytes = File.ReadAllBytes(image);
            using var store = new LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var project = projects.Create("Generated ALTO metadata");
            var (imported, unsupported) = new InterchangeService(projects).ImportLegacyLayout(project, xml, image, "alto");
            var persisted = projects.Load(project.Id);
            Assert.Equal(2L, persisted.Version);
            Assert.Equal(imported.Id, Assert.Single(persisted.Objects).Id);
            var surface = Assert.Single(imported.Surfaces);
            var region = Assert.Single(surface.Regions);
            var line = Assert.Single(surface.Lines);
            Assert.Equal(4, region.Polygon.Count);
            Assert.Equal(4, line.Polygon.Count);
            Assert.Equal("Generated reading", Assert.Single(surface.Revisions).Text);
            Assert.Equal(new[] { "heading" }, line.Tags["type"]);
            Assert.Equal(conflicting ? [] : new[] { "grc" }, region.Languages);
            Assert.Equal(conflicting ? [] : new[] { "grc" }, line.Languages);
            if (conflicting)
            {
                var issue = Assert.Single(unsupported, issue => issue.Element == "OtherTag");
                Assert.Contains("'language'", issue.Description);
            }
            else Assert.DoesNotContain(unsupported, issue => issue.Element == "OtherTag");
            Assert.Equal(source, Assert.Single(imported.Attachments).Content);
            Assert.Equal(source, File.ReadAllText(xml));
            Assert.Equal(imageBytes, File.ReadAllBytes(image));
            Assert.Equal(NativeJson.Save(persisted), NativeJson.Save(projects.Load(project.Id)));
        }
        finally { directory.Delete(recursive: true); }
    }
}
