using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    public const string PaperGeometryMethod = "paper-supported-source-geometry-v4";

    /// <summary>
    /// Recovers image-supported paper-grid rows from overlapping merged strips as native
    /// source polygons. This representation allows slope drift larger than a row's height
    /// without asking the legacy rectangular cropper to accept an invalid correction.
    /// </summary>
    public static DenseBody ProposePaperSourceGeometry(SKBitmap page, IReadOnlyList<SKRectI> existing)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(existing);
        if (page.Width <= 0 || page.Height <= 0 || existing.Count < 12 ||
            existing.Any(r => r.Left < 0 || r.Top < 0 || r.Right > page.Width || r.Bottom > page.Height || r.Width <= 0 || r.Height <= 0))
            return new("unsupported-paper-geometry-frame", 0, []);
        double typicalHeight = DenseMedian(existing.Select(r => (double)r.Height));
        // Independently supported lateral whitespace may also conceal duplicate strips.
        // The grid still needs a real source gap, coherent rows, and prior coverage.
        bool contaminatedMargins = HorizontalWritingArea(page) is { } area && existing.Count(r => r.Width >= 1.5 * area.Width &&
            Math.Min(r.Right, area.Right) - Math.Max(r.Left, area.Left) >= .90 * area.Width) >= .80 * existing.Count;
        if (!contaminatedMargins && !existing.Any(r => r.Height > 2 * typicalHeight && existing.Any(other => other != r &&
                Math.Min(r.Bottom, other.Bottom) - Math.Max(r.Top, other.Top) > .5 * typicalHeight)))
            return new("no-overlapping-merged-paper-rows", 0, []);
        double scale = ProfileWidth / (double)page.Width;
        int height = Round(page.Height * scale);
        if (height < 350 || height > 2300 || ResizeLuminance(page, ProfileWidth, height) is not { } pixels)
            return new("unsupported-paper-geometry-frame", 0, []);
        int top = Math.Max(Round(.11 * height), Round(existing.Min(r => r.Top) * scale - .145 * height));
        int bottom = Round(.91 * height);
        var (positions, stripes, _) = PaperGridStripes(pixels, height, top, bottom);
        var fit = FitPaperGrid(page, existing, scale, height, top, bottom, positions, stripes,
            sourceGeometry: true, isolatedRecount: contaminatedMargins);
        if (fit is null) return new("no-supported-paper-source-grid", 0, []);
        if (fit.Centers.Zip(fit.Centers.Skip(1)).Any(p => p.Second - p.First > 1.42 * fit.Pitch))
            return new("unsupported-internal-paper-row-gap", fit.Pitch / scale, []);
        var correction = fit.Run.Correction;
        var result = new List<DenseLine>();
        foreach (var r in fit.Run.Lines)
        {
            SKPointI Point(int x, double y) => new(x, Round(y + (x - correction.AnchorX) * correction.VerticalPixelsPerColumn));
            var polygon = new[] { Point(r.Left, r.Top), Point(r.Right, r.Top), Point(r.Right, r.Bottom), Point(r.Left, r.Bottom) };
            if (polygon.Any(p => p.Y < 0 || p.Y > page.Height))
                return new("paper-source-polygon-outside-frame", 0, []);
            double baseline = r.Bottom - .20 * fit.Pitch / scale;
            result.Add(new(polygon, [Point(r.Left, baseline), Point(r.Right, baseline)]));
        }
        if (!PreservesPriorPaperRows(existing, result, fit.Pitch / scale))
            return new("would-drop-prior-paper-row-coverage", fit.Pitch / scale, []);
        return new("supported-paper-source-geometry", fit.Pitch / scale, result);
    }
    // Prior line boxes include padding and slope drift, so allow up to two pitches.
    // A small fragment sharing its top with a much taller crop is unreliable merged
    // segmentation. Mere containment by an earlier giant crop does not erase an
    // otherwise valid prior row. Check source coverage at five interior columns.
    internal static bool PreservesPriorPaperRows(IReadOnlyList<SKRectI> existing, IReadOnlyList<DenseLine> proposed, double pitch)
    {
        foreach (var row in existing.Where(r => r.Height <= 2.0 * pitch))
        {
            bool subsumed = existing.Any(other => other != row && other.Height > 2.0 * pitch &&
                Math.Abs(other.Top - row.Top) <= .25 * pitch &&
                Math.Max(0, Math.Min(row.Right, other.Right) - Math.Max(row.Left, other.Left)) *
                (double)Math.Max(0, Math.Min(row.Bottom, other.Bottom) - Math.Max(row.Top, other.Top)) >= .90 * row.Width * row.Height);
            if (subsumed) continue;
            double left = Math.Max(row.Left, proposed[0].Polygon[0].X);
            double right = Math.Min(row.Right, proposed[0].Polygon[1].X);
            if (right - left < .50 * row.Width) return false;
            var coverage = new List<double>();
            for (int stripe = 0; stripe < 5; stripe++)
            {
                double x = left + (.20 + .15 * stripe) * (right - left);
                var segments = proposed.Select(line =>
                {
                    var p = line.Polygon;
                    double t = (x - p[0].X) / (p[1].X - p[0].X);
                    return (Top: Math.Max(row.Top, p[0].Y + t * (p[1].Y - p[0].Y)),
                        Bottom: Math.Min(row.Bottom, p[3].Y + t * (p[2].Y - p[3].Y)));
                }).Where(s => s.Bottom > s.Top).OrderBy(s => s.Top).ToArray();
                double covered = 0, priorBottom = double.NegativeInfinity;
                foreach (var segment in segments)
                {
                    covered += Math.Max(0, segment.Bottom - Math.Max(segment.Top, priorBottom));
                    priorBottom = Math.Max(priorBottom, segment.Bottom);
                }
                coverage.Add(covered / row.Height);
            }
            if (DenseMedian(coverage) < .65) return false;
        }
        return true;
    }

}
