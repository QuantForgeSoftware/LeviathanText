using LeviathanText.Application;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class MigrationImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"lt-migrate-import-{Guid.NewGuid():N}");

    public MigrationImportTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void Imports_page_documents_into_a_new_project_and_reports_skipped_records()
    {
        var page = Path.Combine(_root, "page1.xml");
        File.WriteAllText(page, """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="page1.png" imageWidth="80" imageHeight="48">
                <TextRegion id="r"><Coords points="0,0 79,0 79,47 0,47"/>
                  <TextLine id="l"><Coords points="8,8 72,8 72,40 8,40"/>
                    <TextEquiv><Unicode>αβ</Unicode></TextEquiv>
                  </TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """);
        using (var bitmap = new SKBitmap(80, 48))
        {
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.LightGray);
            using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
            using var stream = File.Create(Path.Combine(_root, "page1.png"));
            data.SaveTo(stream);
        }
        File.WriteAllText(Path.Combine(_root, "orphan.xml"),
            """<TEI xmlns="http://www.tei-c.org/ns/1.0"><text><body><div type="edition"><ab>α</ab></div></body></text></TEI>""");

        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var (projectId, rows) = MigrationImport.Import(projects, new InterchangeService(projects), _root, "migrated");

        Assert.Equal(2, rows.Count);
        Assert.Single(rows, row => row.Status == "imported" && row.Kind == "page-xml");
        Assert.Single(rows, row => row.Status == "skipped" && row.Kind == "tei-epidoc");
        Assert.Contains("imported=1", MigrationImport.Summary(rows));
        var project = store.LoadProject(projectId)!;
        Assert.Single(project.Objects);
        var csv = MigrationImport.ToCsv(rows);
        Assert.Contains("source,kind,status,objectId,surfaceId,note", csv);
        Assert.Contains("page1.xml", csv);
    }

    [Fact]
    public void Imports_bounded_abbyy_with_original_markup_and_marks_detached_page_images()
    {
        const string abbyy = """
            <document xmlns="http://www.abbyy.com/FineReader_xml/FineReader10-schema-v1.xml">
              <page width="40" height="24"><block id="r"><text><par>
                <line l="2" t="4" r="34" b="20" baseline="17"><formatting>
                  <charParams l="2" t="4" r="15" b="20">α</charParams>
                  <charParams l="16" t="4" r="34" b="20">β</charParams>
                </formatting></line>
              </par></text></block></page>
            </document>
            """;
        File.WriteAllText(Path.Combine(_root, "abbyy.xml"), abbyy);
        using (var bitmap = new SKBitmap(40, 24))
        using (var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100))
        using (var stream = File.Create(Path.Combine(_root, "abbyy.png")))
            data.SaveTo(stream);
        File.WriteAllText(Path.Combine(_root, "detached.xml"), """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="missing.png" imageWidth="40" imageHeight="24"/>
            </PcGts>
            """);

        var store = new InMemoryStore();
        var projects = new ProjectService(store);
        var (projectId, rows) = MigrationImport.Import(projects, new InterchangeService(projects), _root, "bounded");

        Assert.Equal(2, rows.Count);
        var migrated = Assert.Single(rows, row => row.Kind == "abbyy-xml");
        Assert.Equal("imported", migrated.Status);
        var project = store.LoadProject(projectId)!;
        var obj = Assert.Single(project.Objects, obj => obj.Id.ToString() == migrated.ObjectId);
        Assert.Equal(abbyy, Assert.Single(obj.Attachments).Content);
        Assert.Equal("αβ", Assert.Single(Assert.Single(obj.Surfaces).Revisions).Text);
        var detached = Assert.Single(rows, row => row.Kind == "page-xml");
        Assert.Equal("imported", detached.Status);
        Assert.Contains("capture image unresolved", detached.Note);
    }

    [Fact]
    public void Stem_pairing_skips_distinct_images_but_accepts_one_repeated_candidate_path()
    {
        const string alto = """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="32" HEIGHT="24"><PrintSpace><TextBlock ID="region">
                <TextLine ID="line"><String CONTENT="Generated"/></TextLine>
              </TextBlock></PrintSpace></Page></Layout>
            </alto>
            """;
        var imageDirectory = Directory.CreateDirectory(Path.Combine(_root, "images")).FullName;
        var ambiguousDocument = Path.Combine(_root, "ambiguous.xml");
        var uniqueDocument = Path.Combine(imageDirectory, "unique.xml");
        File.WriteAllText(ambiguousDocument, alto);
        File.WriteAllText(uniqueDocument, alto);
        var files = new Dictionary<string, byte[]>();
        void WriteImage(string path, SKColor color)
        {
            using var bitmap = new SKBitmap(32, 24);
            bitmap.Erase(color);
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            files.Add(path, png.ToArray());
            File.WriteAllBytes(path, files[path]);
        }
        WriteImage(Path.Combine(_root, "ambiguous.png"), SKColors.White);
        WriteImage(Path.Combine(imageDirectory, "ambiguous.png"), SKColors.Black);
        var uniqueImage = Path.Combine(imageDirectory, "unique.png");
        WriteImage(uniqueImage, SKColors.Gray);

        using var store = new LeviathanText.Infrastructure.LocalStore(Path.Combine(_root, "generated.db"));
        var projects = new ProjectService(store);
        var (projectId, rows) = MigrationImport.Import(projects, new InterchangeService(projects), _root, "generated pairing");
        var project = projects.Load(projectId);
        var ambiguous = Assert.Single(rows, row => row.Source == "ambiguous.xml");
        Assert.Equal(("skipped", 1), (ambiguous.Status, project.Objects.Count));
        Assert.Contains("multiple local images", ambiguous.Note);
        Assert.Null(ambiguous.ObjectId);
        Assert.Null(ambiguous.SurfaceId);
        var unique = Assert.Single(rows, row => row.Source == Path.Combine("images", "unique.xml"));
        Assert.Equal("imported", unique.Status);
        var imported = Assert.Single(project.Objects);
        Assert.Equal(imported.Id.ToString(), unique.ObjectId);
        var capture = Assert.Single(Assert.Single(imported.Surfaces).Captures);
        Assert.Equal(uniqueImage, capture.ImageLocation);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(files[uniqueImage])),
            capture.Frame.ImageChecksum.Digest);
        foreach (var (path, bytes) in files) Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(alto, File.ReadAllText(ambiguousDocument));
        Assert.Equal(alto, File.ReadAllText(uniqueDocument));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
