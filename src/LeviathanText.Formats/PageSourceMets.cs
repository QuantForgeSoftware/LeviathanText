using System.Xml.Linq;

namespace LeviathanText.Formats;

/// <summary>Local PAGE-and-images pairing in the flat eScriptorium export envelope.</summary>
public static class PageSourceMets
{
    public static IReadOnlyList<(string ImageMember, string PageMember)> ReadOrder(string xml)
    {
        XNamespace mets = "http://www.loc.gov/METS/", xlink = "http://www.w3.org/1999/xlink";
        var root = XmlImportDocument.Parse(xml, LoadOptions.None).Root;
        if (root?.Name != mets + "mets") throw Invalid();
        var sections = root.Elements(mets + "fileSec").Take(2).ToArray();
        var maps = root.Elements(mets + "structMap").Where(element => (string?)element.Attribute("TYPE") == "physical").Take(2).ToArray();
        if (sections.Length != 1 || maps.Length != 1) throw Invalid();

        var groups = sections[0].Elements(mets + "fileGrp").ToArray();
        if (groups.Length != 2 || groups.Count(group => (string?)group.Attribute("USE") == "image") != 1
            || groups.Count(group => (string?)group.Attribute("USE") == "export") != 1) throw Invalid();
        var ids = new Dictionary<string, (string Name, bool IsImage)>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            bool isImage = (string?)group.Attribute("USE") == "image";
            foreach (var file in group.Elements(mets + "file"))
            {
                string? id = (string?)file.Attribute("ID");
                var locations = file.Elements(mets + "FLocat").Take(2).ToArray();
                string? name = locations.Length == 1 ? (string?)locations[0].Attribute(xlink + "href") : null;
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || !ids.TryAdd(id, (name, isImage))) throw Invalid();
            }
        }
        var documents = maps[0].Elements(mets + "div").Take(2).ToArray();
        if (documents.Length != 1 || (string?)documents[0].Attribute("TYPE") != "document") throw Invalid();
        var ordered = new List<(string ImageMember, string PageMember)>();
        foreach (var page in documents[0].Elements(mets + "div"))
        {
            if ((string?)page.Attribute("TYPE") != "page") throw Invalid();
            var pointers = page.Elements(mets + "fptr").Select(p => (string?)p.Attribute("FILEID")).Take(3).ToArray();
            if (pointers.Length != 2 || pointers[0] is not { } first || pointers[1] is not { } second
                || !ids.Remove(first, out var a) || !ids.Remove(second, out var b) || a.IsImage == b.IsImage) throw Invalid();
            ordered.Add(a.IsImage ? (a.Name, b.Name) : (b.Name, a.Name));
        }
        if (ids.Count != 0 || ordered.Count == 0) throw Invalid();
        return ordered;
    }

    private static InvalidDataException Invalid() =>
        new("METS.xml must pair one local image and one PAGE file for each page in its physical order.");
}
