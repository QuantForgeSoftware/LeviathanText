using System.Xml;
using System.Xml.Linq;

namespace LeviathanText.Formats;

internal static class XmlImportDocument
{
    // Prohibit the declaration while the XML is being read, before constructing
    // a document or interpreting its content. Preserve each format's existing
    // whitespace policy; the original import string remains source evidence.
    public static XDocument Parse(string xml, LoadOptions options)
    {
        using var text = new StringReader(xml);
        using var reader = XmlReader.Create(text, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreWhitespace = (options & LoadOptions.PreserveWhitespace) == 0,
        });
        try { return XDocument.Load(reader, options); }
        catch (XmlException error)
        { throw new InvalidDataException("Invalid XML or prohibited document type.", error); }
    }
}
