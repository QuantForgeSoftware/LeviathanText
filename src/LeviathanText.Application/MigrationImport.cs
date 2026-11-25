using System.Text;
using LeviathanText.Contracts;

namespace LeviathanText.Application;

/// <summary>
/// Bounded migration importer: creates a new project and imports the public document formats
/// discovered by <see cref="MigrationInventory"/>. It never modifies the source tree, never
/// fetches remote images, and reports every skipped/failed file instead of guessing a pairing.
/// </summary>
public static class MigrationImport
{
    public sealed record Row(
        string Source,
        string Kind,
        string Status,
        string? ObjectId,
        string? SurfaceId,
        string Note);

    public static (EntityId ProjectId, IReadOnlyList<Row> Rows) Import(
        ProjectService projects, InterchangeService interchange, string tree, string projectName,
        int limit = 0)
    {
        var inventory = MigrationInventory.Scan(tree, maxFiles: MigrationInventory.DefaultMaxFiles,
            computeHashes: false);
        var documents = inventory.Files
            .Where(file => file.Kind is "page-xml" or "tei-epidoc" or "alto-xml" or "hocr" or "abbyy-xml")
            .ToList();
        if (limit > 0) documents = [.. documents.Take(limit)];

        var project = projects.Create(projectName);
        var rows = new List<Row>();
        foreach (var document in documents)
        {
            var path = Path.Combine(tree, document.RelativePath);
            try
            {
                switch (document.Kind)
                {
                    case "page-xml":
                    {
                        var (imported, unsupported) = interchange.ImportPage(project, path);
                        project = projects.Load(project.Id)!;
                        var image = imported.Surfaces[0].Captures[0].ImageLocation;
                        var missing = !Path.IsPathFullyQualified(image) || !File.Exists(image);
                        rows.Add(new Row(document.RelativePath, document.Kind, "imported",
                            imported.Id.ToString(), imported.Surfaces[0].Id.ToString(),
                            $"{unsupported.Count} unsupported note(s)" + (missing ? "; capture image unresolved" : "")));
                        break;
                    }
                    case "tei-epidoc":
                    {
                        var (image, skipNote) = ResolveImage(path);
                        if (image is null)
                        {
                            rows.Add(new Row(document.RelativePath, document.Kind, "skipped", null, null,
                                skipNote));
                            break;
                        }
                        var (imported, notes, _) = interchange.ImportTei(project, path, image);
                        project = projects.Load(project.Id)!;
                        rows.Add(new Row(document.RelativePath, document.Kind, "imported",
                            imported.Id.ToString(), imported.Surfaces[0].Id.ToString(),
                            $"{notes.Count} import note(s)"));
                        break;
                    }
                    case "alto-xml":
                    case "hocr":
                    case "abbyy-xml":
                    {
                        var (image, skipNote) = ResolveImage(path);
                        if (image is null)
                        {
                            rows.Add(new Row(document.RelativePath, document.Kind, "skipped", null, null,
                                skipNote));
                            break;
                        }
                        var (imported, unsupported) = interchange.ImportLegacyLayout(project, path, image,
                            document.Kind switch { "hocr" => "hocr", "abbyy-xml" => "abbyy", _ => "alto" });
                        project = projects.Load(project.Id)!;
                        rows.Add(new Row(document.RelativePath, document.Kind, "imported",
                            imported.Id.ToString(), imported.Surfaces[0].Id.ToString(),
                            $"{unsupported.Count} unsupported note(s)"));
                        break;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                rows.Add(new Row(document.RelativePath, document.Kind, "failed", null, null, ex.Message));
            }
        }
        return (project.Id, rows);
    }

    public static string ToCsv(IReadOnlyList<Row> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("source,kind,status,objectId,surfaceId,note");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(',', new[]
            {
                Quote(row.Source),
                Quote(row.Kind),
                Quote(row.Status),
                Quote(row.ObjectId ?? ""),
                Quote(row.SurfaceId ?? ""),
                Quote(row.Note),
            }));
        }
        return builder.ToString();
    }

    public static string Summary(IReadOnlyList<Row> rows) =>
        string.Join(", ", rows.GroupBy(row => row.Status, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}={group.Count()}"));

    private static (string? Path, string SkipNote) ResolveImage(string documentPath)
    {
        var directory = Path.GetDirectoryName(documentPath)!;
        var stem = Path.GetFileNameWithoutExtension(documentPath);
        var candidates = new List<string>();
        foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".tif", ".tiff" })
        {
            candidates.Add(Path.Combine(directory, stem + extension));
            candidates.Add(Path.Combine(directory, "images", stem + extension));
            candidates.Add(Path.Combine(Path.GetDirectoryName(directory)!, "images", stem + extension));
        }
        string? match = null;
        foreach (var candidate in candidates.Where(File.Exists))
        {
            var fullPath = Path.GetFullPath(candidate);
            if (match is not null && !string.Equals(fullPath, match, StringComparison.Ordinal))
                return (null, "multiple local images with the record stem");
            match = fullPath;
        }
        return match is null ? (null, "no local image with the record stem") : (match, "");
    }

    private static string Quote(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
