using System.Buffers;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Core.Unicode;
using Microsoft.ML.OnnxRuntime;

namespace LeviathanText.Recognition;

/// <summary>Local CPU inference for the NOMIKOS Byzantine Greek line recognizer.</summary>
public sealed class NomikosCalamariRecognizer : ICtcRecognizer, IDisposable
{
    public const string PackageName = "nomikos-greek-calamari";
    public const string ModelId = "greek-calamari-v1";
    public const string Revision = "f281965c2828df55f1b59cea70485cbec345bf86";
    public const string WeightsSha256 = "ad92239e4c66096c833ae70c756529212adf10472fbe3ce1b558baa18a24006b";
    public const string WeightsFile = "nomikos-greek-calamari.onnx";
    public const int WeightsLength = 10_328_202;
    public const int LineHeight = 48;
    public const string ModelUrl = "https://huggingface.co/nomikos-project/greek-htr-calamari";
    public const string Attribution = "NOMIKOS Greek HTR (Calamari) by Astha Gupta and Krrish Agarwalla";
    private const string ContextualConcurrencyVariable = "LeviathanText__Recognition__ContextualConcurrency";
    private const int MinimumConcurrentLines = 32;
    // Simultaneous page requests may reserve at most one extra caller across the process.
    private static readonly SemaphoreSlim ContextualWorkerSlot = new(1, 1);
    private readonly InferenceSession _session;
    private readonly string[] _characters;
    private readonly bool _isAdaptation;
    private readonly CtcCharacterTrigrams? _language;
    public string CodecHash { get; }

    public static void VerifyWeights(byte[] bytes)
    {
        if (bytes.Length != WeightsLength || Convert.ToHexStringLower(SHA256.HashData(bytes)) != WeightsSha256)
            throw new InvalidDataException("NOMIKOS ONNX weights do not match the published Greek checkpoint.");
    }

    public NomikosCalamariRecognizer(byte[] bytes) : this(bytes, 259)
    {
    }

    /// <summary>Opens an explicitly identified adaptation of the published NOMIKOS input contract.</summary>
    public static NomikosCalamariRecognizer OpenAdaptation(byte[] bytes, string weightsSha256, int classes)
    {
        if (classes < 2 || classes > 4096 || !string.Equals(
            Convert.ToHexStringLower(SHA256.HashData(bytes)), weightsSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Adapted NOMIKOS weights do not match the private package manifest.");
        return new NomikosCalamariRecognizer(bytes, classes, isAdaptation: true);
    }

    private NomikosCalamariRecognizer(byte[] bytes, int classes, bool isAdaptation = false)
    {
        if (!isAdaptation) VerifyWeights(bytes);
        _isAdaptation = isAdaptation;
        using var options = new SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1 };
        _session = new InferenceSession(bytes, options);
        try
        {
            var metadata = _session.ModelMetadata.CustomMetadataMap;
            _characters = metadata.TryGetValue("charset", out var charset)
                ? JsonSerializer.Deserialize<string[]>(charset) ?? [] : [];
            if (_characters.Length != classes || _characters[0] != "" ||
                !metadata.TryGetValue("blank_index", out var blank) || blank != "0" ||
                !metadata.TryGetValue("line_height", out var height) || height != "48")
                throw new InvalidDataException("Unexpected NOMIKOS character set or input height.");
            if (isAdaptation && (_characters.Skip(1).Any(character => string.IsNullOrEmpty(character) ||
                !Rune.TryGetRuneAt(character, 0, out var rune) || rune.Utf16SequenceLength != character.Length) ||
                _characters.Distinct(StringComparer.Ordinal).Count() != classes))
                throw new InvalidDataException("The adapted NOMIKOS codec must contain one distinct Unicode scalar per nonblank class.");
            if (isAdaptation)
            {
                ValidateGraph(classes);
                if (metadata.TryGetValue(CtcCharacterTrigrams.MetadataKey, out var language))
                    _language = CtcCharacterTrigrams.Read(language, classes);
            }
            CodecHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', _characters))));
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    private void ValidateGraph(int classes)
    {
        if (_session.InputMetadata.Count != 2 || !_session.InputMetadata.TryGetValue("image", out var image) ||
            image.ElementType != typeof(float) || image.Dimensions is not [1, < 0, LineHeight, 1] ||
            !_session.InputMetadata.TryGetValue("image_lengths", out var lengths) ||
            lengths.ElementType != typeof(long) || lengths.Dimensions is not [1] ||
            !_session.OutputMetadata.TryGetValue("logits", out var logits) ||
            logits.ElementType != typeof(float) || logits.Dimensions is not [(1 or < 0), < 0, var count] || count != classes ||
            !_session.OutputMetadata.TryGetValue("out_len", out var outputLength) ||
            outputLength.ElementType != typeof(long) || outputLength.Dimensions is not [1])
            throw new InvalidDataException("The adapted model must use the NOMIKOS line inputs and CTC outputs.");
    }

    public IReadOnlyList<RecognitionResult> Recognize(IReadOnlyList<LineImage> lines)
        => RecognizeSequentially(lines, CancellationToken.None);

    internal IReadOnlyList<RecognitionResult> RecognizeBatch(IReadOnlyList<LineImage> lines, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (_language is null || lines.Count < MinimumConcurrentLines || !OperatingSystem.IsMacOS() ||
            RuntimeInformation.ProcessArchitecture != Architecture.Arm64 ||
            Environment.GetEnvironmentVariable(ContextualConcurrencyVariable) != "2" ||
            !ContextualWorkerSlot.Wait(0))
            return RecognizeSequentially(lines, cancellation);

        try
        {
            return RecognizeWithExtraCaller(lines, cancellation);
        }
        finally
        {
            ContextualWorkerSlot.Release();
        }
    }

    private IReadOnlyList<RecognitionResult> RecognizeWithExtraCaller(
        IReadOnlyList<LineImage> lines, CancellationToken cancellation)
    {
        var first = new List<int>();
        var second = new List<int>();
        long firstWidth = 0;
        long secondWidth = 0;
        foreach (int index in Enumerable.Range(0, lines.Count).OrderByDescending(index => lines[index].Width))
        {
            if (firstWidth <= secondWidth)
            {
                first.Add(index);
                firstWidth += lines[index].Width;
            }
            else
            {
                second.Add(index);
                secondWidth += lines[index].Width;
            }
        }
        first.Sort();
        second.Sort();

        var results = new RecognitionResult[lines.Count];
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try
        {
            // Both groups finish before the caller can dispose the session or persist a batch.
            Parallel.Invoke(new ParallelOptions { MaxDegreeOfParallelism = 2, TaskScheduler = TaskScheduler.Default },
                () => RecognizeGroup(first), () => RecognizeGroup(second));
        }
        catch (AggregateException error)
        {
            var failure = error.Flatten().InnerExceptions.FirstOrDefault(exception => exception is not OperationCanceledException);
            if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
            cancellation.ThrowIfCancellationRequested();
            throw;
        }
        cancellation.ThrowIfCancellationRequested();
        return results;

        void RecognizeGroup(List<int> indices)
        {
            try
            {
                var group = indices.Select(index => lines[index]).ToArray();
                var readings = RecognizeSequentially(group, stop.Token);
                for (int i = 0; i < indices.Count; i++)
                    results[indices[i]] = readings[i];
            }
            catch
            {
                stop.Cancel();
                throw;
            }
        }
    }

    private IReadOnlyList<RecognitionResult> RecognizeSequentially(
        IReadOnlyList<LineImage> lines, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var results = new List<RecognitionResult>(lines.Count);
        if (lines.Count == 0) return results;

        using var options = new RunOptions();
        float[] buffer = ArrayPool<float>.Shared.Rent(lines.Max(line => line.Pixels.Length));
        try
        {
            foreach (var line in lines)
            {
                cancellation.ThrowIfCancellationRequested();
                if (line.Height != LineHeight || line.BackgroundValue != 1f)
                    throw new ArgumentException("NOMIKOS expects 48-pixel grayscale lines with a white background.", nameof(lines));
                Memory<float> pixels = buffer.AsMemory(0, line.Pixels.Length);
                Span<float> tensorPixels = pixels.Span;
                for (int x = 0; x < line.Width; x++)
                    for (int y = 0; y < LineHeight; y++)
                        tensorPixels[x * LineHeight + y] = MathF.Round(line[y, x] * 255f);
                using var input = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, pixels, [1, line.Width, LineHeight, 1]);
                using var length = OrtValue.CreateTensorValueFromMemory<long>([(long)line.Width], [1]);
                var inputs = new Dictionary<string, OrtValue> { ["image"] = input, ["image_lengths"] = length };
                using var outputs = _session.Run(options, inputs, ["logits", "out_len"]);
                var outputLength = outputs[1].GetTensorDataAsSpan<long>();
                if (_isAdaptation && (outputLength.Length != 1 ||
                    outputs[0].GetTensorTypeAndShape().Shape is not [1, var time, var classes] ||
                    classes != _characters.Length || outputLength[0] < 0 || outputLength[0] > time))
                    throw new LeviathanException(new LeviathanError
                    {
                        Code = ErrorCode.ModelIncompatible, Scope = ModelId,
                        Message = "The adapted NOMIKOS graph returned an incompatible CTC output shape or length.",
                    });
                int steps = checked((int)outputLength[0]);
                var scores = outputs[0].GetTensorDataAsSpan<float>()[..checked(steps * _characters.Length)];
                results.Add(_language is { } language ? DecodeWithContext(scores, language) : Decode(scores));
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(buffer, clearArray: true);
        }
        cancellation.ThrowIfCancellationRequested();
        return results;
    }

    private RecognitionResult Decode(ReadOnlySpan<float> logits)
    {
        var tokens = new List<int>();
        var probabilities = new List<double>();
        var builder = new StringBuilder();
        int previous = 0;
        for (int offset = 0; offset < logits.Length; offset += _characters.Length)
        {
            var row = logits.Slice(offset, _characters.Length);
            int best = 0;
            for (int i = 1; i < row.Length; i++)
                if (row[i] > row[best]) best = i;
            if (best != 0)
            {
                double sum = 0;
                foreach (float value in row) sum += Math.Exp(value - row[best]);
                double probability = 1.0 / sum;
                if (previous != best)
                {
                    tokens.Add(best);
                    builder.Append(_characters[best]);
                    probabilities.Add(probability);
                }
                else probabilities[^1] = Math.Max(probabilities[^1], probability);
            }
            previous = best;
        }

        return BuildResult(builder.ToString(), tokens, probabilities);
    }

    private RecognitionResult DecodeWithContext(ReadOnlySpan<float> scores, CtcCharacterTrigrams language)
    {
        int frames = scores.Length / _characters.Length;
        if (frames == 0) return new RecognitionResult(string.Empty, [], []);
        // Keep long model outputs on the bounded-memory acoustic decoder.
        if (frames > 2048 || scores.Length > 1_500_000) return Decode(scores);
        var rows = new double[frames][];
        for (int frame = 0; frame < frames; frame++)
        {
            var row = new double[_characters.Length];
            rows[frame] = row;
            double best = double.NegativeInfinity;
            for (int c = 0; c < row.Length; c++)
            {
                double value = scores[frame * row.Length + c];
                if (!double.IsFinite(value))
                    throw new InvalidDataException("The private NOMIKOS contextual decoder requires finite CTC scores.");
                row[c] = value;
                best = Math.Max(best, value);
            }
            double sum = 0;
            foreach (double value in row) sum += Math.Exp(value - best);
            double shiftedLogSum = Math.Log(sum);
            for (int c = 0; c < row.Length; c++) row[c] = (row[c] - best) - shiftedLogSum;
        }
        var tokens = CtcBeamDecoder.ContextualPrefixBeamSearch(rows, language);
        var confidences = CtcBeamDecoder.BestContextualAlignment(rows, tokens).Select(frame => frame.Probability).ToArray();
        return BuildResult(string.Concat(tokens.Select(c => _characters[c])), tokens, confidences);
    }

    private static RecognitionResult BuildResult(string text, IReadOnlyList<int> tokens, IReadOnlyList<double> probabilities)
    {
        var spans = new List<GraphemeConfidence>();
        // The pinned codec emits one scalar per token. A combining cluster takes its least confident scalar.
        foreach (var cluster in Graphemes.Enumerate(text))
        {
            int end = cluster.StartScalar + ScalarText.ScalarLength(cluster.Text);
            double confidence = probabilities[cluster.StartScalar];
            for (int i = cluster.StartScalar + 1; i < end; i++)
                confidence = Math.Min(confidence, probabilities[i]);
            spans.Add(new(cluster.StartScalar, end, Confidence.Of(confidence, ConfidenceScale.RawModelProbability)));
        }
        return new RecognitionResult(text, tokens, spans);
    }

    public void Dispose() => _session.Dispose();
}
