using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Recognition;
using LeviathanText.Training;
using SkiaSharp;

namespace LeviathanText.Cli;

/// <summary>Previews exact, locally archived optical requests without constructing a hosted recognizer.</summary>
internal static partial class NeonBatchPreviewCommand
{
    // The December direct-Google experiments pinned this recognition assembly. The route and wire
    // contract were reproduced offline using that assembly's injected transport for every batch size.
    private const string LegacyGoogleAssembly = "180b4a834093c5d9d3004fa0e71929a31cf71f6feac51097d76b5ea2380aebc8";
    private const string LegacyGoogleContract = "8bc8994f39f6e87c2838ec2fad8d639803451ec6bee66b94e685450cc3d95606";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static int Run(string[] args, bool replay = false)
    {
        const string tail = " [--batch-size N] [--provider google|opencode] [--reuse-batches].";
        string usage = replay
            ? "Use image neon-replay <layout.page.xml> <output.json> --image <photo> --archive <frozen-run-dir> --package <local-package>" + tail
            : "Use image neon-preview <layout.page.xml> --image <photo> --archive <frozen-run-dir>" + tail;
        if (args.Length < (replay ? 8 : 5))
            throw new ArgumentException(usage);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        bool reuseBatches = false;
        for (int i = replay ? 2 : 1; i < args.Length; i++)
        {
            string option = args[i];
            if (option == "--reuse-batches" && !reuseBatches)
            {
                reuseBatches = true;
                continue;
            }
            bool known = option is "--image" or "--archive" or "--batch-size" or "--provider" ||
                (replay && option == "--package");
            if (!known || ++i == args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal)
                || !options.TryAdd(option, args[i]))
                throw new ArgumentException(usage);
        }
        var package = options.GetValueOrDefault("--package");
        if (!options.TryGetValue("--image", out var image) || !options.TryGetValue("--archive", out var archive) ||
            (replay && package is null))
            throw new ArgumentException(usage);
        string? output = replay ? Path.GetFullPath(args[1]) : null;
        if (output is not null && (Path.Exists(output) || new FileInfo(output).LinkTarget is not null))
            throw new IOException("Replay output already exists. Choose a new path.");
        var provider = options.GetValueOrDefault("--provider", GeminiNeonSettings.Google);
        var maxImages = GeminiNeonRecognizer.MaxImagesPerRequest;
        if (options.TryGetValue("--batch-size", out var size) &&
            (!int.TryParse(size, out maxImages) || maxImages < 1 || maxImages > GeminiNeonRecognizer.MaxImagesPerRequest))
            throw new ArgumentException($"Choose a --batch-size between 1 and {GeminiNeonRecognizer.MaxImagesPerRequest}.");

        string contract = GeminiNeonRecognizer.OpticalContractSha256(provider);
        var saved = ReadArchive(Path.GetFullPath(archive));
        var (byKey, conflicts, reusable) = IndexBatches(saved.Batches.Where(b => b.Provider == provider));
        using var decoded = ImageDecoder.Decode(image);
        byte[] layout = File.ReadAllBytes(args[0]);
        var candidate = ReadBatches(layout, decoded, maxImages);
        var fixedMisses = candidate.Where(crops => !reusable.Contains(BatchKey(contract, crops.Select(c => c.Sha256)))).ToArray();
        if (reuseBatches)
            candidate = PartitionForReuse(candidate.SelectMany(crops => crops).ToArray(), contract, maxImages, reusable,
                crop => (crop.Sha256, crop.ByteCount));

        if (output is not null)
            return WriteReplay(output, package!, image, decoded, Hash(layout), contract, provider, candidate,
                byKey, conflicts, reuseBatches);

        string imageSha256 = decoded.SourceChecksum.Digest;
        var compatible = saved.Batches.Where(b => b.Provider == provider && b.Contract == contract);
        // Track only current crop hashes, so the diagnostic index is bounded by this page.
        var withoutArchivedPng = candidate.SelectMany(batch => batch).Select(crop => crop.Sha256)
            .ToHashSet(StringComparer.Ordinal);
        int compatibleBatchesForCapture = 0;
        foreach (var batch in compatible)
        {
            if (batch.ImageSha256 == imageSha256) compatibleBatchesForCapture++;
            if (withoutArchivedPng.Count > 0) withoutArchivedPng.ExceptWith(batch.OrderedCropSha256);
        }
        var bySize = compatible.Where(b => b.Tokens?.InputTokens is not null)
            .ToLookup(b => b.Count, b => b.Tokens!.InputTokens!.Value);
        int hits = 0, ambiguous = 0;
        var rows = candidate.Select((crops, index) =>
        {
            var key = BatchKey(contract, crops.Select(c => c.Sha256));
            var matches = byKey[key].ToArray();
            bool conflict = conflicts.Contains(key);
            if (conflict) ambiguous++;
            else if (matches.Length > 0) hits++;
            var inputs = bySize[crops.Count].ToArray();
            return new
            {
                batch = index + 1,
                batchSha256 = key,
                status = conflict ? "ambiguous" : matches.Length > 0 ? "hit" : "miss",
                crops,
                archive = matches.Select(m => new { m.Output, m.OutputSha256, m.FirstRowZeroBased, rows = m.Count,
                    m.PartialPage, observedTokens = m.Tokens, m.ImageSha256, m.LayoutSha256 }),
                estimatedInputTokens = matches.Length == 0 && inputs.Length > 0
                    ? new { min = inputs.Min(), max = inputs.Max(), archivedSamples = inputs.Length }
                    : null,
            };
        }).ToArray();
        int uncachedCrops = 0, uncachedCropsWithoutExactArchivedPng = 0;
        foreach (var row in rows.Where(row => row.status != "hit"))
        {
            uncachedCrops += row.crops.Count;
            uncachedCropsWithoutExactArchivedPng += row.crops.Count(crop => withoutArchivedPng.Contains(crop.Sha256));
        }

        Console.WriteLine(JsonSerializer.Serialize(new
        {
            type = "neon-optical-batch-preview",
            provider,
            model = GeminiNeonSettings.ModelId,
            imageSha256,
            layoutSha256 = Hash(layout),
            opticalContractSha256 = contract,
            requestedBatchSize = maxImages,
            partition = reuseBatches ? "archive-aware" : "fixed-order",
            runtimeLimits = new
            {
                maxImages = GeminiNeonRecognizer.MaxImagesPerRequest,
                maxInlinePngBytes = GeminiNeonRecognizer.MaxInlinePngBytes,
                maxOutputTokens = GeminiNeonRecognizer.MaxOutputTokens,
                thinkingLevel = GeminiNeonRecognizer.ThinkingLevel,
            },
            inputEstimateBasis = "Observed range of compatible archived batches with the same crop count. This is not a token cap.",
            requestsMade = 0,
            reusableBatches = hits,
            unmatchedBatches = rows.Length - hits - ambiguous,
            ambiguousBatches = ambiguous,
            uncachedCrops,
            archiveCoverage = new
            {
                compatibleBatchesForCapture,
                uncachedCropsWithExactArchivedPng = uncachedCrops - uncachedCropsWithoutExactArchivedPng,
                uncachedCropsWithoutExactArchivedPng,
            },
            fixedOrderBaseline = new { unmatchedOrAmbiguousBatches = fixedMisses.Length, uncachedCrops = fixedMisses.Sum(crops => crops.Count) },
            verifiedArchiveBatches = saved.Batches.Count,
            unavailableArchiveBatches = saved.Unavailable,
            unsupportedArchivePlans = saved.UnsupportedPlans,
            verifiedCaptureFiles = saved.VerifiedCaptures,
            unavailableCaptureFiles = saved.UnavailableCaptures,
            batches = rows,
        }, Json));
        return 0;
    }

    private sealed record Crop(string Id, string Sha256, int ByteCount, int Width, int Height,
        [property: JsonIgnore] SKPoint[] Points, [property: JsonIgnore] bool IsPolygon);
    private sealed record SavedBatch(string Key, string Provider, string Contract, int Count, NeonTokenUsage? Tokens, string TextSha256,
        string Output, string OutputSha256, int FirstRowZeroBased, bool PartialPage, string[] Texts,
        string? ImageSha256, string LayoutSha256, IReadOnlyList<string> OrderedCropSha256);
    private sealed record Archive(List<SavedBatch> Batches, int Unavailable, int UnsupportedPlans,
        int VerifiedCaptures, int UnavailableCaptures);

    private static (ILookup<string, SavedBatch> ByKey, HashSet<string> Conflicts, HashSet<string> Reusable)
        IndexBatches(IEnumerable<SavedBatch> batches)
    {
        var byKey = batches.ToLookup(batch => batch.Key, StringComparer.Ordinal);
        // Repeated calls with the same inputs can produce different valid readings.
        var conflicts = byKey.Where(group => group.Select(batch => batch.TextSha256).Distinct(StringComparer.Ordinal).Skip(1).Any())
            .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var reusable = byKey.Select(group => group.Key).Where(key => !conflicts.Contains(key)).ToHashSet(StringComparer.Ordinal);
        return (byKey, conflicts, reusable);
    }

    private static List<List<T>> PartitionForReuse<T>(T[] crops, string contract, int maxImages,
        IReadOnlySet<string> reusable, Func<T, (string Sha256, int ByteCount)> fingerprint)
    {
        var cost = new (int UncachedCrops, int Requests, int Batches)[crops.Length + 1];
        var next = new int[crops.Length];
        for (int start = crops.Length - 1; start >= 0; start--)
        {
            var best = (int.MaxValue, int.MaxValue, int.MaxValue);
            var hashes = new List<string>();
            int bytes = 0;
            for (int end = start; end < crops.Length && hashes.Count < maxImages; end++)
            {
                var (sha256, byteCount) = fingerprint(crops[end]);
                bytes += byteCount;
                if (bytes > GeminiNeonRecognizer.MaxInlinePngBytes)
                    break;
                hashes.Add(sha256);
                bool hit = reusable.Contains(BatchKey(contract, hashes));
                var suffix = cost[end + 1];
                var alternative = (suffix.UncachedCrops + (hit ? 0 : hashes.Count),
                    suffix.Requests + (hit ? 0 : 1), suffix.Batches + 1);
                // Favor a longer current batch when suffix costs are equal.
                if (alternative.CompareTo(best) <= 0)
                {
                    best = alternative;
                    next[start] = end + 1;
                }
            }
            cost[start] = best;
        }
        var partition = new List<List<T>>();
        for (int start = 0; start < crops.Length; start = next[start])
            partition.Add([.. crops[start..next[start]]]);
        return partition;
    }

    private static List<List<Crop>> ReadBatches(byte[] layout, ImageDecoder.DecodedImage decoded, int maxImages)
    {
        using var text = new StreamReader(new MemoryStream(layout));
        var page = PageXml.Import(text.ReadToEnd(), new EntityId(EntityKind.Capture, "xml"), decoded.SourceChecksum);
        if ((page.WidthPx is int width && width != decoded.Bitmap.Width) ||
            (page.HeightPx is int height && height != decoded.Bitmap.Height))
            throw new InvalidDataException("The PAGE coordinates and the image dimensions differ.");
        var result = new List<List<Crop>>();
        var current = new List<Crop>();
        int bytes = 0;
        foreach (var line in page.Lines)
        {
            var polygon = line.Polygon.Count >= 3;
            var geometry = polygon ? line.Polygon : line.Baseline;
            if (geometry.Count < 2)
                continue;
            var points = geometry.Select(p => new SKPoint((float)p.X, (float)p.Y)).ToArray();
            using var crop = LineCropper.Extract(decoded.Bitmap, points,
                polygon ? GeminiNeonRecognizer.OpticalPolygonCrop : null).Bitmap;
            var (sha256, byteCount) = GeminiNeonRecognizer.FingerprintOpticalCrop(crop);
            if (current.Count == maxImages || bytes + byteCount > GeminiNeonRecognizer.MaxInlinePngBytes)
            {
                result.Add(current);
                current = [];
                bytes = 0;
            }
            current.Add(new(page.SourceIds.GetValueOrDefault(line.Id) ?? line.Id.ToString(), sha256,
                byteCount, crop.Width, crop.Height, points, polygon));
            bytes += byteCount;
        }
        if (current.Count > 0)
            result.Add(current);
        if (result.Count == 0)
            throw new InvalidDataException("No usable line geometry in the PAGE document.");
        return result;
    }

    private static int WriteReplay(string output, string package, string image, ImageDecoder.DecodedImage decoded,
        string layoutHash, string contract, string provider, IReadOnlyList<List<Crop>> candidate,
        ILookup<string, SavedBatch> archive, IReadOnlySet<string> conflicts, bool reuseBatches)
    {
        var planned = candidate.Select(crops =>
        {
            var key = BatchKey(contract, crops.Select(c => c.Sha256));
            bool ambiguous = conflicts.Contains(key);
            return (Crops: crops, Key: key, Ambiguous: ambiguous, Saved: ambiguous ? null : archive[key].FirstOrDefault());
        }).ToArray();
        var misses = planned.Where(batch => batch.Saved is null).SelectMany(batch => batch.Crops).ToArray();
        using var tensors = misses.Length == 0 ? null : TorchSharp.torch.NewDisposeScope();
        using var local = misses.Length == 0 ? null : OcrModelLoader.Load(package, allowPrivateAdaptation: true);
        IReadOnlyList<RecognitionResult> recognized = [];
        if (local is not null)
        {
            local.RequireStandardGeometry();
            var batch = local.StartBatch();
            foreach (var input in misses)
            {
                using var line = LineCropper.Extract(decoded.Bitmap, input.Points,
                    input.IsPolygon ? ((IOcrLineModel)local).PolygonCrop : null).Bitmap;
                batch.Add(line);
            }
            recognized = batch.Complete();
            if (recognized.Count != misses.Length)
                throw new InvalidDataException("Local recognizer returned a different number of lines.");
        }

        var rows = new List<object>();
        var receipts = new List<object>();
        int position = 0;
        foreach (var entry in planned)
        {
            string origin = entry.Saved is null ? "local-package" : "saved-neon-optical";
            receipts.Add(new
            {
                firstRowZeroBased = rows.Count,
                rows = entry.Crops.Count,
                batchSha256 = entry.Key,
                origin,
                archiveStatus = entry.Saved is not null ? "hit" : entry.Ambiguous ? "ambiguous" : "miss",
                archiveOutput = entry.Saved?.Output,
                archiveOutputSha256 = entry.Saved?.OutputSha256,
                archiveFirstRowZeroBased = entry.Saved?.FirstRowZeroBased,
                archivePartialPage = entry.Saved?.PartialPage,
                observedArchiveTokens = entry.Saved?.Tokens,
            });
            for (int i = 0; i < entry.Crops.Count; i++)
            {
                var crop = entry.Crops[i];
                rows.Add(new
                {
                    sourceLineId = crop.Id,
                    bbox = new[] { (int)Math.Floor(crop.Points.Min(p => p.X)), (int)Math.Floor(crop.Points.Min(p => p.Y)),
                        (int)Math.Ceiling(crop.Points.Max(p => p.X)), (int)Math.Ceiling(crop.Points.Max(p => p.Y)) },
                    text = entry.Saved is { } saved ? saved.Texts[i] : recognized[position++].Text,
                    recognitionSource = origin,
                    opticalCropSha256 = crop.Sha256,
                });
            }
        }

        var result = new
        {
            type = "ocr",
            image = Path.GetFileName(image),
            linetype = "auto",
            lines = rows,
            neonReplay = new
            {
                layoutSha256 = layoutHash,
                imageSha256 = decoded.SourceChecksum.Digest,
                archiveProvider = provider,
                archiveModel = GeminiNeonSettings.ModelId,
                opticalContractSha256 = contract,
                partition = reuseBatches ? "archive-aware" : "fixed-order",
                requestsMade = 0,
                savedNeonRows = rows.Count - misses.Length,
                localRows = misses.Length,
                localModel = local is null ? null : new
                {
                    name = local.ModelName,
                    weightsSha256 = local.CheckpointDigest,
                    trainingReceiptSha256 = local.TrainingReceiptDigest,
                    local.Attribution,
                    preprocessing = local.TransformDescription,
                },
                batches = receipts,
            },
        };
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(result, Json) + "\n");
            File.Move(temporary, output);
        }
        finally { File.Delete(temporary); }
        Console.WriteLine($"offline OCR: {output} ({rows.Count} lines, {rows.Count - misses.Length} saved Neon, {misses.Length} local)");
        return 0;
    }

    private static Archive ReadArchive(string root, string? legacySourceSha256 = null)
    {
        var batches = new List<SavedBatch>();
        int unavailable = 0, unsupported = 0;
        foreach (string path in Directory.EnumerateFiles(root, "*-plan.json").Order(StringComparer.Ordinal))
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using var document = JsonDocument.Parse(bytes);
                var plan = document.RootElement;
                if (!plan.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array ||
                    !plan.TryGetProperty("releaseModel", out var model) || model.GetString() != GeminiNeonSettings.ModelId ||
                    plan.GetProperty("pureGoogleSettings").GetProperty("Provider").GetString() != GeminiNeonSettings.Google ||
                    plan.GetProperty("cliPins").GetProperty("cli/LeviathanText.Recognition.dll").GetString() != LegacyGoogleAssembly)
                {
                    unsupported++;
                    continue;
                }
                string? planHash = null;
                foreach (var row in rows.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("chunks", out var chunks) ||
                        chunks.ValueKind != JsonValueKind.Array)
                    {
                        unavailable++;
                        continue;
                    }
                    if (legacySourceSha256 is not null &&
                        (!row.TryGetProperty("imageSha256", out var source) ||
                         source.ValueKind != JsonValueKind.String || !source.ValueEquals(legacySourceSha256)))
                        continue;

                    foreach (var chunk in chunks.EnumerateArray())
                    {
                        try { batches.Add(ReadSavedBatch(root, planHash ??= Hash(bytes), row, chunk)); }
                        catch (Exception ex) when (InvalidArchive(ex)) { unavailable++; }
                    }
                }
            }
            catch (Exception ex) when (InvalidArchive(ex)) { unsupported++; }
        }
        int verifiedCaptures = 0, unavailableCaptures = 0;
        foreach (string file in NeonOpticalArchive.EnumerateFiles(root).Order(StringComparer.Ordinal))
        {
            try
            {
                var verified = NeonOpticalArchive.Read(file);
                var receipt = verified.Receipt;
                foreach (var batch in receipt.Batches)
                {
                    var texts = verified.Rows.Skip(batch.FirstRowZeroBased).Take(batch.OrderedCropSha256.Count)
                        .Select(row => row.Text).ToArray();
                    batches.Add(new(batch.BatchSha256, receipt.Provider, receipt.OpticalContractSha256, texts.Length,
                        batch.Usage, Hash(JsonSerializer.SerializeToUtf8Bytes(texts)), Path.GetRelativePath(root, file),
                        verified.OutputSha256, batch.FirstRowZeroBased, receipt.PartialPage, texts,
                        receipt.ImageSha256, receipt.LayoutSha256, batch.OrderedCropSha256));
                }
                verifiedCaptures++;
            }
            catch (Exception ex) when (InvalidArchive(ex)) { unavailableCaptures++; }
        }
        return new(batches, unavailable, unsupported, verifiedCaptures, unavailableCaptures);
    }

    private static bool InvalidArchive(Exception exception) => exception is InvalidDataException or IOException or
        JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException or
        UnauthorizedAccessException;

    private static SavedBatch ReadSavedBatch(string root, string planHash, JsonElement row, JsonElement chunk)
    {
        var relative = chunk.GetProperty("layout").GetString()!;
        string layout = Path.GetFullPath(relative, root);
        var local = Path.GetRelativePath(root, layout);
        if (Path.IsPathRooted(local) || local == ".." || local.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException("Archive layout must be inside its archive directory.");
        string prefix = Path.Combine(Path.GetDirectoryName(layout)!, Path.GetFileNameWithoutExtension(layout));
        string output = prefix + "-raw.json";
        using var receipt = JsonDocument.Parse(File.ReadAllBytes(prefix + "-image-neon-receipt.json"));
        byte[] outputBytes = File.ReadAllBytes(output);
        var proof = receipt.RootElement;
        string layoutHash = chunk.GetProperty("layoutSha256").GetString()!;
        string? imageHash = proof.GetProperty("imageSha256").GetString();
        string outputHash = Hash(outputBytes);
        var pngs = chunk.GetProperty("nativePngAudit").EnumerateArray()
            .Select(png => png.GetProperty("sha256").GetString()!).ToArray();
        if (proof.GetProperty("stage").GetString() != "image" || proof.GetProperty("reader").GetString() != "neon" ||
            proof.GetProperty("planSha256").GetString() != planHash ||
            proof.GetProperty("batchLayoutSha256").GetString() != layoutHash ||
            proof.GetProperty("inputSha256").GetString() != layoutHash ||
            imageHash != row.GetProperty("imageSha256").GetString() ||
            proof.GetProperty("outputSha256").GetString() != outputHash || layoutHash != Hash(File.ReadAllBytes(layout)) ||
            proof.GetProperty("batchRows").GetInt32() != pngs.Length ||
            pngs.Length is < 1 or > GeminiNeonRecognizer.MaxImagesPerRequest ||
            pngs.Any(png => png is null || png.Length != 64 || !png.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f')))
            throw new InvalidDataException("Archive receipt does not match the pinned batch and output.");

        using var raw = JsonDocument.Parse(outputBytes);
        var outputLines = raw.RootElement.GetProperty("lines").EnumerateArray().ToArray();
        var boxes = chunk.GetProperty("boxes").EnumerateArray().ToArray();
        var usage = raw.RootElement.GetProperty("neonUsage").EnumerateArray().ToArray();
        var tokens = proof.GetProperty("tokens").Deserialize<NeonTokenUsage>(Json);
        if (raw.RootElement.GetProperty("type").GetString() != "ocr" || outputLines.Length != pngs.Length ||
            boxes.Length != pngs.Length || usage.Length != 1 || tokens is null || usage[0].Deserialize<NeonTokenUsage>(Json) != tokens ||
            !outputLines.Select(line => line.GetProperty("bbox")).Zip(boxes).All(pair => JsonElement.DeepEquals(pair.First, pair.Second)))
            throw new InvalidDataException("Archive output lines or usage do not match the receipt.");
        var texts = outputLines.Select(line => line.GetProperty("text").GetString()
            ?? throw new InvalidDataException("Archive output has a null reading.")).ToArray();
        return new(BatchKey(LegacyGoogleContract, pngs), GeminiNeonSettings.Google, LegacyGoogleContract, pngs.Length, tokens,
            Hash(JsonSerializer.SerializeToUtf8Bytes(texts)), Path.GetRelativePath(root, output), outputHash, 0, false, texts,
            NeonOpticalArchive.IsHash(imageHash) ? imageHash : null, layoutHash, pngs);
    }

    private static string BatchKey(string contract, IEnumerable<string> crops) =>
        GeminiNeonRecognizer.OpticalBatchSha256(contract, crops);

    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
}
