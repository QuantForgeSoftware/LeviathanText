using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Formats.Tests;

public sealed class PageRawReadingOrderTests
{
    [Theory]
    [InlineData("unicode")]
    [InlineData("long")]
    public void Declared_order_resolves_exact_source_id_before_native_sanitization(string shape)
    {
        var raw = shape == "unicode" ? "περιοχή" : "region-" + new string('x', 70);
        var native = ExternalIds.Sanitize(raw);
        Assert.NotEqual(raw, native);
        var source = $$"""
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="generated.png" imageWidth="40" imageHeight="24">
                <ReadingOrder><OrderedGroup id="generated-order">
                  <RegionRefIndexed regionRef="simple" index="2"/>
                  <RegionRefIndexed regionRef="{{raw}}" index="9"/>
                </OrderedGroup></ReadingOrder>
                <TextRegion id="{{raw}}" custom="readingOrder {index:4;}">
                  <Coords points="1,1 20,1 20,10 1,10"/>
                  <TextLine id="generated-line"><Coords points="2,2 18,2 18,9 2,9"/>
                    <TextEquiv><Unicode>Generated reading</Unicode></TextEquiv>
                  </TextLine>
                </TextRegion>
                <TextRegion id="simple"><Coords points="1,12 20,12 20,22 1,22"/></TextRegion>
              </Page>
            </PcGts>
            """;
        var imported = PageXml.Import(source, new EntityId(EntityKind.Capture, "generated"),
            new Checksum { Algorithm = "unavailable", Digest = "generated" });
        Assert.Equal((9, 2), (imported.Regions[0].ReadingOrderIndex, imported.Regions[1].ReadingOrderIndex));
        Assert.Equal(native, imported.Regions[0].Id.Suffix);
        Assert.Equal(imported.Regions[0].Id, Assert.Single(imported.Lines).RegionId);
        Assert.Equal("Generated reading", Assert.Single(imported.Revisions).Text);
        var order = Assert.Single(imported.ReadingOrders);
        Assert.True(order.IsTotal);
        Assert.Equal(new[] { "simple", native }, order.RegionRefs);
    }
}
