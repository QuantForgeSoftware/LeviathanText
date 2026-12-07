using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeviathanText.Contracts;
using LeviathanText.Imaging;
using SkiaSharp;
using TorchSharp;
using static TorchSharp.torch;

namespace LeviathanText.Layout;

/// <summary>One training page: image path plus PAGE line bands in original pixel coordinates.</summary>
public sealed record LayoutTrainingPage(string Name, string ImagePath, IReadOnlyList<(int Top, int Bottom)> Bands);

/// <summary>Configuration for the patch/row CNN layout model.</summary>
public sealed record PatchLayoutOptions
{
    public int InputHeight { get; init; } = 256;

    /// <summary>
    /// Aspect-preserving preprocessing: width is derived from the page aspect and clamped to
    /// these bounds. A fixed width distorted different materials (M02a vs P01) differently.
    /// </summary>
    public int MinInputWidth { get; init; } = 64;
    public int MaxInputWidth { get; init; } = 512;
    public int Epochs { get; init; } = 120;
    public int BatchSize { get; init; } = 4;
    public double LearningRate { get; init; } = 1e-3;
    public double PositiveWeight { get; init; } = 3.0;
    public int Seed { get; init; } = 1234;

    /// <summary>Bands narrower than this many output rows are discarded after decoding.</summary>
    public int MinBandBins { get; init; } = 2;

    /// <summary>
    /// Fraction of each PAGE line box marked as positive during training. PAGE boxes in real
    /// corpora are often adjacent/overlapping, so a full-box mask has no gaps and cannot
    /// separate lines; the central core gives the model actual separation to learn.
    /// </summary>
    public double CoreFraction { get; init; } = 0.5;

    /// <summary>
    /// Decode expansion: predicted cores are expanded to this multiple of their height
    /// (centered) to approximate full line boxes for matching/cropping. Tuned on dev.
    /// </summary>
    public double ExpansionFactor { get; init; } = 1.6;

    /// <summary>Row-probability threshold selected on a dev split.</summary>
    public float Threshold { get; init; } = 0.5f;

    /// <summary>
    /// Training augmentation: random vertical scale/shift and intensity/noise. Aims to reduce
    /// dependence on one book's line pitch and scan tone (cross-material layout).
    /// </summary>
    public bool AugmentTraining { get; init; }
    public double AugmentScaleMin { get; init; } = 0.85;
    public double AugmentScaleMax { get; init; } = 1.15;
    public int AugmentShiftRows { get; init; } = 8;
    public double AugmentIntensityMin { get; init; } = 0.9;
    public double AugmentIntensityMax { get; init; } = 1.1;
    public double AugmentNoise { get; init; } = 0.03;
}

/// <summary>
/// Learned line-band detector: a small fully convolutional CNN over a height-normalized page
/// (single column). The model predicts a text-row probability per output row; bands are
/// decoded by thresholding and mapped back to the original frame. This replaces whole-row
/// ink statistics (which failed: docs/evaluation/layout-learned-comparison.md) with learned
/// local texture features.
///
/// Scope: horizontal, single-column pages. The width is collapsed deliberately, so column
/// structure is NOT modeled; multi-column/rotated layouts remain unsupported conditions.
/// </summary>
public sealed class PatchLayoutModel : IDisposable
{
    public const string Architecture = "patch-row-cnn-v2";
    public const string ModelVersion = "v2";
    private const string MetadataFileName = "layout-metadata.json";
    private const string WeightsFileName = "model.pt";
    private const string ModelCardFileName = "model-card.md";

    private sealed class SharedOwner(PatchCnn model)
    {
        public readonly object Gate = new();
        public readonly PatchCnn Model = model;
        public int References = 1;
    }

    private readonly SharedOwner _owner;
    private bool _disposed;
    private readonly PatchCnn _model;
    private readonly PatchLayoutOptions _options;
    private readonly string _modelHash;
    private readonly TrainedMetadata _metadata;

    private PatchLayoutModel(PatchCnn model, PatchLayoutOptions options, TrainedMetadata metadata)
    {
        _owner = new SharedOwner(model);
        _model = model;
        _options = options;
        _metadata = metadata;
        _modelHash = HashOf($"{Architecture}|{options.InputHeight}|{metadata.TrainedPages}|{metadata.Seed}");
    }

    private PatchLayoutModel(SharedOwner owner, PatchLayoutOptions options, TrainedMetadata metadata)
    {
        _owner = owner;
        _model = owner.Model;
        _options = options;
        _metadata = metadata;
        _modelHash = HashOf($"{Architecture}|{options.InputHeight}|{metadata.TrainedPages}|{metadata.Seed}");
    }

    private void RequireAlive() => ObjectDisposedException.ThrowIf(_disposed, this);

    private T Read<T>(Func<T> read)
    {
        lock (_owner.Gate) { RequireAlive(); return read(); }
    }

    public PatchLayoutOptions Options => Read(() => _options);
    public float Threshold => Read(() => _options.Threshold);
    public IReadOnlyList<string> TrainedPageNames => Read(() => _metadata.PageNames);
    public int EpochCount => Read(() => _metadata.Epochs);
    public double FinalTrainingLoss => Read(() => _metadata.FinalLoss);
    public IReadOnlyList<double> LossHistory => Read(() => _metadata.LossHistory);

    /// <summary>Release this wrapper; the last alias releases the shared native network.
    /// Operations across aliases serialize, and disposal waits for admitted operations.</summary>
    public void Dispose()
    {
        lock (_owner.Gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (--_owner.References == 0) _owner.Model.Dispose();
        }
    }

    private static PatchCnn CreateOwnedNetwork()
    {
        using var scope = NewDisposeScope();
        var model = new PatchCnn();
        foreach (var parameter in model.parameters()) parameter.DetachFromDisposeScope();
        return model;
    }

    /// <summary>Train a model. Pages are preprocessed (content crop + resize + normalization) once.</summary>
    public static PatchLayoutModel Train(
        IReadOnlyList<LayoutTrainingPage> pages,
        PatchLayoutOptions? options = null,
        Action<string>? log = null)
    {
        if (pages.Count == 0) throw new ArgumentException("Training needs at least one page.", nameof(pages));
        options ??= new PatchLayoutOptions();

        manual_seed(options.Seed);
        var prepared = pages.Select(page => PreparedPage.Create(page, options)).ToList();
        var model = CreateOwnedNetwork();
        try
        {
            using var trainingScope = NewDisposeScope();
            using var optimizer = new TorchSharp.Modules.Adam(model.parameters(), lr: options.LearningRate);
            using var posWeight = tensor((float)options.PositiveWeight);
            var rng = new Random(options.Seed);

            model.train();
            double lastLoss = 0;
            var lossHistory = new List<double>();
            for (int epoch = 0; epoch < options.Epochs; epoch++)
            {
                var order = Enumerable.Range(0, prepared.Count).OrderBy(_ => rng.Next()).ToList();
                double total = 0;
                int batches = 0;

                for (int i = 0; i < order.Count;)
                {
                    int width = prepared[order[i]].Width;
                    int j = i;
                    while (j < order.Count && j - i < options.BatchSize && prepared[order[j]].Width == width) j++;
                    var batch = order.GetRange(i, j - i);
                    i = j;
                    // Release activations and other temporary tensors after each optimizer step.
                    using var batchScope = NewDisposeScope();
                    Tensor input, target;
                    if (options.AugmentTraining)
                    {
                        (input, target) = BuildAugmentedBatch(prepared, batch, options, rng);
                    }
                    else
                    {
                        input = BuildInputs(prepared, batch, options);
                        target = BuildTargets(prepared, batch, options);
                    }

                    optimizer.zero_grad();
                    using var logits = model.forward(input);
                    // Weighted BCE (pos_weight semantics); TorchSharp's helper lacks pos_weight.
                    using var logP = torch.nn.functional.logsigmoid(logits);
                    using var negLogits = -logits;
                    using var logNotP = torch.nn.functional.logsigmoid(negLogits);
                    using var one = torch.ones_like(target);
                    using var weightedTarget = target * posWeight;
                    using var positive = weightedTarget * logP;
                    using var oneMinusTarget = one - target;
                    using var negative = oneMinusTarget * logNotP;
                    using var combined = positive + negative;
                    using var loss = combined.mean().neg();
                    loss.backward();
                    optimizer.step();

                    total += loss.item<float>();
                    batches++;
                }

                lastLoss = batches == 0 ? 0 : total / batches;
                lossHistory.Add(lastLoss);
                if (log is not null && ((epoch + 1) % 20 == 0 || epoch == 0))
                    log($"epoch {epoch + 1}/{options.Epochs}: bce={lastLoss:0.###}");
            }

            model.eval();
            var metadata = new TrainedMetadata
            {
                Architecture = Architecture,
                TrainingDataDigest = DataDigestOf(pages),
                InputHeight = options.InputHeight,
                MinInputWidth = options.MinInputWidth,
                MaxInputWidth = options.MaxInputWidth,
                Threshold = options.Threshold,
                MinBandBins = options.MinBandBins,
                CoreFraction = options.CoreFraction,
                ExpansionFactor = options.ExpansionFactor,
                Seed = options.Seed,
                Epochs = options.Epochs,
                FinalLoss = lastLoss,
                LossHistory = lossHistory,
                TrainedPages = prepared.Count,
                PageNames = [.. pages.Select(p => p.Name)],
                CreatedAt = DateTimeOffset.UtcNow,
                Note = "Pilot model trained from PAGE-derived line bands; labels are not specialist-adjudicated. " +
                       "Single-column pages only; width is collapsed and columns are not modeled.",
            };
            return new PatchLayoutModel(model, options, metadata);
        }
        catch { model.Dispose(); throw; }
    }

    /// <summary>A copy of this model with a different decode threshold (dev-selected).</summary>
    public PatchLayoutModel WithThreshold(float threshold)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            var alias = new PatchLayoutModel(_owner, _options with { Threshold = threshold },
                _metadata with { Threshold = threshold });
            checked { _owner.References++; }
            return alias;
        }
    }

    /// <summary>Per-output-row text probability for a page (diagnostics/threshold tuning).</summary>
    public float[] PredictRowProbabilities(SKBitmap page)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            using var inferenceScope = NewDisposeScope();
            var prepared = PreparedPage.Create(page, _options, name: "(inference)");
            using var input = BuildInputs([prepared], [0], _options);
            using var _ = no_grad();
            using var logits = _model.forward(input);
            using var probabilities = sigmoid(logits);
            return probabilities[0].cpu().data<float>().ToArray();
        }
    }

    /// <summary>Detect line bands on a page using the model's configured threshold.</summary>
    public LayoutResult Detect(SKBitmap page) => Detect(page, Threshold);

    public LayoutResult Detect(SKBitmap page, float threshold)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            var prepared = PreparedPage.Create(page, _options, name: "(inference)");
            var probabilities = Predict(prepared);
            return DecodePrepared(page, prepared, probabilities, threshold);
        }
    }

    /// <summary>Detect both writing columns when a clear gutter and two populated sides are present.</summary>
    public LayoutResult DetectColumns(SKBitmap page, bool rightToLeft)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            if (ProjectionProfileLayout.FindColumnBoundary(page) is not { } boundary)
                return Detect(page);

            string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{_modelHash}:columns:{rightToLeft}")));
            return DetectColumnsAtBoundary(page, boundary, rightToLeft, $"patch:{ModelVersion}-columns", hash) ?? Detect(page);
        }
    }

    /// <summary>Read both sides of an explicitly supplied vertical gutter in preview pixels.</summary>
    public LayoutResult DetectColumnsAt(SKBitmap page, int boundary, bool rightToLeft)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            if (boundary <= 0 || boundary >= page.Width)
                throw new ArgumentOutOfRangeException(nameof(boundary), "The gutter must be inside the page.");

            string method = $"patch:{ModelVersion}-supplied-gutter-columns";
            string recipe = FormattableString.Invariant($"{_modelHash}:supplied-gutter:{boundary}:{rightToLeft}");
            string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(recipe)));
            return DetectColumnsAtBoundary(page, boundary, rightToLeft, method, hash) ?? new LayoutResult([], method, hash);
        }
    }

    /// <summary>Read three or four columns separated by increasing vertical gutters in preview pixels.</summary>
    public LayoutResult DetectColumnsAt(SKBitmap page, IReadOnlyList<int> boundaries, bool rightToLeft)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            if (boundaries.Count is < 2 or > 3)
                throw new ArgumentOutOfRangeException(nameof(boundaries), "Supply two or three gutters.");

            string method = $"patch:{ModelVersion}-supplied-gutters-columns";
            string positions = string.Join(',', boundaries.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{_modelHash}:supplied-gutters:{positions}:{rightToLeft}")));
            var result = DetectColumnSlices(page, boundaries, rightToLeft, method, hash);
            return result ?? new LayoutResult([], method, hash);
        }
    }

    private LayoutResult? DetectColumnsAtBoundary(SKBitmap page, int boundary, bool rightToLeft, string method, string hash)
    {
        var result = DetectColumnSlices(page, [boundary], rightToLeft, method, hash);
        return result is null ? null : result with { ColumnBoundary = boundary, VerticalColumns = [] };
    }

    private LayoutResult? DetectColumnSlices(SKBitmap page, IReadOnlyList<int> boundaries, bool rightToLeft,
        string method, string hash)
    {
        int[] edges = [0, .. boundaries, page.Width];
        for (int i = 1; i < edges.Length; i++)
            if (edges[i] <= edges[i - 1])
                throw new ArgumentOutOfRangeException(nameof(boundaries), "Gutters must increase from left to right inside the page.");

        var columns = new List<DetectedColumn>(edges.Length - 1);
        var lines = new List<DetectedLine>();
        for (int position = 0; position < edges.Length - 1; position++)
        {
            int column = rightToLeft ? edges.Length - 2 - position : position;
            int left = edges[column], right = edges[column + 1];
            using var slice = new SKBitmap();
            if (!page.ExtractSubset(slice, new SKRectI(left, 0, right, page.Height)))
                return null;
            var detected = Detect(slice).Lines;
            if (detected.Count < 2)
                return null;

            columns.Add(new DetectedColumn(left, right, detected.Count));
            foreach (var line in detected)
                lines.Add(line with
                {
                    Left = line.Left + left,
                    Right = line.Right + left,
                    Id = new EntityId(EntityKind.Region, $"patch{lines.Count:x4}"),
                    OrderIndex = lines.Count,
                });
        }
        return new LayoutResult(lines, method, hash) { VerticalColumns = columns };
    }

    /// <summary>Try the tilted gutter only when the strict learned-column result used the full-width layout.</summary>
    public LayoutResult DetectColumns(SKBitmap page, bool rightToLeft, bool recoverTiltedGutter)
        => DetectColumns(page, rightToLeft, recoverTiltedGutter, checkFourColumns: false);

    /// <summary>Check a four-column candidate before the ordinary two-column detection when requested.</summary>
    public LayoutResult DetectColumns(SKBitmap page, bool rightToLeft, bool recoverTiltedGutter, bool checkFourColumns)
        => DetectColumns(page, rightToLeft, recoverTiltedGutter, checkFourColumns, checkThreeColumns: false);

    /// <summary>Check regular three- and four-column writing separately before ordinary column detection.</summary>
    public LayoutResult DetectColumns(SKBitmap page, bool rightToLeft, bool recoverTiltedGutter, bool checkFourColumns,
        bool checkThreeColumns)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            var proposals = checkFourColumns || checkThreeColumns
                ? MultiColumnGutterSearch.Propose(page, includeThree: checkThreeColumns, includeFour: true)
                : default;
            if (checkFourColumns && proposals.Four is { } nomination)
            {
                string positions = string.Join(',', nomination.Gutters.Select(x => x.ToString(CultureInfo.InvariantCulture)));
                string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{_modelHash}:four-column-search-v1:{positions}:{rightToLeft}")));
                var four = DetectColumnSlices(page, nomination.Gutters, rightToLeft, $"patch:{ModelVersion}-four-columns", hash);
                if (four is not null)
                {
                    int minimum = four.VerticalColumns.Min(column => column.LineCount);
                    int maximum = four.VerticalColumns.Max(column => column.LineCount);
                    bool oneSparseColumn = nomination.Score >= .75 && minimum * 5 >= maximum
                        && four.VerticalColumns.Count(column => column.LineCount * 4 >= maximum * 3) >= 3;
                    if (minimum >= 8 && (minimum * 4 >= maximum || oneSparseColumn))
                        return four;
                }
            }
            if (proposals.Three is { Score: >= .93 } three && (proposals.Four?.Score ?? 0) < .50)
            {
                string positions = string.Join(',', three.Gutters.Select(x => x.ToString(CultureInfo.InvariantCulture)));
                string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{_modelHash}:three-column-search-v1:{positions}:{rightToLeft}")));
                var layout = DetectColumnSlices(page, three.Gutters, rightToLeft, $"patch:{ModelVersion}-three-columns", hash);
                if (layout is not null && HasThreeWritingColumns(layout, page.Height))
                    return layout;
            }
            var strict = DetectColumns(page, rightToLeft);
            if (recoverTiltedGutter && strict.ColumnBoundary is null)
                strict = TiltedGutterRecovery.Recover(page, strict, rightToLeft, Detect);
            // Reassess a nearly vertical tilted split only if one proposed gutter
            // still covers the entire established boundary from top to bottom.
            double boundaryTolerance = page.Width * .032;
            if (!checkThreeColumns || strict.ColumnBoundary is not null
                || (strict.TiltedSplit is { } skewed && Math.Abs(skewed.TopX - skewed.BottomX) > boundaryTolerance)
                || StaggeredThreeColumnGutterSearch.Propose(page) is not { } staggered
                || (strict.TiltedSplit is { } tilted && !staggered.Any(position =>
                    Math.Abs(position - tilted.TopX) <= boundaryTolerance
                    && Math.Abs(position - tilted.BottomX) <= boundaryTolerance)))
                return strict;

            string staggeredPositions = string.Join(',', staggered.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            const string recipe = "staggered-three-columns";
            string staggeredHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{_modelHash}:{recipe}:{staggeredPositions}:{rightToLeft}")));
            var staggeredLayout = DetectColumnSlices(page, staggered, rightToLeft, $"patch:{ModelVersion}-{recipe}", staggeredHash);
            return staggeredLayout is not null && staggeredLayout.Lines.Count >= 1.45 * strict.Lines.Count
                && HasThreeWritingColumns(staggeredLayout, page.Height) ? staggeredLayout : strict;
        }
    }

    private static bool HasThreeWritingColumns(LayoutResult layout, int height)
    {
        // A clear gutter can still border parchment or divide one irregular writing column.
        int minimum = layout.VerticalColumns.Min(column => column.LineCount);
        int maximum = layout.VerticalColumns.Max(column => column.LineCount);
        if (minimum < 12 || minimum * 2 < maximum)
            return false;

        int offset = 0;
        foreach (var column in layout.VerticalColumns)
        {
            var rows = layout.Lines.Skip(offset).Take(column.LineCount).ToArray();
            offset += column.LineCount;
            int[] widths = rows.Select(row => row.Right - row.Left).Order().ToArray();
            if (widths[widths.Length / 2] < .62 * (column.Right - column.Left)
                || rows.Max(row => row.Bottom) - rows.Min(row => row.Top) < .55 * height)
                return false;
        }
        return true;
    }

    /// <summary>Decode bands from precomputed row probabilities (threshold tuning/analysis).</summary>
    public LayoutResult DetectFromProbabilities(SKBitmap page, float[] probabilities, float threshold)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            var prepared = PreparedPage.Create(page, _options, name: "(inference)");
            return DecodePrepared(page, prepared, probabilities, threshold);
        }
    }

    private float[] Predict(PreparedPage prepared)
    {
        using var inferenceScope = NewDisposeScope();
        using var input = BuildInputs([prepared], [0], _options);
        using var _ = no_grad();
        using var logits = _model.forward(input);
        using var probabilities = sigmoid(logits);
        return probabilities[0].cpu().data<float>().ToArray();
    }

    private LayoutResult DecodePrepared(
        SKBitmap page, PreparedPage prepared, float[] probabilities, float threshold)
    {
        // Ink threshold for horizontal extents/density: reuse the paper-relative calibration.
        var raster = new LayoutRaster(page);
        float inkThreshold = RowFeatureExtractor.CalibrateInkThreshold(raster);
        var bands = DecodeBands(probabilities, prepared, threshold, _options.MinBandBins);

        var lines = new List<DetectedLine>();
        foreach (var (top, bottom) in bands)
        {
            if (bottom - top < 2) continue;
            var (left, right, density) = RowFeatureExtractor.InkBounds(
                raster, top, bottom, inkThreshold, prepared.CropLeft, prepared.CropRight);
            lines.Add(new DetectedLine
            {
                Id = new EntityId(EntityKind.Region, $"patch{lines.Count:x4}"),
                Top = top,
                Bottom = bottom,
                Left = left,
                Right = right,
                OrderIndex = lines.Count,
                InkDensity = density,
            });
        }

        return new LayoutResult(lines, $"patch:{ModelVersion}", _modelHash);
    }

    public LayoutResult Detect(string imagePath)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            using var decoded = ImageDecoder.Decode(imagePath);
            return Detect(decoded.Bitmap);
        }
    }

    /// <summary>Save weights + metadata + model card into a package directory.</summary>
    public void Save(string directory)
    {
        lock (_owner.Gate)
        {
            RequireAlive();
            Directory.CreateDirectory(directory);
            var weightsPath = Path.Combine(directory, WeightsFileName);
            _model.save(weightsPath);
            var digest = DigestOf(weightsPath);
            var metadata = _metadata with
            {
                Threshold = _options.Threshold,
                WeightsDigest = digest,
                AugmentTraining = _options.AugmentTraining,
                AugmentScaleMin = _options.AugmentScaleMin,
                AugmentScaleMax = _options.AugmentScaleMax,
                AugmentShiftRows = _options.AugmentShiftRows,
                AugmentNoise = _options.AugmentNoise,
            };
            File.WriteAllText(Path.Combine(directory, MetadataFileName),
                JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(directory, ModelCardFileName), BuildModelCard(metadata));
        }
    }

    public static PatchLayoutModel Load(string directory)
    {
        var metadataPath = Path.Combine(directory, MetadataFileName);
        if (!File.Exists(metadataPath))
            throw new InvalidDataException($"Layout model metadata not found at {metadataPath}.");
        var metadata = JsonSerializer.Deserialize<TrainedMetadata>(File.ReadAllText(metadataPath))
            ?? throw new InvalidDataException("Layout model metadata is empty.");
        if (metadata.Architecture != Architecture)
            throw new InvalidDataException(
                $"Layout model architecture '{metadata.Architecture}' is not compatible with '{Architecture}'.");

        var weights = Path.Combine(directory, WeightsFileName);
        if (!File.Exists(weights))
            throw new InvalidDataException($"Layout model weights not found at {weights}.");
        if (!string.IsNullOrEmpty(metadata.WeightsDigest)
            && !string.Equals(DigestOf(weights), metadata.WeightsDigest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Layout model weights do not match the digest recorded in the metadata.");
        // Reject missing/tampered files before constructing native modules. Isolate
        // construction temporaries so a failed load cannot leak into the caller's scope.
        using var constructionScope = NewDisposeScope();
        var model = new PatchCnn();
        try
        {
            model.load(weights);
            model.eval();

            var options = new PatchLayoutOptions
            {
                InputHeight = metadata.InputHeight,
                MinInputWidth = metadata.MinInputWidth,
                MaxInputWidth = metadata.MaxInputWidth,
                Threshold = metadata.Threshold,
                MinBandBins = metadata.MinBandBins,
                CoreFraction = metadata.CoreFraction,
                ExpansionFactor = metadata.ExpansionFactor,
                Seed = metadata.Seed,
                Epochs = metadata.Epochs,
            };
            var loaded = new PatchLayoutModel(model, options, metadata);
            // Retain only the actual installed model parameters. Loading replaces
            // constructor tensors; its other temporaries must die with this scope.
            foreach (var parameter in model.parameters()) parameter.DetachFromDisposeScope();
            return loaded;
        }
        catch
        {
            model.Dispose();
            throw;
        }
    }

    // ---- decoding ----

    private static List<(int Top, int Bottom)> DecodeBands(
        float[] probabilities, PreparedPage page, float threshold, int minBands)
    {
        var bands = new List<(int, int)>();
        int start = -1;
        for (int row = 0; row <= probabilities.Length; row++)
        {
            bool on = row < probabilities.Length && probabilities[row] >= threshold;
            if (on && start < 0) start = row;
            if (!on && start >= 0)
            {
                int end = row;
                if (end - start >= minBands)
                {
                    int top = page.OutputRowToPixel(start);
                    int bottom = page.OutputRowToPixel(end);
                    if (bottom > top)
                    {
                        // Expand the core to approximate a full line box (calibration, tuned on dev).
                        int coreHeight = bottom - top;
                        int extra = (int)Math.Round(coreHeight * (page.ExpansionFactor - 1) / 2);
                        bands.Add((Math.Max(page.CropTop, top - extra), Math.Min(page.CropBottom, bottom + extra)));
                    }
                }
                start = -1;
            }
        }
        return bands;
    }

    /// <summary>One augmented batch; image and mask are transformed with the same geometry.</summary>
    private static (Tensor Inputs, Tensor Targets) BuildAugmentedBatch(
        IReadOnlyList<PreparedPage> prepared, IReadOnlyList<int> indices,
        PatchLayoutOptions options, Random rng)
    {
        int count = indices.Count;
        int height = options.InputHeight;
        int width = prepared[indices[0]].Width;
        var pixels = new float[count * height * width];
        var masks = new float[count * height];

        for (int b = 0; b < count; b++)
        {
            var page = prepared[indices[b]];
            double scale = options.AugmentScaleMin + rng.NextDouble() * (options.AugmentScaleMax - options.AugmentScaleMin);
            int shift = rng.Next(-options.AugmentShiftRows, options.AugmentShiftRows + 1);
            double intensity = options.AugmentIntensityMin + rng.NextDouble() * (options.AugmentIntensityMax - options.AugmentIntensityMin);
            double centre = height / 2.0;

            for (int y = 0; y < height; y++)
            {
                int sourceY = (int)Math.Round((y - shift - centre) / scale + centre);
                bool valid = sourceY >= 0 && sourceY < height;
                masks[b * height + y] = valid && page.Mask[sourceY] >= 0.5f ? 1f : 0f;
                for (int x = 0; x < width; x++)
                {
                    float value = valid ? page.Pixels[sourceY * width + x] * (float)intensity : 0f;
                    if (options.AugmentNoise > 0)
                    {
                        // Box-Muller for a bounded Gaussian noise sample.
                        double u1 = 1.0 - rng.NextDouble();
                        double u2 = rng.NextDouble();
                        value += (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2) * options.AugmentNoise);
                    }
                    pixels[(b * height + y) * width + x] = value;
                }
            }
        }

        return (tensor(pixels).reshape(count, 1, height, width),
                tensor(masks).reshape(count, height));
    }

    private static Tensor BuildInputs(
        IReadOnlyList<PreparedPage> prepared, IReadOnlyList<int> indices, PatchLayoutOptions options)
    {
        int count = indices.Count;
        int width = prepared[indices[0]].Width;
        if (indices.Any(index => prepared[index].Width != width))
            throw new InvalidOperationException("Batch samples must share the same preprocessed width.");
        int perSample = options.InputHeight * width;
        var pixels = new float[count * perSample];
        int cursor = 0;
        foreach (var index in indices)
            Array.Copy(prepared[index].Pixels, 0, pixels, (cursor++) * perSample, perSample);
        return tensor(pixels).reshape(count, 1, options.InputHeight, width);
    }

    private static Tensor BuildTargets(
        IReadOnlyList<PreparedPage> prepared, IReadOnlyList<int> indices, PatchLayoutOptions options)
    {
        int count = indices.Count;
        var mask = new float[count * options.InputHeight];
        int cursor = 0;
        foreach (var index in indices)
            Array.Copy(prepared[index].Mask, 0, mask, (cursor++) * options.InputHeight, options.InputHeight);
        return tensor(mask).reshape(count, options.InputHeight);
    }

    /// <summary>
    /// Reproducibility digest of the training list: sorted page name, image byte size and line
    /// band ranges. It identifies the data without copying it; it is not an image checksum.
    /// </summary>
    public static string DataDigestOf(IReadOnlyList<LayoutTrainingPage> pages) =>
        HashOf(string.Join("\n", pages
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}|{(File.Exists(p.ImagePath) ? new FileInfo(p.ImagePath).Length : 0)}|{p.Bands.Count}|" +
                         string.Join(';', p.Bands.OrderBy(b => b.Top).Select(b => $"{b.Top}-{b.Bottom}")))));

    private static string DigestOf(string path) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))
            .ToLowerInvariant();

    private string BuildModelCard(TrainedMetadata metadata)
    {
        var pages = metadata.PageNames.Count <= 8
            ? string.Join(", ", metadata.PageNames)
            : $"{string.Join(", ", metadata.PageNames.Take(4))} … ({metadata.PageNames.Count} pages)";
        return $"""
            # Layout model card — {metadata.Architecture}

            - Version: {ModelVersion}; created {metadata.CreatedAt:O}
            - Input: height {metadata.InputHeight}px, aspect-preserving width clamped to
              {metadata.MinInputWidth}–{metadata.MaxInputWidth}px; per-page ink normalization
            - Output: text-row probability per output row; threshold **{metadata.Threshold:0.00}**,
              minimum band {metadata.MinBandBins} rows, core fraction {metadata.CoreFraction:0.00},
              box expansion ×{metadata.ExpansionFactor:0.00}
            - Training: {metadata.TrainedPages} pages; seed {metadata.Seed}; {metadata.Epochs} epochs; final weighted BCE {metadata.FinalLoss:0.###}
            - Augmentation: {(metadata.AugmentTraining ? $"vertical scale {metadata.AugmentScaleMin:0.00}–{metadata.AugmentScaleMax:0.00}, shift ±{metadata.AugmentShiftRows} rows, noise {metadata.AugmentNoise:0.000}" : "none")}
            - Weights digest (SHA-256): `{metadata.WeightsDigest}`
            - Training-data digest (SHA-256 over sorted page names, image sizes and band ranges): `{metadata.TrainingDataDigest}`
            - Training pages: {pages}

            ## Scope and limitations

            Single-column, horizontal pages. The width axis is collapsed, so columns are not
            modeled. Metrics depend on the material and split; see the evaluation records under
            `docs/evaluation/layout-*.md`. This model is not a scholarly layout claim and does not
            replace manual correction. Threshold and expansion were selected on a development
            split; re-tune for a different material.
            """;
    }

    private static string HashOf(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    // ---- preprocessing ----

    private sealed class PreparedPage
    {
        public required float[] Pixels { get; init; }
        public required float[] Mask { get; init; }
        public required int CropLeft { get; init; }
        public required int CropTop { get; init; }
        public required int CropRight { get; init; }
        public required int CropBottom { get; init; }
        public required int OutputHeight { get; init; }
        public required int Width { get; init; }
        public required int Height { get; init; }
        public required double ExpansionFactor { get; init; }

        public int OutputRowToPixel(int row)
        {
            int cropHeight = CropBottom - CropTop;
            double y = CropTop + (double)row * cropHeight / OutputHeight;
            return (int)Math.Round(Math.Clamp(y, CropTop, CropBottom));
        }

        public static PreparedPage Create(LayoutTrainingPage page, PatchLayoutOptions options)
        {
            using var decoded = ImageDecoder.Decode(page.ImagePath);
            return Create(decoded.Bitmap, options, page.Name, page.Bands);
        }

        public static PreparedPage Create(SKBitmap bitmap, PatchLayoutOptions options, string name,
            IReadOnlyList<(int Top, int Bottom)>? bands = null)
        {
            var (left, top, right, bottom) = RowFeatureExtractor.ContentBounds(bitmap);
            int cropWidth = Math.Max(1, right - left);
            int cropHeight = Math.Max(1, bottom - top);
            int inputWidth = Math.Clamp(
                (int)Math.Round(options.InputHeight * (double)cropWidth / cropHeight),
                options.MinInputWidth, options.MaxInputWidth);

            using var resized = new SKBitmap(inputWidth, options.InputHeight,
                SKColorType.Bgra8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(resized))
            {
                canvas.Clear(SKColors.White);
                canvas.DrawBitmap(bitmap,
                    new SKRect(left, top, right, bottom),
                    new SKRect(0, 0, inputWidth, options.InputHeight),
                    new SKSamplingOptions(SKFilterMode.Linear));
            }

            var info = resized.Info;
            var bytes = resized.GetPixelSpan();
            int count = inputWidth * options.InputHeight;
            var pixels = new float[count];
            double sum = 0;
            for (int i = 0; i < count; i++)
            {
                int b = i * info.BytesPerPixel;
                float luminance = (0.299f * bytes[b + 2] + 0.587f * bytes[b + 1] + 0.114f * bytes[b]) / 255f;
                pixels[i] = 1f - luminance; // ink high
                sum += pixels[i];
            }
            GC.KeepAlive(resized);
            double mean = sum / count;
            double variance = 0;
            for (int i = 0; i < count; i++) variance += (pixels[i] - mean) * (pixels[i] - mean);
            double std = Math.Max(1e-3, Math.Sqrt(variance / count));
            for (int i = 0; i < count; i++) pixels[i] = (float)((pixels[i] - mean) / std);

            var mask = new float[options.InputHeight];
            if (bands is not null)
            {
                foreach (var (bandTop, bandBottom) in bands)
                {
                    double bandHeight = Math.Max(1, bandBottom - bandTop);
                    double inset = bandHeight * (1 - options.CoreFraction) / 2;
                    int from = (int)Math.Floor((bandTop + inset - top) * (double)options.InputHeight / cropHeight);
                    int to = (int)Math.Ceiling((bandBottom - inset - top) * (double)options.InputHeight / cropHeight);
                    if (to <= from) to = from + 1;
                    for (int row = Math.Max(0, from); row < Math.Min(options.InputHeight, to); row++)
                        mask[row] = 1f;
                }
            }

            return new PreparedPage
            {
                Pixels = pixels,
                Mask = mask,
                CropLeft = left,
                CropTop = top,
                CropRight = right,
                CropBottom = bottom,
                OutputHeight = options.InputHeight,
                ExpansionFactor = options.ExpansionFactor,
                Width = inputWidth,
                Height = options.InputHeight,
            };
        }
    }

    // ---- model ----

    private sealed class PatchCnn : nn.Module<Tensor, Tensor>
    {
        private readonly nn.Module<Tensor, Tensor> _conv1;
        private readonly nn.Module<Tensor, Tensor> _conv2;
        private readonly nn.Module<Tensor, Tensor> _conv3;
        private readonly nn.Module<Tensor, Tensor> _conv4;
        private readonly nn.Module<Tensor, Tensor> _head1;
        private readonly nn.Module<Tensor, Tensor> _head2;
        private readonly nn.Module<Tensor, Tensor> _headOut;

        public PatchCnn() : base(nameof(PatchCnn))
        {
            _conv1 = nn.Conv2d(1, 16, 3, padding: 1);
            _conv2 = nn.Conv2d(16, 32, 3, padding: 1);
            _conv3 = nn.Conv2d(32, 48, 3, padding: 1);
            _conv4 = nn.Conv2d(48, 64, 3, padding: 1);
            _head1 = nn.Conv1d(64, 64, 5, padding: 2);
            _head2 = nn.Conv1d(64, 64, 5, padding: 4, dilation: 2);
            _headOut = nn.Conv1d(64, 1, 1);
            RegisterComponents();
        }

        public override Tensor forward(Tensor input)
        {
            var x = torch.nn.functional.relu(_conv1.forward(input));
            x = torch.nn.functional.max_pool2d(x, new long[] { 1, 2 });
            x = torch.nn.functional.relu(_conv2.forward(x));
            x = torch.nn.functional.max_pool2d(x, new long[] { 1, 2 });
            x = torch.nn.functional.relu(_conv3.forward(x));
            x = torch.nn.functional.max_pool2d(x, new long[] { 1, 2 });
            x = torch.nn.functional.relu(_conv4.forward(x));
            x = torch.nn.functional.max_pool2d(x, new long[] { 1, 2 });

            // Collapse the (deliberately unmodeled) width axis, then a 1D head over rows.
            x = x.mean(new long[] { 3 });
            x = torch.nn.functional.relu(_head1.forward(x));
            x = torch.nn.functional.relu(_head2.forward(x));
            x = _headOut.forward(x); // B,1,H
            return x.squeeze(1);
        }
    }

    // ---- metadata ----

    private sealed record TrainedMetadata
    {
        public string Architecture { get; init; } = PatchLayoutModel.Architecture;
        public int InputHeight { get; init; }
        public int MinInputWidth { get; init; }
        public int MaxInputWidth { get; init; }
        public float Threshold { get; init; }
        public int MinBandBins { get; init; }
        public double CoreFraction { get; init; }
        public double ExpansionFactor { get; init; }
        public string WeightsDigest { get; init; } = "";
        public string TrainingDataDigest { get; init; } = "";
        public bool AugmentTraining { get; init; }
        public double AugmentScaleMin { get; init; }
        public double AugmentScaleMax { get; init; }
        public int AugmentShiftRows { get; init; }
        public double AugmentNoise { get; init; }
        public int Seed { get; init; }
        public int Epochs { get; init; }
        public double FinalLoss { get; init; }
        public IReadOnlyList<double> LossHistory { get; init; } = [];
        public int TrainedPages { get; init; }
        public IReadOnlyList<string> PageNames { get; init; } = [];
        public DateTimeOffset CreatedAt { get; init; }
        public string Note { get; init; } = "";
    }
}
