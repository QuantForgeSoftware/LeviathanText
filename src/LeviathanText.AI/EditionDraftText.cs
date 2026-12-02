using System.Globalization;
using System.Text;
using LeviathanText.Core.Unicode;

namespace LeviathanText.AI;

/// <summary>Limited, source-preserving operations for rendering a separate edition draft.</summary>
public static class EditionDraftText
{
    public const string Profile = "greek-lowercase-edition-v1";
    public const string WordDivisionPrompt = "greek-word-division-v1";
    public const string NeonProfile = Profile + "+" + WordDivisionPrompt;
    public const string LocalProviderRef = "edition-local";
    public const string NeonProviderRef = "edition-neon";

    /// <summary>Render only well-formed, distinct boundaries anchored in the unmodified source.</summary>
    public static bool TryRender(string source, IReadOnlyList<int> boundaries, out string draft)
    {
        var scalars = ScalarText.Utf16ToScalarMap(source);
        var text = new StringBuilder(source.Length + boundaries.Count);
        var cursor = 0;
        for (var i = 0; i < source.Length; i++)
        {
            if (cursor < boundaries.Count && boundaries[cursor] == scalars[i])
            {
                text.Append(' ');
                cursor++;
            }
            text.Append(source[i]);
        }
        draft = string.Empty;
        var spaced = text.ToString();
        if (cursor != boundaries.Count || !TryInsertedSpaces(source, spaced, out var added)
            || !added.SequenceEqual(boundaries))
            return false;
        draft = Lowercase(spaced);
        return true;
    }

    public static bool TryInsertedSpaces(string source, string proposal, out int[] positions)
    {
        var added = new List<int>();
        var graphemeStarts = StringInfo.ParseCombiningCharacters(source);
        var scalarOffsets = ScalarText.Utf16ToScalarMap(source);
        var position = 0;
        positions = [];
        foreach (var c in proposal)
        {
            if (position < source.Length && source[position] == c)
            {
                position++;
                continue;
            }

            if (c != ' ' || position == 0 || position == source.Length
                || char.IsWhiteSpace(source[position - 1]) || char.IsWhiteSpace(source[position])
                || Array.BinarySearch(graphemeStarts, position) < 0
                || (added.Count > 0 && added[^1] == scalarOffsets[position]))
                return false;

            added.Add(scalarOffsets[position]);
        }

        if (position != source.Length) return false;
        positions = added.ToArray();
        return true;
    }

    public static string Lowercase(string text)
    {
        var runes = text.EnumerateRunes().ToArray();
        var result = new StringBuilder(text.Length);
        var followsCased = false;
        for (var i = 0; i < runes.Length; i++)
        {
            var rune = runes[i];
            if (rune.Value == 0x03A3 && followsCased && !PrecedesCased(runes.AsSpan(i + 1)))
                result.Append('ς');
            else if (rune.Value == 0x0130)
                result.Append("i\u0307");
            else
                result.Append(Rune.ToLowerInvariant(rune));

            if (!IsCaseIgnorable(rune)) followsCased = IsCased(rune);
        }
        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool PrecedesCased(ReadOnlySpan<Rune> rest)
    {
        foreach (var rune in rest)
            if (!IsCaseIgnorable(rune)) return IsCased(rune);
        return false;
    }

    private static bool IsCased(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
        || Rune.ToUpperInvariant(rune) != Rune.ToLowerInvariant(rune);

    // Greek blocks include Coptic letters, while Greek-named letters also occur in phonetic blocks.
    internal static bool IsGreekLetter(Rune rune) => Rune.IsLetter(rune) &&
        rune.Value is (>= 0x0370 and <= 0x03FF and not (>= 0x03E2 and <= 0x03EF))
            or (>= 0x1D26 and <= 0x1D2A) or (>= 0x1D66 and <= 0x1D6A)
            or (>= 0x1F00 and <= 0x1FFF) or 0xAB65;

    internal static bool IsCombiningMark(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

    // Case_Ignorable includes these categories and Word_Break MidLetter, MidNumLet and Single_Quote.
    private static bool IsCaseIgnorable(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format
            or UnicodeCategory.ModifierLetter or UnicodeCategory.ModifierSymbol
        || rune.Value is 0x0027 or 0x002E or 0x003A or 0x00B7 or 0x0387 or 0x055F or 0x05F4 or 0x2018 or 0x2019
            or 0x2024 or 0x2027 or 0xFE13 or 0xFE52 or 0xFE55 or 0xFF07 or 0xFF0E or 0xFF1A;
}
