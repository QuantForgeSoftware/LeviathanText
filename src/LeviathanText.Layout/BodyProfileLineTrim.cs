using System.Security.Cryptography;
using System.Text;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string HorizontalTrimMethod = "body-profile-horizontal-trim-v1";
    public const string WritingAreaIsolationMethod = "writing-area-isolation-v1";

    /// <summary>Find one broad writing area in the supplied frame, keeping the full height.</summary>
    public static SKRectI? HorizontalWritingArea(SKBitmap page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var luminance = ResizeLuminance(page, BoundaryWidth, BoundaryHeight);
        if (luminance is null || WritingBlock(luminance) is not { } block)
            return null;
        int left = Round(page.Width * (block.Left / (double)BoundaryWidth));
        int right = Round(page.Width * (block.Right / (double)BoundaryWidth));
        return right > left && right - left < page.Width ? new SKRectI(left, 0, right, page.Height) : null;
    }

    /// <summary>
    /// Opt-in horizontal trimming of already detected lines to a supported single writing block.
    /// Supply the bitmap in the same coordinate frame as the line geometry.
    /// </summary>
    public static LayoutResult TrimHorizontalMargins(SKBitmap page, LayoutResult source)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        if (source.Lines.Count == 0)
            return source;

        if (HorizontalWritingArea(page) is not { } body)
            return source;
        DetectedLine[]? trimmed = null;
        for (int index = 0; index < source.Lines.Count; index++)
        {
            var line = source.Lines[index];
            int left = Math.Max(line.Left, body.Left);
            int right = Math.Min(line.Right, body.Right);
            int width = right - left;
            if (width < 0.90 * body.Width || width > 0.85 * (line.Right - line.Left))
                continue;

            trimmed ??= source.Lines.ToArray();
            trimmed[index] = line with { Left = left, Right = right };
        }

        if (trimmed is null)
            return source;
        return new LayoutResult(trimmed, $"{source.Method}+{HorizontalTrimMethod}",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{source.ParametersHash}:{HorizontalTrimMethod}"))));
    }
}
