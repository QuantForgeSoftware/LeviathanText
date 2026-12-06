using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Recognition;

namespace LeviathanText.Cli;

internal static class NeonOpticalArchive
{
    internal const string Suffix = ".neon-ocr.json";
    internal const string PartialSuffix = ".partial" + Suffix;
    internal const string Protocol = "leviathan-neon-optical-v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal sealed record Receipt(string Protocol, string Provider, string Model, string OpticalContractSha256,
        string ImageSha256, string LayoutSha256, IReadOnlyList<BatchReceipt> Batches, bool PartialPage = false);
    internal sealed record BatchReceipt(int FirstRowZeroBased, IReadOnlyList<string> OrderedCropSha256,
        string BatchSha256, string RowsSha256, NeonTokenUsage? Usage);
    internal sealed record Row(int[] Bbox, string Text);
    internal sealed record VerifiedFile(string OutputSha256, Receipt Receipt, IReadOnlyList<Row> Rows);

    internal static void ValidateOutput(string path, string format)
    {
        string full = NewOutputPath(path, format);
        if (full.EndsWith(PartialSuffix, StringComparison.Ordinal))
            throw new ArgumentException($"{PartialSuffix} is reserved for incomplete capture output.");
        string partial = PartialPath(full);
        if (Path.Exists(partial) || new FileInfo(partial).LinkTarget is not null)
            throw new IOException("A partial Neon capture already exists for this output. Use offline replay to reuse its completed batches.");
        string directory = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(directory);
        // Surface unwritable directories before the caller starts a hosted operation.
        using var probe = new FileStream(Path.Combine(directory, ".neon-capture-" + Guid.NewGuid().ToString("N")),
            FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, options: FileOptions.DeleteOnClose);
    }

    private static string NewOutputPath(string path, string format)
    {
        if (format != "json" || !path.EndsWith(Suffix, StringComparison.Ordinal))
            throw new ArgumentException($"Use --format json and a new output ending in {Suffix} with --neon-capture.");
        string full = Path.GetFullPath(path);
        if (Path.Exists(full) || new FileInfo(full).LinkTarget is not null)
            throw new IOException("Neon capture output already exists. Choose a new path.");
        return full;
    }

    internal static (string Content, string Sha256) ReadLayout(string path)
    {
        var bytes = File.ReadAllBytes(path);
        using var reader = new StreamReader(new MemoryStream(bytes));
        return (reader.ReadToEnd(), Hash(bytes));
    }

    internal static IOcrLineBatch StartBatch(IOcrLineModel model) => model is GeminiNeonRecognizer neon
        ? neon.StartCapturedImageBatch()
        : throw new ArgumentException("--neon-capture requires a Gemini 4 Neon recognizer.");

    internal static void WriteNew(string path, string opticalOutput, IOcrLineBatch batch, string imageSha256, string layoutSha256)
    {
        var capture = GeminiNeonRecognizer.ImageBatchCapture(batch)
            ?? throw new InvalidOperationException("Successful optical capture is unavailable.");
        WriteNew(path, opticalOutput, capture, imageSha256, layoutSha256);
    }

    internal static string? WritePartial(string output, string image, string linetype, IOcrLineBatch batch,
        string imageSha256, string layoutSha256, IReadOnlyList<(int Left, int Top, int Right, int Bottom)> boxes)
    {
        var capture = GeminiNeonRecognizer.ImageBatchCapture(batch);
        if (capture is null || capture.Batches.Count == 0)
            return null;
        if (capture.CompletedReadings.Count > boxes.Count)
            throw new InvalidDataException("Completed Neon readings are missing their original boxes.");
        string path = PartialPath(Path.GetFullPath(output));
        var data = new
        {
            type = "ocr",
            image,
            linetype,
            lines = capture.CompletedReadings.Select((text, index) =>
            {
                var box = boxes[index];
                return new Row([box.Left, box.Top, box.Right, box.Bottom], text);
            }),
        };
        WriteNew(path, JsonSerializer.Serialize(data, Json), capture, imageSha256, layoutSha256, partialPage: true);
        return path;
    }

    private static string PartialPath(string fullPath) => fullPath[..^Suffix.Length] + PartialSuffix;

    private static void WriteNew(string path, string opticalOutput, NeonOpticalCapture capture, string imageSha256,
        string layoutSha256, bool partialPage = false)
    {
        string full = NewOutputPath(path, "json");
        using var output = JsonDocument.Parse(opticalOutput);
        RequireMatchingImageIfDeclared(output.RootElement, imageSha256);
        var rows = ReadRows(output.RootElement);
        if (!capture.CompletedReadings.SequenceEqual(rows.Select(row => row.Text), StringComparer.Ordinal))
            throw new InvalidDataException("Neon output does not preserve the completed readings in request order.");
        var batches = capture.Batches.Select(batch =>
        {
            var range = ValidateRange(rows, batch.FirstRowZeroBased, batch.OrderedCropSha256.Count);
            return new BatchReceipt(batch.FirstRowZeroBased, batch.OrderedCropSha256,
                GeminiNeonRecognizer.OpticalBatchSha256(capture.OpticalContractSha256, batch.OrderedCropSha256),
                RowsHash(range), batch.Usage);
        }).ToArray();
        var receipt = new Receipt(Protocol, capture.Provider, capture.Model, capture.OpticalContractSha256,
            imageSha256, layoutSha256, batches, partialPage);
        Verify(receipt, rows);

        var document = JsonNode.Parse(opticalOutput)!.AsObject();
        document["neonArchive"] = JsonSerializer.SerializeToNode(receipt, Json);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            File.Move(temporary, full);
        }
        finally { File.Delete(temporary); }
    }

    internal static VerifiedFile Read(string file)
    {
        var bytes = File.ReadAllBytes(file);
        using var doc = JsonDocument.Parse(bytes);
        var rows = ReadRows(doc.RootElement);
        var receipt = doc.RootElement.GetProperty("neonArchive").Deserialize<Receipt>(Json)
            ?? throw new InvalidDataException("Missing Neon archive receipt.");
        Verify(receipt, rows);
        RequireMatchingImageIfDeclared(doc.RootElement, receipt.ImageSha256);
        return new(Hash(bytes), receipt, rows);
    }

    private static void RequireMatchingImageIfDeclared(JsonElement document, string expected)
    {
        if (document.TryGetProperty("imageSha256", out var declared) &&
            (declared.ValueKind != JsonValueKind.String ||
             !string.Equals(declared.GetString(), expected, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The OCR image SHA-256 differs from its Neon archive receipt.");
    }

    private static void Verify(Receipt receipt, Row[] rows)
    {
        if (receipt.Protocol != Protocol || receipt.Provider is not (GeminiNeonSettings.Google or GeminiNeonSettings.OpenCode) ||
            receipt.Model != GeminiNeonSettings.ModelId || !IsHash(receipt.OpticalContractSha256) ||
            !IsHash(receipt.ImageSha256) || !IsHash(receipt.LayoutSha256) || receipt.Batches is not { Count: > 0 })
            throw new InvalidDataException("Unsupported or incomplete Neon capture header.");
        int next = 0;
        foreach (var batch in receipt.Batches)
        {
            if (batch is null || batch.FirstRowZeroBased != next ||
                batch.OrderedCropSha256 is not { Count: >= 1 and <= GeminiNeonRecognizer.MaxImagesPerRequest } ||
                !batch.OrderedCropSha256.All(IsHash) ||
                batch.BatchSha256 != GeminiNeonRecognizer.OpticalBatchSha256(receipt.OpticalContractSha256, batch.OrderedCropSha256))
                throw new InvalidDataException("Neon capture has an invalid or out-of-order batch.");
            var range = ValidateRange(rows, next, batch.OrderedCropSha256.Count);
            if (batch.RowsSha256 != RowsHash(range))
                throw new InvalidDataException("Neon capture rows differ from the batch receipt.");
            if (batch.Usage is { } usage && (usage.InputTokens < 0 || usage.OutputTokens < 0 ||
                usage.ThinkingTokens < 0 || usage.CachedInputTokens < 0 || usage.TotalTokens < 0))
                throw new InvalidDataException("Neon archive token counts must be nonnegative when present.");
            next += range.Length;
        }
        if (next != rows.Length)
            throw new InvalidDataException("Neon capture does not cover every output row.");
    }

    private static Row[] ReadRows(JsonElement output)
    {
        if (output.GetProperty("type").GetString() != "ocr")
            throw new InvalidDataException("Neon capture requires raw OCR JSON.");
        var rows = output.GetProperty("lines").Deserialize<Row[]>(Json);
        if (rows is not { Length: > 0 } || rows.Any(row => row is null || row.Bbox is not { Length: 4 } || row.Text is null))
            throw new InvalidDataException("Neon capture output is missing an ordered reading or line box.");
        return rows;
    }

    private static Row[] ValidateRange(Row[] rows, int start, int count)
    {
        if (start < 0 || count < 1 || start > rows.Length - count)
            throw new InvalidDataException("Neon capture batch is outside its output rows.");
        return rows[start..(start + count)];
    }

    internal static bool IsHash(string? hash) => hash is { Length: 64 } &&
        hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static string RowsHash(Row[] rows) => Hash(JsonSerializer.SerializeToUtf8Bytes(rows, Json));
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
}
