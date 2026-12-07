using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Core.Unicode;

namespace LeviathanText.AI;

/// <summary>Apply a locally fitted Greek word-boundary model to a separate edition draft.</summary>
public sealed class GreekWordSpacingModel
{
    public const string Profile = "greek-local-word-spacing-v1";
    private const int MaximumModelBytes = 16 * 1024 * 1024;
    private static readonly (int Left, int Right)[] NGramPairs =
        [(1, 1), (1, 2), (2, 1), (2, 2), (1, 3), (3, 1), (2, 3), (3, 2), (3, 3), (3, 4), (4, 3), (4, 4)];

    private readonly Configuration _configuration;

    private GreekWordSpacingModel(Configuration configuration, string sha256)
    {
        _configuration = configuration;
        Sha256 = sha256;
    }

    public string Sha256 { get; }

    public static GreekWordSpacingModel Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is < 1 or > MaximumModelBytes)
            throw new InvalidDataException("Supply a local Greek word-spacing model of up to 16 MiB.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("The local Greek word-spacing model changed while reading.");

        Configuration? model;
        try
        {
            model = JsonSerializer.Deserialize<Configuration>(bytes, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The local Greek word-spacing model must be valid JSON.", error);
        }
        if (model is not { FormatVersion: 1, Features: not null, Lexicon: not null, Weights: not null }
            || !double.IsFinite(model.AdditionThreshold) || model.AdditionThreshold is <= 0 or >= 1
            || model.RemovalThreshold is { } stop && (!double.IsFinite(stop) || stop <= 0 || stop >= model.AdditionThreshold)
            || model.Features.Count == 0 || model.Features.Count != model.Weights.Length
            || model.Features.Values.Distinct().Count() != model.Weights.Length
            || model.Features.Values.Any(index => index < 0 || index >= model.Weights.Length)
            || model.Weights.Any(value => !double.IsFinite(value) || Math.Abs(value) > 1_000)
            || model.Lexicon.Any(pair => pair.Key.Length == 0 || pair.Value <= 0))
            throw new InvalidDataException("The local Greek word-spacing model has invalid thresholds, features or weights.");

        return new GreekWordSpacingModel(model, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    public sealed record Rendering(string Text, int[] InsertedBoundaries, int[] RemovedSpaces);

    public Rendering Render(string text)
    {
        var units = Split(text);
        var added = new List<int>();
        var removed = new List<int>();
        for (int i = 1; i < units.Count; i++)
        {
            if (!Eligible(units, i)) continue;
            var current = units[i];
            double probability = Probability(units, i);
            if (current.Offset == units[i - 1].End)
            {
                if (probability >= _configuration.AdditionThreshold)
                    added.Add(current.Offset);
            }
            else if (_configuration.RemovalThreshold is { } threshold && probability <= threshold
                && current.Offset == units[i - 1].End + 1 && text[current.Offset - 1] == ' ')
                removed.Add(current.Offset - 1);
        }
        if (added.Count == 0 && removed.Count == 0)
            return new Rendering(text, [], []);

        var output = new StringBuilder(text.Length + added.Count - removed.Count);
        var insertions = added.ToHashSet();
        var deletions = removed.ToHashSet();
        for (int i = 0; i < text.Length; i++)
        {
            if (insertions.Contains(i)) output.Append(' ');
            if (!deletions.Contains(i)) output.Append(text[i]);
        }
        var offsets = ScalarText.Utf16ToScalarMap(text);
        return new Rendering(output.ToString(), added.Select(position => offsets[position]).ToArray(),
            removed.Select(position => offsets[position]).ToArray());
    }

    private sealed record Configuration(int FormatVersion, double AdditionThreshold, double? RemovalThreshold,
        Dictionary<string, int> Lexicon, Dictionary<string, int> Features, double[] Weights);

    private readonly record struct Unit(int Offset, int End, char? Base, bool Protected);

    private static List<Unit> Split(string text)
    {
        var units = new List<Unit>();
        var graphemes = StringInfo.GetTextElementEnumerator(text);
        while (graphemes.MoveNext())
        {
            string grapheme = graphemes.GetTextElement();
            if (string.IsNullOrWhiteSpace(grapheme)) continue;
            string decomposed = grapheme.Normalize(NormalizationForm.FormD);
            var original = Rune.GetRuneAt(decomposed, 0);
            var first = Rune.ToLowerInvariant(original);
            char? greek = EditionDraftText.IsGreekLetter(first) && first.Value <= char.MaxValue
                && first.Value is not ('ϗ' or 'ϛ' or 'ϟ' or 'ϡ')
                ? first.Value is 'ς' or 'ϲ' ? 'σ' : (char)first.Value : null;
            bool foreignMark = decomposed.AsSpan(original.Utf16SequenceLength)
                .ContainsAnyExcept("\u0300\u0301\u0308\u0313\u0314\u0342\u0345");
            units.Add(new Unit(graphemes.ElementIndex, graphemes.ElementIndex + grapheme.Length, greek, greek is null || foreignMark));
        }
        return units;
    }

    private static bool Eligible(IReadOnlyList<Unit> units, int index)
    {
        if (units[index - 1].Protected || units[index].Protected) return false;
        for (int i = Math.Max(0, index - 2); i < Math.Min(units.Count, index + 2); i++)
            if (units[i].Protected && units[i].Base is not null) return false;
        return true;
    }

    private double Probability(IReadOnlyList<Unit> units, int index)
    {
        string left = Context(units, index - 1, -1);
        string right = Context(units, index, 1);
        var active = new SortedSet<int>();
        void Feature(string name)
        {
            if (_configuration.Features.TryGetValue(name, out int coordinate)) active.Add(coordinate);
        }

        string paddedLeft = left.PadLeft(4, '\u0002');
        string paddedRight = right.PadRight(4, '\u0003');
        Feature("bias");
        for (int i = 1; i <= 4; i++)
        {
            Feature($"L{i}:{paddedLeft[^i..]}");
            Feature($"R{i}:{paddedRight[..i]}");
        }
        foreach (var (a, b) in NGramPairs)
            Feature($"LR{a}:{paddedLeft[^a..]}|{paddedRight[..b]}");

        int Edge(string name, string context, bool suffix)
        {
            int length = 0;
            int count = 0;
            for (int i = 1; i <= context.Length; i++)
            {
                string word = suffix ? context[^i..] : context[..i];
                if (!_configuration.Lexicon.TryGetValue(word, out int occurrences)) continue;
                Feature($"lex:{name}:{Math.Min(i, 7)}");
                length = i;
                count = occurrences;
            }
            if (length > 0)
            {
                Feature($"lex-max:{name}:{Math.Min(length, 7)}");
                Feature($"lex-count:{name}:{Math.Min(BitOperations.Log2((uint)count) + 1, 5)}");
            }
            return length;
        }

        int leftWord = Edge("L", left, suffix: true);
        int rightWord = Edge("R", right, suffix: false);
        Feature($"lex-both:{Math.Min(leftWord, 5)}:{Math.Min(rightWord, 5)}");
        int spanning = 0;
        for (int a = 1; a <= Math.Min(left.Length, 6); a++)
        for (int b = 1; b <= Math.Min(right.Length, Math.Min(6, 10 - a)); b++)
        {
            if (_configuration.Lexicon.TryGetValue(left[^a..] + right[..b], out int count))
                spanning = Math.Max(spanning, count);
        }
        if (spanning > 0)
            Feature($"lex-span:{Math.Min(BitOperations.Log2((uint)spanning) + 1, 5)}");

        double score = 0;
        foreach (int coordinate in active) score += _configuration.Weights[coordinate];
        return 1 / (1 + Math.Exp(-score));
    }

    private static string Context(IReadOnlyList<Unit> units, int start, int step)
    {
        Span<char> context = stackalloc char[10];
        int length = 0;
        for (int index = start; index >= 0 && index < units.Count && length < context.Length; index += step)
        {
            if (units[index].Protected || units[index].Base is not { } letter) break;
            context[length++] = letter;
        }
        var result = context[..length];
        if (step < 0) result.Reverse();
        return new string(result);
    }
}
