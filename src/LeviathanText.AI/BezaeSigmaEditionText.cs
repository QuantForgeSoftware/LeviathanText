using System.Text;

namespace LeviathanText.AI;

/// <summary>Renders Greek sigma aliases in a lowercase edition draft for Codex Bezae.</summary>
public static class BezaeSigmaEditionText
{
    public const string Name = "bezae-sigma";
    public const string ContextualLatinName = "bezae-sigma-latin-c";
    public const string Profile = Name + "-v1";
    public const string ContextualLatinProfile = ContextualLatinName + "-v1";

    public static string RenderLowercase(string text, bool includeLatinC)
    {
        var runes = text.EnumerateRunes().ToArray();
        var start = 0;
        while (start < runes.Length)
        {
            if (!Rune.IsLetter(runes[start]))
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < runes.Length && (Rune.IsLetter(runes[end]) || EditionDraftText.IsCombiningMark(runes[end])))
                end++;

            RenderToken(runes.AsSpan(start, end - start), includeLatinC);
            start = end;
        }

        var result = new StringBuilder(text.Length);
        foreach (var rune in runes)
            result.Append(rune);
        return result.ToString();
    }

    private static void RenderToken(Span<Rune> token, bool includeLatinC)
    {
        var containsGreekContext = false;
        var letterCount = 0;
        var lastLetter = 0;
        for (var i = 0; i < token.Length; i++)
        {
            var rune = token[i];
            if (!Rune.IsLetter(rune)) continue;
            letterCount++;
            lastLetter = i;
            if (IsAlias(rune, includeLatinC)) continue;
            if (!EditionDraftText.IsGreekLetter(rune)) return;
            containsGreekContext = true;
        }

        if (!containsGreekContext) return;
        for (var i = 0; i < token.Length; i++)
        {
            if (IsAlias(token[i], includeLatinC))
                token[i] = new Rune(i == lastLetter && letterCount > 1 ? 'ς' : 'σ');
        }
    }

    private static bool IsAlias(Rune rune, bool includeLatinC) =>
        rune.Value is 'ϲ' or 'Ϲ' || (includeLatinC && rune.Value is 'c' or 'C');
}
