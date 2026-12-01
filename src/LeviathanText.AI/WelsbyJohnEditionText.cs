using System.Globalization;
using System.Text;

namespace LeviathanText.AI;

/// <summary>Renders the transcription conventions used by Welsby's Family 1 edition of John.</summary>
public static class WelsbyJohnEditionText
{
    public const string Name = "welsby-john";
    public const string Profile = "welsby-john-v1";

    public static string Render(string text)
    {
        var result = new StringBuilder(text.Length);
        var greekBase = false;
        foreach (var rune in text.Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))
                greekBase = IsGreekLetter(rune);

            if (greekBase && rune.Value is 0x0300 or 0x0301 or 0x0342 or 0x0313 or 0x0314)
                continue;
            if (IsEditorialPunctuation(rune.Value))
                continue;
            result.Append(rune.Value == 0x03C2 ? new Rune('σ') : rune);
        }
        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    // The Greek blocks also contain Coptic letters. Recognize the Greek letter-named
    // characters in Phonetic Extensions and Greek small letter reversed lunate epsilon.
    private static bool IsGreekLetter(Rune rune) => Rune.IsLetter(rune) &&
        rune.Value is (>= 0x0370 and <= 0x03FF and not (>= 0x03E2 and <= 0x03EF))
            or (>= 0x1D26 and <= 0x1D2A) or (>= 0x1D66 and <= 0x1D6A)
            or (>= 0x1F00 and <= 0x1FFF) or 0xAB65;

    private static bool IsEditorialPunctuation(int scalar) => scalar is '.' or ',' or ';' or ':' or '!' or '?'
        or '\'' or '"' or '…' or '·' or '·' or ';' or '’' or '‘' or '“' or '”';
}
