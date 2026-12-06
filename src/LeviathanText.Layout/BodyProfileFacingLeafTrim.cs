using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    private sealed record FacingLeafStripe(int Top, int Bottom, double[] Profile);
    private sealed record FacingLeafFold(FacingLeafStripe Stripe, int X, int Left, int Right);

    /// <summary>Narrows a sloped body when a continuous gutter separates it from neighboring writing.</summary>
    public static SlopedRun TrimFacingLeaf(SKBitmap page, SlopedRun proposal)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(proposal);

        var band = proposal.Correction.SourceBand;
        if (page.Width < 1 || page.Height < 1 || band.Left < 0 || band.Top < 0 ||
            band.Right > page.Width || band.Bottom > page.Height || band.Width < 2 || band.Height < 1 ||
            proposal.Lines.Count == 0 || proposal.Lines.Any(line =>
                line.Left != band.Left || line.Right != band.Right || line.Top < band.Top ||
                line.Bottom > band.Bottom || line.Height < 1))
            return proposal;

        const int width = 560;
        int height = Round(page.Height * (width / (double)page.Width));
        if (height < 1 || height > MaxSlopedProfileHeight)
            return proposal;
        using var preview = page.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear));
        if (preview is null || ResizeLuminance(preview, width, height) is not { } luminance ||
            FindFacingLeafCut(luminance, width, height, page.Width, page.Height, band) is not { } cut)
            return proposal;

        var lines = proposal.Lines.Select(line => cut.KeepRight
            ? new SKRectI(cut.Edge, line.Top, line.Right, line.Bottom)
            : new SKRectI(line.Left, line.Top, cut.Edge, line.Bottom)).ToArray();
        return proposal with { Lines = lines };
    }

    private static (bool KeepRight, int Edge)? FindFacingLeafCut(byte[] luminance, int width, int height,
        int nativeWidth, int nativeHeight, SKRectI band)
    {
        int x0 = Round(band.Left * (double)width / nativeWidth);
        int x1 = Round(band.Right * (double)width / nativeWidth);
        int y0 = Round(band.Top * (double)height / nativeHeight);
        int y1 = Round(band.Bottom * (double)height / nativeHeight);
        int span = x1 - x0;
        if (span < 220 || y1 - y0 < 120)
            return null;

        var stripes = new FacingLeafStripe[9];
        for (int i = 0; i < stripes.Length; i++)
        {
            int top = y0 + (y1 - y0) * i / stripes.Length;
            int bottom = y0 + (y1 - y0) * (i + 1) / stripes.Length;
            var medians = new double[width];
            var column = new byte[bottom - top];
            for (int x = 0; x < width; x++)
            {
                for (int y = top; y < bottom; y++)
                    column[y - top] = luminance[y * width + x];
                Array.Sort(column);
                medians[x] = (column[(column.Length - 1) / 2] + (double)column[column.Length / 2]) / 2;
            }
            stripes[i] = new(top, bottom, Smooth(medians, 0.8));
        }

        bool[]? ink = null;
        int? keepRight = FindEdge(keepRight: true);
        int? keepLeft = FindEdge(keepRight: false);
        if (keepRight is { } left && keepLeft is null)
            return (true, left);
        if (keepLeft is { } right && keepRight is null)
            return (false, right);
        return null;

        int? FindEdge(bool keepRight)
        {
            var folds = new List<FacingLeafFold>(stripes.Length);
            foreach (var stripe in stripes)
            {
                double left = keepRight ? x0 + 0.14 * span : x1 - 0.34 * span;
                double right = keepRight ? x0 + 0.34 * span : x1 - 0.14 * span;
                int first = Math.Max(61, (int)Math.Ceiling(left));
                int last = Math.Min(width - 62, (int)Math.Floor(right));
                if (FindDarkFacingLeafFold(stripe, luminance, width, first, last) is not { } fold)
                    return null;
                folds.Add(fold);
            }

            double meanX = folds.Average(fold => fold.X);
            double meanY = folds.Average(fold => (fold.Stripe.Top + fold.Stripe.Bottom) / 2.0);
            double cross = 0, energy = 0;
            foreach (var fold in folds)
            {
                double y = (fold.Stripe.Top + fold.Stripe.Bottom) / 2.0 - meanY;
                cross += (fold.X - meanX) * y;
                energy += y * y;
            }
            double slope = cross / energy;
            double residual = folds.Max(fold => Math.Abs(fold.X -
                (meanX + slope * ((fold.Stripe.Top + fold.Stripe.Bottom) / 2.0 - meanY))));
            if (residual > 3.5 || folds.Max(fold => fold.X) - folds.Min(fold => fold.X) > 0.047 * span)
                return null;

            // Distinguish a gutter between two written leaves from a dark outer border.
            ink ??= ContrastInk(luminance, width, height, 0, width, 3, 3, Math.BitIncrement(24.0 / 255));
            int leftStripes = 0, rightStripes = 0;
            foreach (var fold in folds)
            {
                if (FacingLeafInkFraction(ink, width, fold.Stripe, fold.X - 60, fold.X - 17) >= 0.043)
                    leftStripes++;
                if (FacingLeafInkFraction(ink, width, fold.Stripe, fold.X + 17, fold.X + 60) >= 0.043)
                    rightStripes++;
            }
            if (leftStripes < 7 || rightStripes < 7)
                return null;
            int outerLeft = folds.Min(fold => fold.Left);
            int outerRight = folds.Max(fold => fold.Right);
            int leftInk = FacingLeafInkColumns(ink, width, y0, y1, x0 + 8, outerLeft - 5);
            int rightInk = FacingLeafInkColumns(ink, width, y0, y1, outerRight + 5, x1 - 8);
            int removed = keepRight ? leftInk : rightInk;
            int retained = keepRight ? rightInk : leftInk;
            if (removed < 22 || retained < 1.65 * removed)
                return null;

            // Stay on the facing-leaf side of the entire fold, including crop padding.
            int cut = keepRight ? outerLeft - 2 : outerRight + 2;
            double nativeEdge = cut * (double)nativeWidth / width;
            int padding = new LineCropper.CropParameters().HorizontalMarginPx;
            int edge = keepRight ? (int)Math.Floor(nativeEdge) + padding : (int)Math.Ceiling(nativeEdge) - padding;
            int keptWidth = keepRight ? band.Right - edge : edge - band.Left;
            return keptWidth >= 0.66 * band.Width && keptWidth < band.Width ? edge : null;
        }
    }

    private static FacingLeafFold? FindDarkFacingLeafFold(FacingLeafStripe stripe, byte[] luminance,
        int width, int min, int max)
    {
        var profile = stripe.Profile;
        int chosen = -1;
        double best = double.NegativeInfinity, paper = 0, center = 0;
        for (int x = min; x <= max; x++)
        {
            double left = FacingLeafMedian(profile.AsSpan(x - 24, 14));
            double right = FacingLeafMedian(profile.AsSpan(x + 10, 14));
            double floor = Math.Min(left, right);
            if (floor < 130)
                continue;
            double value = profile[x];
            double contrast = (floor - value) / (floor + 1.0);
            if (contrast < 0.56 || contrast < best)
                continue;
            (chosen, best, paper, center) = (x, contrast, floor, value);
        }
        if (chosen < 0)
            return null;

        double cutoff = center + 0.58 * (paper - center);
        int first = chosen, last = chosen;
        while (first > chosen - 17 && profile[first - 1] <= cutoff)
            first--;
        while (last < chosen + 17 && profile[last + 1] <= cutoff)
            last++;
        if (last - first + 1 is < 3 or > 17)
            return null;

        int lo = Math.Max(first, chosen - 2), hi = Math.Min(last + 1, chosen + 3);
        int supported = 0;
        for (int y = stripe.Top; y < stripe.Bottom; y++)
        {
            int sum = 0;
            for (int x = lo; x < hi; x++)
                sum += luminance[y * width + x];
            if (sum / (double)(hi - lo) <= cutoff)
                supported++;
        }
        return supported / (double)(stripe.Bottom - stripe.Top) >= 0.82 ? new(stripe, chosen, first, last) : null;
    }

    private static double FacingLeafMedian(ReadOnlySpan<double> values)
    {
        Span<double> sorted = stackalloc double[values.Length];
        values.CopyTo(sorted);
        sorted.Sort();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }

    private static double FacingLeafInkFraction(bool[] ink, int width, FacingLeafStripe stripe, int left, int right)
    {
        int count = 0;
        for (int y = stripe.Top; y < stripe.Bottom; y++)
            for (int x = left; x < right; x++)
                if (ink[y * width + x])
                    count++;
        return count / (double)((stripe.Bottom - stripe.Top) * (right - left));
    }

    private static int FacingLeafInkColumns(bool[] ink, int width, int top, int bottom, int left, int right)
    {
        int columns = 0;
        for (int x = left; x < right; x++)
        {
            int count = 0;
            for (int y = top; y < bottom; y++)
                if (ink[y * width + x])
                    count++;
            if (count / (double)(bottom - top) > 0.065)
                columns++;
        }
        return columns;
    }
}
