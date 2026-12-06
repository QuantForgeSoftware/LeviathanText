using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Recognition;

namespace LeviathanText.Cli;

internal static class NeonOpticalArchive
{
    internal const string Suffix = ".neon-ocr.json";
    internal const string PartialSuffix = ".partial" + Suffix;
    internal const string Protocol = "leviathan-neon-optical-v1";
    private const string CheckpointSuffix = ".neon-capture-batches";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal sealed record Receipt(string Protocol, string Provider, string Model, string OpticalContractSha256,
        string ImageSha256, string LayoutSha256, IReadOnlyList<BatchReceipt> Batches, bool PartialPage = false);
    internal sealed record BatchReceipt(int FirstRowZeroBased, IReadOnlyList<string> OrderedCropSha256,
        string BatchSha256, string RowsSha256, NeonTokenUsage? Usage);
    internal sealed record Row(int[] Bbox, string Text);
    internal sealed record VerifiedFile(string OutputSha256, Receipt Receipt, IReadOnlyList<Row> Rows);

    internal sealed class OutputClaim(string path, string checkpoints, FileStream owner) : IDisposable
    {
        private readonly List<(string Path, string Sha256)> _published = [];
        private string? _checkpointOwner;

        internal string FullPath { get; } = path;

        internal void PublishCheckpoint(int firstRow, Func<string, string> write)
        {
            if (_checkpointOwner is null)
            {
                if (Path.Exists(checkpoints) || new DirectoryInfo(checkpoints).LinkTarget is not null)
                    throw new IOException("The Neon checkpoint location is already occupied.");
                Directory.CreateDirectory(checkpoints);
                if (new DirectoryInfo(checkpoints).LinkTarget is not null)
                    throw new IOException("The Neon checkpoint directory cannot be a symbolic link.");
                string marker = Path.Combine(checkpoints, ".owner-" + Guid.NewGuid().ToString("N"));
                using (new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                _checkpointOwner = marker;
            }
            if (!OwnsCheckpointDirectory(_checkpointOwner))
                throw new IOException("The Neon capture lost ownership of its checkpoint directory.");

            string checkpoint = Path.Combine(checkpoints, $"batch-{firstRow:D6}" + PartialSuffix);
            _published.Add((checkpoint, write(checkpoint)));
        }

        internal void RemovePublishedCheckpoints()
        {
            try
            {
                if (_checkpointOwner is not { } marker || !OwnsCheckpointDirectory(marker))
                    return;
                foreach (var (file, digest) in _published)
                {
                    if (!OwnsCheckpointDirectory(marker))
                        return;
                    var current = new FileInfo(file);
                    if (current.LinkTarget is null && current.Exists && Hash(File.ReadAllBytes(file)) == digest)
                        File.Delete(file);
                }
                if (!OwnsCheckpointDirectory(marker))
                    return;
                bool otherwiseEmpty = Directory.EnumerateFileSystemEntries(checkpoints).All(entry => entry == marker);
                File.Delete(marker);
                if (otherwiseEmpty)
                    Directory.Delete(checkpoints);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("The Neon capture was saved. Some batch checkpoints could not be removed.");
            }
        }

        private bool OwnsCheckpointDirectory(string marker) => new DirectoryInfo(checkpoints).LinkTarget is null &&
            new FileInfo(marker) is { LinkTarget: null, Exists: true };

        public void Dispose() => owner.Dispose();
    }

    internal static OutputClaim AcquireOutput(string path, string format)
    {
        string full = NewOutputPath(path, format);
        if (full.EndsWith(PartialSuffix, StringComparison.Ordinal))
            throw new ArgumentException($"{PartialSuffix} is reserved for incomplete capture output.");
        string directory = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(directory);
        string stem = "." + Path.GetFileName(full)[..^Suffix.Length];
        string lockPath = Path.Combine(directory, stem + ".neon-capture.lock");
        if (new FileInfo(lockPath).LinkTarget is not null)
            throw new IOException("A Neon capture lock cannot be a symbolic link.");
        FileStream owner;
        try { owner = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException ex) { throw new IOException("The Neon capture destination could not be reserved.", ex); }
        // Leave the lock file in place so every caller locks the same file, including after an interruption.
        try
        {
            NewOutputPath(full, format);
            string partial = PartialPath(full);
            if (Path.Exists(partial) || new FileInfo(partial).LinkTarget is not null)
                throw new IOException("A partial Neon capture already exists for this output. Use offline replay to reuse its completed batches.");
            string checkpoints = Path.Combine(directory, stem + CheckpointSuffix);
            if (Path.Exists(checkpoints) || new DirectoryInfo(checkpoints).LinkTarget is not null)
                throw new IOException("An interrupted Neon capture has checkpoints for this output. Use offline replay to reuse its completed batches.");
            // A preexisting lock could be writable even when the directory is unwritable.
            using var probe = new FileStream(Path.Combine(directory, ".neon-capture-" + Guid.NewGuid().ToString("N")),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, options: FileOptions.DeleteOnClose);
            return new OutputClaim(full, checkpoints, owner);
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }

    internal static IEnumerable<string> EnumerateFiles(string root)
    {
        foreach (string file in Directory.EnumerateFiles(root, "*" + Suffix))
            yield return file;
        foreach (string directory in Directory.EnumerateDirectories(root, ".*" + CheckpointSuffix))
        {
            if (new DirectoryInfo(directory).LinkTarget is not null)
                continue;
            string[] files;
            try { files = Directory.GetFiles(directory, "batch-*" + PartialSuffix); }
            catch (DirectoryNotFoundException) { continue; } // A live capture finished and consolidated its checkpoints.
            foreach (string file in files)
                yield return file;
        }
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

    internal static IOcrLineBatch StartBatch(IOcrLineModel model, OutputClaim output, string image, string linetype,
        string imageSha256, string layoutSha256, IReadOnlyList<(int Left, int Top, int Right, int Bottom)> boxes) =>
        model is GeminiNeonRecognizer neon
        ? neon.StartCapturedImageBatch(default, completed =>
        {
            var original = completed.Batches.Single();
            var rebased = completed with { Batches = [original with { FirstRowZeroBased = 0 }] };
            output.PublishCheckpoint(original.FirstRowZeroBased, path =>
                WritePartialCapture(path, image, linetype, rebased, imageSha256, layoutSha256, boxes, original.FirstRowZeroBased));
        })
        : throw new ArgumentException("--neon-capture requires a Gemini 4 Neon recognizer.");

    internal static void WriteCompleted(OutputClaim output, string opticalOutput, IOcrLineBatch batch, string imageSha256, string layoutSha256)
    {
        var capture = GeminiNeonRecognizer.ImageBatchCapture(batch)
            ?? throw new InvalidOperationException("Successful optical capture is unavailable.");
        WriteNew(output.FullPath, opticalOutput, capture, imageSha256, layoutSha256);
        output.RemovePublishedCheckpoints();
    }

    internal static string? WritePartial(OutputClaim output, string image, string linetype, IOcrLineBatch batch,
        string imageSha256, string layoutSha256, IReadOnlyList<(int Left, int Top, int Right, int Bottom)> boxes)
    {
        var capture = GeminiNeonRecognizer.ImageBatchCapture(batch);
        if (capture is null || capture.Batches.Count == 0)
            return null;
        string path = PartialPath(output.FullPath);
        WritePartialCapture(path, image, linetype, capture, imageSha256, layoutSha256, boxes, firstBox: 0);
        output.RemovePublishedCheckpoints();
        return path;
    }

    private static string WritePartialCapture(string path, string image, string linetype, NeonOpticalCapture capture,
        string imageSha256, string layoutSha256, IReadOnlyList<(int Left, int Top, int Right, int Bottom)> boxes, int firstBox)
    {
        if (capture.CompletedReadings.Count > boxes.Count - firstBox)
            throw new InvalidDataException("Completed Neon readings are missing their original boxes.");
        var data = new
        {
            type = "ocr",
            image,
            imageSha256,
            linetype,
            lines = capture.CompletedReadings.Select((text, index) =>
            {
                var box = boxes[firstBox + index];
                return new Row([box.Left, box.Top, box.Right, box.Bottom], text);
            }),
        };
        return WriteNew(path, JsonSerializer.Serialize(data, Json), capture, imageSha256, layoutSha256, partialPage: true);
    }

    private static string PartialPath(string fullPath) => fullPath[..^Suffix.Length] + PartialSuffix;

    private static string WriteNew(string path, string opticalOutput, NeonOpticalCapture capture, string imageSha256,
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
        var bytes = Encoding.UTF8.GetBytes(document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, full);
        }
        finally
        {
            if (created)
                File.Delete(temporary);
        }
        return Hash(bytes);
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
