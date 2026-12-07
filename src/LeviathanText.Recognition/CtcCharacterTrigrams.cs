using System.Text.Json;

namespace LeviathanText.Recognition;

/// <summary>Counts from a fitting corpus in the private model's CTC codec.</summary>
internal sealed class CtcCharacterTrigrams
{
    internal const string MetadataKey = "leviathan_ctc_character_trigrams_v1";
    private const int MaxRecords = 65_536;
    private readonly Dictionary<(int Older, int Previous, int Symbol), int> _counts = [];
    private readonly Dictionary<(int Older, int Previous), long> _contexts = [];
    private readonly Dictionary<(int Previous, int Symbol), long> _pairs = [];
    private readonly Dictionary<int, long> _previous = [];
    private readonly long[] _symbols;
    private long _total;

    private CtcCharacterTrigrams(int classes) => _symbols = new long[classes];

    public static CtcCharacterTrigrams Read(string json, int classes)
    {
        if (json.Length > 2 * 1024 * 1024)
            throw InvalidPrior();
        var model = new CtcCharacterTrigrams(classes);
        try
        {
            using var document = JsonDocument.Parse(json);
            var matrix = document.RootElement;
            if (matrix.ValueKind != JsonValueKind.Array || matrix.GetArrayLength() is 0 or > MaxRecords)
                throw InvalidPrior();
            foreach (var row in matrix.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != 4 ||
                    !row[0].TryGetInt32(out int older) || !row[1].TryGetInt32(out int previous) ||
                    !row[2].TryGetInt32(out int symbol) || !row[3].TryGetInt32(out int count) ||
                    !ValidContext(older, previous, classes) || symbol <= 0 || symbol >= classes ||
                    count is <= 0 or > 1_000_000 ||
                    !model._counts.TryAdd((older, previous, symbol), count))
                    throw InvalidPrior();
                model._contexts[(older, previous)] = model._contexts.GetValueOrDefault((older, previous)) + count;
                model._pairs[(previous, symbol)] = model._pairs.GetValueOrDefault((previous, symbol)) + count;
                model._previous[previous] = model._previous.GetValueOrDefault(previous) + count;
                model._symbols[symbol] += count;
                model._total += count;
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            throw InvalidPrior(error);
        }
        return model;
    }

    internal double Score(int older, int previous, int symbol)
    {
        double unigram = (_symbols[symbol] + 1d) / (_total + _symbols.Length - 1);
        double bigram = (_pairs.GetValueOrDefault((previous, symbol)) + 8 * unigram) /
                        (_previous.GetValueOrDefault(previous) + 8);
        double estimate = (_counts.GetValueOrDefault((older, previous, symbol)) + 12 * bigram) /
                          (_contexts.GetValueOrDefault((older, previous)) + 12);
        return .25 * Math.Clamp(Math.Log(estimate / unigram), -2, 2);
    }

    private static bool ValidContext(int older, int previous, int classes) =>
        previous == -1 ? older == -2 :
        previous > 0 && previous < classes && (older == -1 || older > 0 && older < classes);

    private static InvalidDataException InvalidPrior(Exception? inner = null)
        => new("The private NOMIKOS checkpoint contains invalid CTC character trigram counts.", inner);
}
