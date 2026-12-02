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
            if (!EditionDraftText.IsCombiningMark(rune))
                greekBase = EditionDraftText.IsGreekLetter(rune);

            if (greekBase && rune.Value is 0x0300 or 0x0301 or 0x0342 or 0x0313 or 0x0314)
                continue;
            if (IsEditorialPunctuation(rune.Value))
                continue;
            result.Append(rune.Value == 0x03C2 ? new Rune('σ') : rune);
        }
        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool IsEditorialPunctuation(int scalar) => scalar is '.' or ',' or ';' or ':' or '!' or '?'
        or '\'' or '"' or '…' or '·' or '·' or ';' or '’' or '‘' or '“' or '”';
}
