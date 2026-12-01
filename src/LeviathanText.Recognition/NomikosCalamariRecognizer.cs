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
    private readonly InferenceSession _session;
    private readonly string[] _characters;
    public string CodecHash { get; }

    public static void VerifyWeights(byte[] bytes)
    {
        if (bytes.Length != WeightsLength || Convert.ToHexStringLower(SHA256.HashData(bytes)) != WeightsSha256)
            throw new InvalidDataException("NOMIKOS ONNX weights do not match the published Greek checkpoint.");
    }

    public NomikosCalamariRecognizer(byte[] bytes)
    {
        VerifyWeights(bytes);
        using var options = new SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1 };
        _session = new InferenceSession(bytes, options);
        try
        {
            var metadata = _session.ModelMetadata.CustomMetadataMap;
            _characters = JsonSerializer.Deserialize<string[]>(metadata["charset"])!;
            if (_characters.Length != 259 || _characters[0] != "" || metadata["blank_index"] != "0" || metadata["line_height"] != "48")
                throw new InvalidDataException("Unexpected NOMIKOS character set or input height.");
            CodecHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', _characters))));
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    public IReadOnlyList<RecognitionResult> Recognize(IReadOnlyList<LineImage> lines)
    {
        var results = new List<RecognitionResult>(lines.Count);
        using var options = new RunOptions();
        foreach (var line in lines)
        {
            if (line.Height != LineHeight || line.BackgroundValue != 1f)
                throw new ArgumentException("NOMIKOS expects 48-pixel grayscale lines with a white background.", nameof(lines));
            var pixels = new float[line.Pixels.Length];
            for (int x = 0; x < line.Width; x++)
                for (int y = 0; y < LineHeight; y++)
                    pixels[x * LineHeight + y] = MathF.Round(line[y, x] * 255f);
            using var input = OrtValue.CreateTensorValueFromMemory<float>(pixels, [1, line.Width, LineHeight, 1]);
            using var length = OrtValue.CreateTensorValueFromMemory<long>([(long)line.Width], [1]);
            var inputs = new Dictionary<string, OrtValue> { ["image"] = input, ["image_lengths"] = length };
            using var outputs = _session.Run(options, inputs, ["logits", "out_len"]);
            int steps = checked((int)outputs[1].GetTensorDataAsSpan<long>()[0]);
            var scores = outputs[0].GetTensorDataAsSpan<float>()[..checked(steps * _characters.Length)];
            results.Add(Decode(scores));
        }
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

        string text = builder.ToString();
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
