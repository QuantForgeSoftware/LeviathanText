using System.IO.Compression;
using System.Security.Cryptography;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class MarkupImportCaptureChecksumTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Observed_local_image_is_pinned_and_replacement_is_omitted(bool legacy)
    {
        var directory = Directory.CreateTempSubdirectory("lt-markup-capture-pin-");
        try
        {
            var imagePath = Path.Combine(directory.FullName, "source.png");
            var original = Png(SKColors.White);
            var replacement = Png(SKColors.Black);
            File.WriteAllBytes(imagePath, original);
            var source = WriteMarkup(directory.FullName, legacy);
            var sourceBytes = File.ReadAllBytes(source);
            using var store = new LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var empty = projects.Create("Generated import checksum");
            var imported = Import(projects, empty, source, imagePath, legacy);
            var surface = Assert.Single(imported.Surfaces);
            var capture = Assert.Single(surface.Captures);
            Assert.Equal(imagePath, capture.ImageLocation);
            Assert.Equal((32, 24), (capture.WidthPx, capture.HeightPx));
            Assert.Single(surface.Lines);
            Assert.Equal(sourceBytes, System.Text.Encoding.UTF8.GetBytes(Assert.Single(imported.Attachments).Content));
            Assert.Equal(original, File.ReadAllBytes(imagePath));
            var persisted = store.LoadProject(empty.Id)!;
            var canonical = NativeJson.Save(persisted);

            var originalBundle = Path.Combine(directory.FullName, "original.zip");
            ProjectBundle.Export(persisted, originalBundle, includeImages: true);
            using (var archive = ZipFile.OpenRead(originalBundle))
            {
                using var entry = archive.GetEntry($"images/{capture.Id}.png")!.Open();
                using var bytes = new MemoryStream();
                entry.CopyTo(bytes);
                Assert.Equal(original, bytes.ToArray());
            }
            File.WriteAllBytes(imagePath, replacement);
            var changedBundle = Path.Combine(directory.FullName, "changed.zip");
            ProjectBundle.Export(persisted, changedBundle, includeImages: true);
            using var changed = ZipFile.OpenRead(changedBundle);
            Assert.Equal(("sha256", Convert.ToHexStringLower(SHA256.HashData(original)), false),
                (capture.Frame.ImageChecksum.Algorithm, capture.Frame.ImageChecksum.Digest,
                    changed.GetEntry($"images/{capture.Id}.png") is not null));
            using var omitted = new StreamReader(changed.GetEntry("images-omitted.txt")!.Open());
            Assert.Contains("source image checksum mismatch", omitted.ReadToEnd());
            Assert.Equal(replacement, File.ReadAllBytes(imagePath));
            Assert.Equal(sourceBytes, File.ReadAllBytes(source));
            Assert.Equal(canonical, NativeJson.Save(store.LoadProject(empty.Id)!));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Missing_or_invalid_image_retains_import_fallback(bool legacy, bool present)
    {
        var directory = Directory.CreateTempSubdirectory("lt-markup-capture-fallback-");
        try
        {
            var imagePath = Path.Combine(directory.FullName, "source.png");
            if (present) File.WriteAllBytes(imagePath, "invalid generated image"u8.ToArray());
            var source = WriteMarkup(directory.FullName, legacy);
            using var store = new LocalStore(Path.Combine(directory.FullName, "store.db"));
            var projects = new ProjectService(store);
            var project = projects.Create("Generated image fallback");
            if (legacy && !present)
            {
                var error = Assert.Throws<LeviathanException>(() => Import(projects, project, source, imagePath, legacy));
                Assert.Equal(ErrorCode.InputMissing, error.Error.Code);
                Assert.Equal(project.Version, store.LoadProject(project.Id)!.Version);
                return;
            }
            var imported = Import(projects, project, source, imagePath, legacy);
            var capture = Assert.Single(Assert.Single(imported.Surfaces).Captures);
            Assert.Equal(("unavailable", "pending", 80, 60),
                (capture.Frame.ImageChecksum.Algorithm, capture.Frame.ImageChecksum.Digest, capture.WidthPx, capture.HeightPx));
            Assert.Equal(present ? imagePath : "source.png", capture.ImageLocation);
        }
        finally { directory.Delete(recursive: true); }
    }

    private static NativeObject Import(ProjectService projects, NativeProject project, string source, string image, bool legacy)
    {
        var interchange = new InterchangeService(projects);
        return legacy ? interchange.ImportLegacyLayout(project, source, image, "alto").Imported
            : interchange.ImportPage(project, source).Imported;
    }

    private static byte[] Png(SKColor color)
    {
        using var bitmap = new SKBitmap(32, 24);
        bitmap.Erase(color);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    private static string WriteMarkup(string directory, bool legacy)
    {
        var path = Path.Combine(directory, legacy ? "generated.alto.xml" : "generated.page.xml");
        File.WriteAllText(path, legacy ? """
            <alto xmlns="http://www.loc.gov/standards/alto/ns-v4#">
              <Layout><Page WIDTH="80" HEIGHT="60"><PrintSpace><TextBlock ID="region">
                <TextLine ID="line"><Shape><Polygon POINTS="1,3 24,3 24,12 1,12"/></Shape>
                <String CONTENT="Generated"/></TextLine>
              </TextBlock></PrintSpace></Page></Layout>
            </alto>
            """ : """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="source.png" imageWidth="80" imageHeight="60"><TextRegion id="region">
                <Coords points="0,0 32,0 32,24 0,24"/>
                <TextLine id="line"><Coords points="1,3 24,3 24,12 1,12"/>
                <TextEquiv><Unicode>Generated</Unicode></TextEquiv></TextLine>
              </TextRegion></Page>
            </PcGts>
            """);
        return path;
    }
}
