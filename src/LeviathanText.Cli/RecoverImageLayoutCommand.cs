using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Layout;

namespace LeviathanText.Cli;

internal static class RecoverImageLayoutCommand
{
    private static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static int Run(string[] args)
    {
        const string legacyOption = "--allow-legacy-unverified-capture";
        const string usage = "Use image recover-layout <learned.json> <projection.json> <output.json> [--guarded] [--allow-legacy-unverified-capture].";
        if (args.Length < 3)
            throw new ArgumentException(usage);
        var flags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var flag in args[3..])
            if (flag is not ("--guarded" or legacyOption) || !flags.Add(flag))
                throw new ArgumentException(usage);
        bool guarded = flags.Contains("--guarded");

        var (learned, learnedHash, learnedCapture, patchRows) = Read(args[0]);
        var (projection, projectionHash, donorCapture, donorRows) = Read(args[1]);
        bool verifiedCapture = learnedCapture is not null && donorCapture is not null;
        if (verifiedCapture && learnedCapture != donorCapture)
            throw new InvalidDataException("Saved readings identify different image SHA-256 digests.");
        if (!verifiedCapture)
        {
            if (!flags.Contains(legacyOption))
                throw new InvalidDataException($"Saved readings need matching image SHA-256 digests. Use {legacyOption} only after checking that legacy inputs came from the same capture.");
            bool namesProvided = learned.ContainsKey("image") || projection.ContainsKey("image");
            if (namesProvided && (learned["image"] is not JsonValue learnedImage ||
                !learnedImage.TryGetValue<string>(out string? imageName) || string.IsNullOrWhiteSpace(imageName) ||
                projection["image"] is not JsonValue projectionImage ||
                !projectionImage.TryGetValue<string>(out string? donorName) || imageName != donorName))
                throw new InvalidDataException("Legacy saved readings that identify an image must both give the same nonempty name.");
        }

        foreach (string field in new[] { "type", "recognition" })
            if (!JsonNode.DeepEquals(learned[field], projection[field]))
                throw new InvalidDataException($"Saved readings disagree on '{field}'.");

        var draft = learned["editionDraft"] as JsonObject;
        var donorDraft = projection["editionDraft"] as JsonObject;
        foreach (string field in new[] { "profile", "casePolicy" })
            if (!JsonNode.DeepEquals(draft?[field], donorDraft?[field]))
                throw new InvalidDataException("Saved edition drafts must use the same profile and case policy.");
        if (!JsonNode.DeepEquals(draft?["wordDivisionModelSha256"], donorDraft?["wordDivisionModelSha256"]))
            throw new InvalidDataException("Saved edition drafts must use the same local word-spacing model.");

        var selection = PatchProjectionRecovery.Select(patchRows.Select(row => row.Reading.Band).ToArray(),
            donorRows.Select(row => row.Reading.Band).ToArray());
        SavedRecoveryGuard.Decision? decision = null;
        if (guarded)
        {
            decision = selection.Recovered
                ? SavedRecoveryGuard.Check(patchRows.Select(row => row.Reading).ToArray(),
                    selection.Apply(patchRows, donorRows).Select(row => row.Reading).ToArray())
                : new("no-proposal", null, null, []);
            if (decision.Reason != "confirmed-duplicate")
                selection = new(patchRows.Length, 0, 0, null);
        }
        var result = new JsonObject
        {
            ["type"] = learned["type"]?.DeepClone(),
            ["lines"] = new JsonArray(selection.Apply(patchRows, donorRows).Select(row => row.Json.DeepClone()).ToArray()),
            ["layoutRecovery"] = JsonSerializer.SerializeToNode(new
            {
                method = PatchProjectionRecovery.Method,
                learnedSha256 = learnedHash,
                projectionSha256 = projectionHash,
                captureIdentity = verifiedCapture ? "sha256-match" : "legacy-unverified",
                learnedImageSha256 = learnedCapture,
                projectionImageSha256 = donorCapture,
                selection.PatchPrefixCount,
                projectionStartIndex = selection.ProjectionStart,
                projectionEndExclusiveIndex = selection.ProjectionEnd,
                projectionHeadIndex = selection.ProjectionHead,
                selection.Recovered,
            }, OutputJson),
        };
        if (decision is not null)
            result["layoutRecovery"]!["guard"] = JsonSerializer.SerializeToNode(decision, OutputJson);
        foreach (string field in new[] { "image", "recognition" })
            if (learned[field] is { } value) result[field] = value.DeepClone();
        if (verifiedCapture)
            result["imageSha256"] = learnedCapture;
        if (draft is not null)
        {
            result["editionDraft"] = new JsonObject
            {
                ["profile"] = draft["profile"]?.DeepClone(),
                ["casePolicy"] = draft["casePolicy"]?.DeepClone(),
                ["batches"] = new JsonArray(),
            };
            if (draft["wordDivisionModelSha256"] is { } spacingModel)
            {
                result["editionDraft"]!["wordDivisionModelSha256"] = spacingModel.DeepClone();
                result["editionDraft"]!["wordDivisionModel"] = draft["wordDivisionModel"]?.DeepClone();
                result["editionDraft"]!["provider"] = draft["provider"]?.DeepClone();
            }
        }

        string output = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, result.ToJsonString(OutputJson) + "\n");
            File.Move(temporary, output);
        }
        finally { File.Delete(temporary); }
        return 0;
    }

    private sealed record SavedRow(JsonObject Json, SavedRecoveryGuard.Reading Reading);

    private static (JsonObject Document, string Hash, string? CaptureSha256, SavedRow[] Rows) Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (JsonNode.Parse(bytes) is not JsonObject document ||
            document["type"]?.GetValue<string>() is not ("ocr" or "edition-draft") ||
            document["lines"] is not JsonArray lines || document.ContainsKey("layoutRecovery"))
            throw new InvalidDataException("Layout recovery requires original saved OCR or edition-draft JSON.");
        if (document["type"]?.GetValue<string>() == "edition-draft" &&
            ((document["editionDraft"] as JsonObject)?["profile"]?.GetValue<string>() is not { Length: > 0 }))
            throw new InvalidDataException("Saved edition drafts must identify their profile.");

        var rows = lines.Select(line =>
        {
            if (line is not JsonObject row ||
                row["text"] is not JsonValue text || !text.TryGetValue<string>(out string? reading) ||
                row["bbox"] is not JsonArray { Count: 4 } box)
                throw new InvalidDataException("Each saved row requires text and an integer bbox.");
            var coordinates = box.Select(item => item is JsonValue number && number.TryGetValue<int>(out int value)
                ? value : throw new InvalidDataException("Each saved row requires an integer bbox.")).ToArray();
            if (coordinates[0] < 0 || coordinates[1] < 0 ||
                coordinates[0] >= coordinates[2] || coordinates[1] >= coordinates[3])
                throw new InvalidDataException("Each saved row requires a positive-area bbox.");
            return new SavedRow(row, new(coordinates[0], coordinates[1], coordinates[2], coordinates[3], reading));
        }).ToArray();
        return (document, Convert.ToHexStringLower(SHA256.HashData(bytes)), ReadCaptureSha256(document), rows);
    }

    internal static string? ReadCaptureSha256(JsonObject document)
    {
        string? digest = null;

        void ReadDigest(JsonObject source, string field)
        {
            if (!source.TryGetPropertyValue("imageSha256", out var node))
                return;
            if (node is not JsonValue value || !value.TryGetValue<string>(out var hex) ||
                hex is not { Length: 64 } || !hex.All(char.IsAsciiHexDigit))
                throw new InvalidDataException($"'{field}' must be a 64-digit hexadecimal SHA-256 digest.");
            string canonical = hex.ToLowerInvariant();
            if (digest is not null && canonical != digest)
                throw new InvalidDataException($"'{field}' conflicts with another capture SHA-256 in the same document.");
            digest = canonical;
        }

        ReadDigest(document, "imageSha256");
        foreach (string receipt in new[] { "neonArchive", "neonReplay" })
            if (document[receipt] is JsonObject archive)
                ReadDigest(archive, $"{receipt}.imageSha256");
        return digest;
    }
}
