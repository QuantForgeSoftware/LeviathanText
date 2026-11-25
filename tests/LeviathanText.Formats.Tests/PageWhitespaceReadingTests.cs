using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public sealed class PageWhitespaceReadingTests
{
    [Fact]
    public void Explicit_whitespace_reading_round_trips_and_takes_precedence_over_word_fallback()
    {
        const string xml = """
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="generated.png" imageWidth="40" imageHeight="20">
                <TextRegion id="region">
                  <Coords points="0,0 40,0 40,20 0,20"/>
                  <TextLine id="spaces">
                    <Coords points="0,0 40,0 40,5 0,5"/>
                    <Baseline points="0,4 40,4"/>
                    <Word id="fallback-word"><TextEquiv><Unicode>WORD</Unicode></TextEquiv></Word>
                    <TextEquiv><Unicode>   </Unicode></TextEquiv>
                  </TextLine>
                  <TextLine id="empty">
                    <Coords points="0,6 40,6 40,10 0,10"/>
                    <Baseline points="0,9 40,9"/>
                    <Word id="empty-fallback"><TextEquiv><Unicode>FALLBACK</Unicode></TextEquiv></Word>
                    <TextEquiv><Unicode/></TextEquiv>
                  </TextLine>
                </TextRegion>
              </Page>
            </PcGts>
            """;
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var checksum = new Checksum { Algorithm = "unavailable", Digest = "generated" };
        var imported = PageXml.Import(xml, captureId, checksum);
        Assert.Equal(new[] { "   ", "FALLBACK" }, imported.Revisions.Select(revision => revision.Text));
        Assert.Equal("page-import", imported.Revisions[0].Author.Id);
        Assert.Equal("page-import(assembled-from-words)", imported.Revisions[1].Author.Id);

        var capture = new NativeCapture
        {
            Id = captureId, ImageLocation = "generated.png", WidthPx = 40, HeightPx = 20,
            Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = checksum },
        };
        var surface = new NativeSurface
        {
            Id = new(EntityKind.Surface, "generated"), Kind = "page", Captures = [capture],
            Regions = imported.Regions, Lines = imported.Lines, Revisions = imported.Revisions,
        };
        var exported = PageXml.Export(surface, capture, surface.Revisions);
        Assert.Contains("<Unicode>   </Unicode>", exported);
        var reparsed = PageXml.Import(exported, captureId, checksum);
        Assert.Equal(imported.Revisions.Select(revision => revision.Text), reparsed.Revisions.Select(revision => revision.Text));
        Assert.Equal(imported.Lines[0].Polygon, reparsed.Lines[0].Polygon);
    }
}
