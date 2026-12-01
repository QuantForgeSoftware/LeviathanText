using System.Globalization;
using System.Text;

namespace LeviathanText.AI;

public enum NemotronRuntime { MlxVlm, LmStudio }

/// <summary>Coordinates are normalized to the image supplied to the parser.</summary>
public sealed record NemotronBlock(double Left, double Top, double Right, double Bottom, string ClassName, string Text);
public sealed record NemotronPage(string Text, IReadOnlyList<NemotronBlock> Blocks);

public static class NemotronParse
{
    public const string Format = "nemotron-parse-v1";
    public const string PromptVersion = "nemotron-3.5-parse-1";
    public const string TaskPrompt = "</s><s><predict_bbox><predict_classes><output_markdown><predict_text_in_pic>";
    public const int PromptTokens = 6;
    public const int TopK = 1;
    public const double RepetitionPenalty = 1.1;

    /// <summary>Decode complete blocks in generation order. Preserve text, including whitespace between blocks.</summary>
    public static NemotronPage? Parse(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        if (raw.Length == 0) return new("", []);
        var blocks = new List<NemotronBlock>();
        var text = new StringBuilder();
        int pos = 0;
        while (pos < raw.Length)
        {
            int gap = pos;
            while (pos < raw.Length && char.IsWhiteSpace(raw[pos])) pos++;
            text.Append(raw.AsSpan(gap, pos - gap));
            if (pos == raw.Length) break;
            if (!Coordinate(raw, ref pos, "<x_", out double left) || !Coordinate(raw, ref pos, "<y_", out double top))
                return null;
            int end = raw.IndexOf("<x_", pos, StringComparison.Ordinal);
            if (end < 0) return null;
            var content = raw.AsSpan(pos, end - pos);
            if (content.Contains("<y_", StringComparison.Ordinal) || content.Contains("<class_", StringComparison.Ordinal))
                return null;
            pos = end;
            if (!Coordinate(raw, ref pos, "<x_", out double right) || !Coordinate(raw, ref pos, "<y_", out double bottom)
                || right < left || bottom < top || !raw.AsSpan(pos).StartsWith("<class_", StringComparison.Ordinal))
                return null;
            pos += "<class_".Length;
            int classStart = pos;
            while (pos < raw.Length && (char.IsAsciiLetter(raw[pos]) || raw[pos] == '-')) pos++;
            if (pos == classStart || pos >= raw.Length || raw[pos] != '>') return null;
            blocks.Add(new(left, top, right, bottom, raw[classStart..pos], content.ToString()));
            text.Append(content);
            pos++;
        }
        return blocks.Count == 0 ? null : new(text.ToString(), blocks);
    }

    private static bool Coordinate(string raw, ref int pos, string prefix, out double value)
    {
        value = 0;
        if (!raw.AsSpan(pos).StartsWith(prefix, StringComparison.Ordinal)) return false;
        pos += prefix.Length;
        int start = pos;
        while (pos < raw.Length && (char.IsAsciiDigit(raw[pos]) || raw[pos] == '.')) pos++;
        if (pos >= raw.Length || raw[pos] != '>' || pos - start is < 1 or > 12
            || !double.TryParse(raw.AsSpan(start, pos - start), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value) || value is < 0 or > 1)
            return false;
        pos++;
        return true;
    }
}
