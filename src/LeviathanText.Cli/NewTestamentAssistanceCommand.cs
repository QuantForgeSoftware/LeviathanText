using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LeviathanText.Application;

namespace LeviathanText.Cli;

internal static class NewTestamentAssistanceCommand
{
    private const string ReviewType = "new-testament-review";
    private const int MaximumFileBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal sealed record ReviewFile(string Type, string SourceSha256, NewTestamentReview Review);

    internal static int Run(string[] args, NewTestamentReference? reference = null)
    {
        bool applying = args is ["apply", _, _, _];
        if (!applying && args is not ["assist", _, _])
            throw new ArgumentException("Use new-testament assist <ocr.json> <review.json> or new-testament apply <ocr.json> <review.json> <assisted.json>.");
        string output = Path.GetFullPath(args[^1]);
        if (Path.Exists(output) || new FileInfo(output).LinkTarget is not null)
            throw new IOException("Output already exists. Choose a new path to preserve raw OCR and prior reviews.");

        var sourceBytes = ReadBytes(args[1]);
        var raw = JsonNode.Parse(sourceBytes) as JsonObject;
        if (raw?["type"]?.GetValue<string>() != "ocr" || raw["lines"] is not JsonArray rows)
            throw new InvalidDataException("Reference assistance requires raw image OCR JSON (type ocr).");
        var lines = rows.Select(row => row is JsonObject obj && obj["text"] is JsonValue value
            && value.TryGetValue<string>(out var text) ? text
                : throw new InvalidDataException("Every raw OCR line must contain text.")).ToArray();
        string sourceSha256 = Digest(sourceBytes);
        string content;
        if (!applying)
        {
            var review = NewTestamentAssistance.Prepare(lines, reference: reference);
            content = JsonSerializer.Serialize(new ReviewFile(ReviewType, sourceSha256, review), Json);
        }
        else
        {
            var reviewBytes = ReadBytes(args[2]);
            var file = JsonSerializer.Deserialize<ReviewFile>(reviewBytes, Json);
            if (file is null || file.Type != ReviewType || file.SourceSha256 != sourceSha256 || file.Review is null)
                throw new InvalidDataException("The review belongs to different raw OCR bytes. Prepare a new review.");
            var result = NewTestamentAssistance.Apply(lines, file.Review, reference: reference);
            // The complete original document and all its model, image and geometry metadata remain separate.
            content = new JsonObject
            {
                ["type"] = "reference-assisted-ocr",
                ["sourceSha256"] = sourceSha256,
                ["reviewSha256"] = Digest(reviewBytes),
                ["rawOcr"] = raw,
                ["review"] = JsonSerializer.SerializeToNode(file.Review, Json),
                ["assisted"] = JsonSerializer.SerializeToNode(new
                {
                    lines = result.Lines.Select((text, index) => new { sourceLine = index, text }),
                    result.Corrected, result.Kept, result.Unreviewed,
                }, Json),
            }.ToJsonString(Json);
        }
        WriteNew(output, content);
        Console.WriteLine($"{(applying ? "reference-assisted reading" : "reference review")}: {output}");
        return 0;
    }

    private static byte[] ReadBytes(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaximumFileBytes) throw new InvalidDataException("Use an OCR or review JSON file of at most 16 MiB.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException("The input file changed while it was being read.");
        return bytes;
    }

    private static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void WriteNew(string output, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content + "\n");
            File.Move(temporary, output);
        }
        finally { File.Delete(temporary); }
    }
}
