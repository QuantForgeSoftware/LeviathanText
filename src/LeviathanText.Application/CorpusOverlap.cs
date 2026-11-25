using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Read-only cross-object overlap audit for corpus lineage (DATA-02): repeated external
/// identifiers and repeated image checksums are reported so alternate views, fragments,
/// crops or editions can be kept in one split. It does not merge or delete anything.
/// </summary>
public static class CorpusOverlap
{
    public sealed record Overlap(string Kind, string Value, string Entities, string Note);

    public static IReadOnlyList<Overlap> Audit(NativeProject project)
    {
        var rows = new List<Overlap>();

        foreach (var group in project.Objects
                     .SelectMany(obj => obj.ExternalRefs.Select(pair => (obj, pair)))
                     .Where(item => !string.IsNullOrWhiteSpace(item.pair.Value))
                     .GroupBy(item => (item.pair.Key, item.pair.Value))
                     .Where(group => group.Select(item => item.obj.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("external-ref", $"{group.Key.Key}={group.Key.Value}",
                string.Join(", ", group.Select(item => item.obj.Id).Distinct()),
                "The same source identifier is attached to multiple objects; review object/fragment lineage."));

        foreach (var group in project.Objects
                     .SelectMany(obj => obj.Fragments)
                     .SelectMany(fragment => fragment.ExternalRefs.Select(pair => (fragment, pair)))
                     .Where(item => !string.IsNullOrWhiteSpace(item.pair.Value))
                     .GroupBy(item => (item.pair.Key, item.pair.Value))
                     .Where(group => group.Select(item => item.fragment.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("fragment-ref", $"{group.Key.Key}={group.Key.Value}",
                string.Join(", ", group.Select(item => item.fragment.Id).Distinct()),
                "The same source identifier is attached to multiple fragments; review physical lineage."));

        foreach (var group in project.Objects
                     .SelectMany(obj => obj.Surfaces)
                     .SelectMany(surface => surface.Captures)
                     .Select(capture => (capture.Id, checksum: capture.Frame?.ImageChecksum))
                     .Where(item => item.checksum?.Digest is { Length: 64 } digest
                         && string.Equals(item.checksum.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
                         && digest.All(char.IsAsciiHexDigit))
                     .GroupBy(item => item.checksum!.Digest, StringComparer.OrdinalIgnoreCase)
                     .Where(group => group.Select(item => item.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("image-checksum", group.Key[..16],
                string.Join(", ", group.Select(item => item.Id).Distinct()),
                "The same image bytes are used by multiple captures; keep them in one physical split."));

        foreach (var group in project.Objects
                     .SelectMany(obj => obj.Surfaces)
                     .SelectMany(surface => surface.Lines
                         .Where(line => line.Tags.TryGetValue("source-id", out var value) && value.Count > 0)
                         .Select(line => (surface, line)))
                     .GroupBy(item => item.line.Tags["source-id"][0], StringComparer.Ordinal)
                     .Where(group => group.Select(item => item.line.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("line-source-id", group.Key,
                string.Join(", ", group.Select(item => $"{item.surface.Id}/{item.line.Id}").Distinct()),
                "The same source line id is attached to multiple native lines; deduplicate import lineage."));

        foreach (var group in project.Objects
                     .SelectMany(obj => obj.Surfaces)
                     .SelectMany(surface => surface.ExternalRefs.Select(pair => (surface, pair)))
                     .Where(item => !string.IsNullOrWhiteSpace(item.pair.Value))
                     .GroupBy(item => (item.pair.Key, item.pair.Value))
                     .Where(group => group.Select(item => item.surface.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("surface-ref", $"{group.Key.Key}={group.Key.Value}",
                string.Join(", ", group.Select(item => item.surface.Id).Distinct()),
                "The same surface source identifier is attached to multiple surfaces."));

        // The reference key is capture-local. Compare the declared canvas ID,
        // and only use a key that still names a capture on the current surface.
        foreach (var group in project.Objects
                     .SelectMany(obj => obj.Surfaces)
                     .SelectMany(surface => surface.Captures.Select(capture => (surface, capture,
                         canvas: surface.ExternalRefs.GetValueOrDefault($"iiif:canvas:{capture.Id}"))))
                     .Where(item => !string.IsNullOrWhiteSpace(item.canvas))
                     .GroupBy(item => item.canvas!, StringComparer.Ordinal)
                     .Where(group => group.Select(item => item.surface.Id).Distinct().Count() > 1))
            rows.Add(new Overlap("iiif-canvas-id", group.Key,
                string.Join(", ", group.Select(item => $"{item.surface.Id}/{item.capture.Id}").Distinct()),
                "The same declared IIIF canvas is attached to captures on multiple surfaces; review source lineage."));

        return rows;
    }

    public static string ToJson(IReadOnlyList<Overlap> rows) =>
        System.Text.Json.JsonSerializer.Serialize(rows, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        });

    public static string ToCsv(IReadOnlyList<Overlap> rows)
    {
        var builder = new System.Text.StringBuilder("kind,value,entities,note\n");
        foreach (var row in rows)
            builder.AppendLine(string.Join(',', new[]
            {
                Quote(row.Kind), Quote(row.Value), Quote(row.Entities), Quote(row.Note),
            }));
        return builder.ToString();
    }

    private static string Quote(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
