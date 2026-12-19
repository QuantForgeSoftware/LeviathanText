using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>
/// Source-bound ink support for body rows. Rows in a run that are too faint relative
/// to the page's strongest foreground ink are rejected as blank-field/bleed-through
/// texture, and paper-grid extensions must carry sustained foreground ink before they
/// are added. Frames without enough paper area and isolated short/dark rows (titles)
/// are preserved.
/// </summary>
internal static class ForegroundRowSupport
{
    public const string Method = "foreground-row-guard-v1";
    private const int Width = 600;
    private const double WeakRunRatio = .42;
    private const double BorderHeightFraction = .22;

    internal sealed class Map
    {
        private readonly byte[] _luminance;
        private readonly int _width;
        private readonly int _height;
        private readonly double _scaleX;
        private readonly double _scaleY;

        internal Map(SKBitmap page)
        {
            _width = Width;
            var scale = Width / (double)page.Width;
            _height = Math.Max(1, Round(page.Height * scale));
            _luminance = BodyProfileLineRecovery.ResizeLuminance(page, _width, _height)
                ?? throw new InvalidDataException("The page pixels are not readable for foreground row support.");
            _scaleX = _width / (double)page.Width;
            _scaleY = _height / (double)page.Height;
        }

        internal double Score(DetectedLine line) => Score(line.Left, line.Top, line.Right, line.Bottom);

        internal double Score(SKRectI rect) => Score(rect.Left, rect.Top, rect.Right, rect.Bottom);

        internal double Score(int left, int top, int right, int bottom)
        {
            int l = Math.Clamp((int)Math.Floor(left * _scaleX), 0, _width - 1);
            int r = Math.Clamp((int)Math.Ceiling(right * _scaleX), l + 1, _width);
            int t = Math.Clamp((int)Math.Floor(top * _scaleY), 0, _height - 1);
            int b = Math.Clamp((int)Math.Ceiling(bottom * _scaleY), t + 1, _height);
            int margin = r - l >= 50 ? Math.Max(1, (int)Math.Round((r - l) * .04)) : 0;
            int innerLeft = l + margin, innerRight = Math.Max(innerLeft + 1, r - margin);
            var histogram = new int[256];
            int total = 0;
            for (int y = t; y < b; y++)
            {
                var row = _luminance.AsSpan(y * _width);
                for (int x = innerLeft; x < innerRight; x++)
                {
                    histogram[row[x]]++;
                    total++;
                }
            }
            if (total == 0) return 0;
            int target = (int)Math.Floor((total - 1) * .85);
            int accumulated = 0, paper = 0;
            for (int value = 0; value < 256; value++)
            {
                accumulated += histogram[value];
                if (accumulated > target) { paper = value; break; }
            }
            var excess = new int[256];
            for (int y = t; y < b; y++)
            {
                var row = _luminance.AsSpan(y * _width);
                for (int x = innerLeft; x < innerRight; x++)
                    excess[Math.Max(0, paper - row[x])]++;
            }
            int strongTarget = Math.Max(1, (int)Math.Ceiling(total * .005));
            accumulated = 0;
            for (int value = 255; value >= 0; value--)
            {
                accumulated += excess[value];
                if (accumulated >= strongTarget) return value;
            }
            return 0;
        }
    }

    internal static Map? TryCreate(SKBitmap page)
    {
        if (page.Width <= 0 || page.Height <= 0) return null;
        try { return new Map(page); }
        catch (InvalidDataException) { return null; }
    }

    internal static Map? TryCreateMap(SKBitmap page) => TryCreate(page);

    /// <summary>Reference strong-ink level from the top quartile of rows.</summary>
    internal static double Reference(IEnumerable<double> scores)
    {
        var ordered = scores.OrderByDescending(value => value).ToArray();
        if (ordered.Length == 0) return 0;
        int count = Math.Max(1, (int)Math.Ceiling(ordered.Length * .25));
        var top = ordered.Take(count).ToArray();
        return top.Length % 2 == 1 ? top[top.Length / 2] : .5 * (top[top.Length / 2 - 1] + top[top.Length / 2]);
    }

    internal static LayoutResult Filter(SKBitmap page, LayoutResult layout)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Lines.Count == 0 || !LayoutContrast.HasSupportedPaperArea(page, out _))
            return layout;
        if (!TryCreate(page, out var map)) return layout;
        int[] heights = layout.Lines.Select(line => Math.Max(1, line.Bottom - line.Top)).ToArray();
        double medianHeight = Median(heights);
        int minimumHeight = Math.Max(6, Round(BorderHeightFraction * medianHeight));
        var heightKept = new List<DetectedLine>();
        var scores = new List<double>();
        foreach (var line in layout.Lines)
        {
            if (line.Height < minimumHeight) continue;
            heightKept.Add(line);
            scores.Add(map.Score(line));
        }
        if (heightKept.Count < 2) return layout;
        double reference = Reference(scores);
        if (reference <= 0) return layout;
        bool[] weak = new bool[heightKept.Count];
        for (int i = 0; i < weak.Length; i++)
            weak[i] = scores[i] < WeakRunRatio * reference;
        bool[] drop = new bool[heightKept.Count];
        for (int i = 0; i < weak.Length;)
        {
            if (!weak[i]) { i++; continue; }
            int end = i + 1;
            while (end < weak.Length && weak[end]) end++;
            if (end - i >= 2)
                for (int j = i; j < end; j++) drop[j] = true;
            i = end;
        }
        var kept = new List<DetectedLine>(heightKept.Count);
        for (int i = 0; i < heightKept.Count; i++)
            if (!drop[i]) kept.Add(heightKept[i]);
        if (kept.Count == layout.Lines.Count && heightKept.Count == layout.Lines.Count)
            return layout;
        if (kept.Count == 0) return layout;
        for (int i = 0; i < kept.Count; i++)
            if (kept[i].OrderIndex != i) kept[i] = kept[i] with { OrderIndex = i };
        var method = layout.Method.Contains(Method, StringComparison.Ordinal) ? layout.Method : $"{layout.Method}+{Method}";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{layout.ParametersHash}:{Method}:{kept.Count}:" + string.Join(",", kept.Select(line => line.Id.ToString())))));
        return layout with { Lines = kept, Method = method, ParametersHash = hash };
    }

    /// <summary>Whether a proposed paper-grid extension row carries foreground comparable to the fitted rows.</summary>
    internal static bool SupportsExtension(SKBitmap page, IReadOnlyList<SKRectI> fitted, SKRectI extension)
    {
        if (fitted.Count == 0 || extension.Width <= 0 || extension.Height <= 0) return true;
        if (!LayoutContrast.HasSupportedPaperArea(page, out _)) return true;
        if (!TryCreate(page, out var map)) return true;
        double reference = Reference(fitted.Select(map.Score));
        if (reference <= 0) return true;
        return map.Score(extension) >= WeakRunRatio * reference;
    }

    private static bool TryCreate(SKBitmap page, out Map map)
    {
        try
        {
            map = new Map(page);
            return true;
        }
        catch (InvalidDataException)
        {
            map = null!;
            return false;
        }
    }

    private static double Median(int[] values)
    {
        var ordered = values.Order().ToArray();
        return ordered.Length % 2 == 1 ? ordered[ordered.Length / 2]
            : .5 * (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]);
    }

    private static int Round(double value) => (int)Math.Round(value);
}
