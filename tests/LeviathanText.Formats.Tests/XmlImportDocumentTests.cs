using LeviathanText.Contracts;

namespace LeviathanText.Formats.Tests;

public sealed class XmlImportDocumentTests
{
    [Theory]
    [InlineData("page")]
    [InlineData("alto")]
    [InlineData("hocr")]
    [InlineData("abbyy")]
    [InlineData("tei")]
    [InlineData("epidoc")]
    [InlineData("detect")]
    public void Prohibited_document_type_is_refused_before_unresolved_body_content(string format)
    {
        const string xml = "<!DOCTYPE root []><root>&unresolved;</root>";
        var capture = new EntityId(EntityKind.Capture, "generated");
        Action read = format switch
        {
            "page" => () => PageXml.Import(xml, capture, SampleProject.Sum),
            "alto" => () => AltoXml.Import(xml, capture, SampleProject.Sum),
            "hocr" => () => HocrFormat.Import(xml, capture, SampleProject.Sum),
            "abbyy" => () => AbbyyXml.Import(xml, capture, SampleProject.Sum),
            "tei" => () => TeiXml.Import(xml),
            "epidoc" => () => EpiDocImport.Parse(xml),
            _ => () => LegacyFormats.Detect(xml),
        };
        var error = Assert.Throws<InvalidDataException>(read);
        Assert.Contains("XML", error.Message);
        Assert.DoesNotContain("unresolved", error.Message);
    }
}
