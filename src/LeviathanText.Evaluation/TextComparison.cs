using System.Globalization;
using System.Text;

namespace LeviathanText.Evaluation;

/// <summary>Explicit comparison policy. Raw recognition text is never rewritten.</summary>
public enum TextComparisonProfile
{
    CaseInsensitiveNfc,
    StrictNfc,
}

/// <summary>
/// Canonical normalization with an optional pinned, culture-independent Unicode
/// default full case fold. Accents, punctuation, spaces and line breaks remain significant.
/// Folding may expand scalars, so callers must count the normalized reference denominator.
/// </summary>
public static class TextComparison
{
    public const string CaseFoldingUnicodeVersion = "15.0.0";
    public const string CaseInsensitiveRecipe = "NFC; Unicode-15.0.0 default full case fold (C+F, no T); NFC";
    public static string Recipe(TextComparisonProfile profile) => profile switch
    {
        TextComparisonProfile.CaseInsensitiveNfc => CaseInsensitiveRecipe,
        TextComparisonProfile.StrictNfc => "NFC; case-sensitive",
        _ => throw new ArgumentOutOfRangeException(nameof(profile)),
    };

    private static readonly Lazy<IReadOnlyDictionary<int, string>> Folding = new(ReadFolding);

    public static string Normalize(string text, TextComparisonProfile profile)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Enum.IsDefined(profile)) throw new ArgumentOutOfRangeException(nameof(profile));
        string canonical = CanonicalText.Nfc(text);
        if (profile == TextComparisonProfile.StrictNfc) return canonical;
        var result = new StringBuilder(canonical.Length);
        foreach (int scalar in CanonicalText.ToScalars(canonical))
            result.Append(Folding.Value.TryGetValue(scalar, out string? folded)
                ? folded : char.ConvertFromUtf32(scalar));
        return CanonicalText.Nfc(result.ToString());
    }

    private static IReadOnlyDictionary<int, string> ReadFolding()
    {
        using var stream = typeof(TextComparison).Assembly.GetManifestResourceStream(
            "LeviathanText.Evaluation.Unicode.CaseFolding-15.0.0.txt")
            ?? throw new InvalidOperationException("Pinned Unicode case-folding data is missing.");
        using var reader = new StreamReader(stream);
        var mappings = new Dictionary<int, string>();
        while (reader.ReadLine() is { } line)
        {
            string data = line.Split('#')[0].Trim();
            if (data.Length == 0) continue;
            var fields = data.Split(';');
            if (fields[1].Trim() is not ("C" or "F")) continue;
            int scalar = int.Parse(fields[0].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            string replacement = string.Concat(fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => char.ConvertFromUtf32(int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture))));
            mappings.Add(scalar, replacement);
        }
        return mappings;
    }
}
