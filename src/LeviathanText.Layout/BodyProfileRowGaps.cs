using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string RowGapRepairMethod = "row-gap-repair-v1";

    /// <summary>
    /// Restores missing body rows inside unusually large gaps between adjacent
    /// detected rows when the expected row bands carry sustained foreground ink.
    /// The original layout is returned unchanged on low-paper frames, wide blank
    /// fields, or unsupported candidates.
    /// </summary>
    public static LayoutResult RepairRowGaps(SKBitmap page, LayoutResult layout)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Lines.Count < 4 || !LayoutContrast.HasSupportedPaperArea(page, out _))
            return layout;
        var centers = layout.Lines.Select(line => (line.Top + line.Bottom) / 2.0).ToArray();
        int[] heights = layout.Lines.Select(line => Math.Max(1, line.Bottom - line.Top)).ToArray();
        var diffs = new double[centers.Length - 1];
        for (int i = 0; i < diffs.Length; i++) diffs[i] = centers[i + 1] - centers[i];
        double medianDiff = Median(diffs);
        if (medianDiff <= 0) return layout;
        var small = diffs.Where(value => value > 0 && value < 1.5 * medianDiff).ToArray();
        if (small.Length == 0) return layout;
        double pitch = Median(small), medianHeight = Median(heights.Select(value => (double)value).ToArray());
        if (pitch <= 0 || medianHeight <= 0) return layout;
        var map = ForegroundRowSupport.TryCreateMap(page);
        if (map is null) return layout;
        double reference = ForegroundRowSupport.Reference(
            layout.Lines.Select(line => map.Score(line)));
        if (reference <= 0) return layout;

        var output = new List<DetectedLine>(layout.Lines.Count);
        bool added = false;
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            output.Add(layout.Lines[i]);
            if (i + 1 >= layout.Lines.Count) continue;
            double diff = diffs[i], ratio = diff / pitch;
            if (ratio <= 1.75) continue;
            int missing = Math.Max(1, Round(ratio) - 1);
            if (missing > 6 || ratio > 7.5) continue;
            int left = Math.Min(layout.Lines[i].Left, layout.Lines[i + 1].Left);
            int right = Math.Max(layout.Lines[i].Right, layout.Lines[i + 1].Right);
            var proposed = new List<DetectedLine>(missing);
            bool supported = true;
            for (int k = 1; k <= missing; k++)
            {
                double center = centers[i] + diff * k / (missing + 1);
                int top = Round(center - medianHeight / 2), bottom = Round(center + medianHeight / 2);
                if (top < 0 || bottom > page.Height || right <= left || bottom <= top)
                {
                    supported = false;
                    break;
                }
                var rect = new SKRectI(left, top, right, bottom);
                if (map.Score(rect) < .42 * reference)
                {
                    supported = false;
                    break;
                }
                proposed.Add(new DetectedLine
                {
                    Id = new EntityId(EntityKind.Region, $"gap{top:x}-{bottom:x}-{output.Count + proposed.Count:x}"),
                    Left = left, Right = right, Top = top, Bottom = bottom,
                });
            }
            if (!supported) continue;
            output.AddRange(proposed);
            added = true;
        }
        if (!added) return layout;
        for (int i = 0; i < output.Count; i++)
            output[i] = output[i] with { OrderIndex = i };
        var method = layout.Method.Contains(RowGapRepairMethod, StringComparison.Ordinal)
            ? layout.Method : $"{layout.Method}+{RowGapRepairMethod}";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{layout.ParametersHash}:{RowGapRepairMethod}:{output.Count}:" +
            string.Join(",", output.Select(line => line.Id.ToString())))));
        return layout with { Lines = output, Method = method, ParametersHash = hash };
    }

    private static double Median(IReadOnlyList<double> values)
    {
        var ordered = values.Order().ToArray();
        return ordered.Length == 0 ? 0
            : ordered.Length % 2 == 1 ? ordered[ordered.Length / 2]
            : .5 * (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]);
    }
}
