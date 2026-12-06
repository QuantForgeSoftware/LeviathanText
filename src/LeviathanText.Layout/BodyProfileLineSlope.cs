using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Layout;

public static partial class BodyProfileLineRecovery
{
    /// <summary>A source-registered local adjustment to one recovered crop.</summary>
    public sealed record SlopeProposal(int LineIndex, LineSlopeCropper.Correction Correction);

    /// <summary>Estimates slope for the exact recovered body at native resolution.</summary>
    public static IReadOnlyList<SlopeProposal>? ProposeSlopes(SKBitmap page, IReadOnlyList<SKRectI> recovered)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(recovered);
        var analysis = Analyze(page, 0, out var evidence);
        if (evidence is not { } profile || !recovered.SequenceEqual(analysis.Lines))
            return null;

        var estimate = EstimateBodySlope(profile.Stripes, profile.Left, profile.Right,
            profile.Top, profile.Bottom, analysis.Periods);
        if (estimate is not { } slope)
            return [];
        int left = profile.Left;
        int right = profile.Right;
        var ink = profile.Ink;
        double sourceAnchor = slope.Anchor * page.Width / ProfileWidth;
        double sourceGradient = slope.Gradient * (page.Height / (double)ProfileHeight) / (page.Width / (double)ProfileWidth);
        var columns = Enumerable.Range(0, 31).Select(i => Round(left + 5 + i * (right - left - 11) / 30.0)).ToArray();
        List<SlopeProposal> proposals = [];
        for (int index = 0; index < recovered.Count; index++)
        {
            var box = recovered[index];
            int lastColumn = box.Right - 1;
            if (sourceAnchor < box.Left || sourceAnchor > lastColumn)
                continue;
            double top = box.Top * (double)ProfileHeight / page.Height;
            double bottom = box.Bottom * (double)ProfileHeight / page.Height;
            double originalContact = ContactNearEdges(ink, left, right, columns, top, bottom, 0, slope.Anchor);
            double shiftedContact = ContactNearEdges(ink, left, right, columns, top, bottom, slope.Gradient, slope.Anchor);
            if (originalContact < 0.01 || shiftedContact > 0.85 * originalContact)
                continue;

            double reach = Math.Max(Math.Abs((box.Left - sourceAnchor) * sourceGradient),
                                    Math.Abs((lastColumn - sourceAnchor) * sourceGradient));
            int padding = Round(reach) + 6;
            var sourceBand = new SKRectI(box.Left, Math.Max(0, box.Top - padding),
                box.Right, Math.Min(page.Height, box.Bottom + padding));
            var correction = new LineSlopeCropper.Correction(sourceBand, box.Left, lastColumn, sourceAnchor, sourceGradient);
            proposals.Add(new SlopeProposal(index, correction));
        }
        return proposals;
    }

    private static (double Gradient, double Anchor)? EstimateBodySlope(double[][] stripes,
        int left, int right, int top, int bottom, int[] periods)
    {
        double pitch = (periods[(periods.Length - 1) / 2] + periods[periods.Length / 2]) / 2.0;
        var profiles = stripes.Select(stripe => Smooth(stripe, 0.9)).ToArray();
        int radius = Round(0.44 * pitch);
        int start = top + radius;
        int length = bottom - radius - start;
        if (length <= 1)
            return null;

        var cumulative = new int[StripeCount];
        for (int i = 1; i < profiles.Length; i++)
        {
            double best = double.NegativeInfinity;
            int selected = -radius;
            var prior = profiles[i - 1].AsSpan(start, length);
            for (int shift = -radius; shift <= radius; shift++)
            {
                double correlation = Pearson(prior, profiles[i].AsSpan(start + shift, length));
                if (correlation > best || correlation == best && Math.Abs(shift) < Math.Abs(selected))
                    (best, selected) = (correlation, shift);
            }
            if (best < 0.55)
                return null;
            cumulative[i] = cumulative[i - 1] + selected;
        }

        var centers = new double[StripeCount];
        int column = left, bodyWidth = right - left;
        for (int i = 0; i < centers.Length; i++)
        {
            int stripeWidth = bodyWidth / StripeCount + (i < bodyWidth % StripeCount ? 1 : 0);
            centers[i] = column + (stripeWidth - 1) / 2.0;
            column += stripeWidth;
        }
        double meanX = centers.Average();
        double meanY = cumulative.Average();
        double cross = 0, horizontalEnergy = 0;
        for (int i = 0; i < centers.Length; i++)
        {
            double x = centers[i] - meanX;
            cross += x * (cumulative[i] - meanY);
            horizontalEnergy += x * x;
        }
        double gradient = cross / horizontalEnergy;
        double drift = Math.Abs(gradient) * bodyWidth;
        if (drift < 0.18 * pitch || drift > 0.90 * pitch)
            return null;
        for (int i = 0; i < centers.Length; i++)
            if (Math.Abs(meanY + gradient * (centers[i] - meanX) - cumulative[i]) > 0.11 * pitch)
                return null;

        return (gradient, centers[2]);
    }

    private static double ContactNearEdges(bool[] ink, int left, int right, int[] columns,
        double top, double bottom, double slope, double anchor)
    {
        int count = 0, samples = 0;
        int width = right - left;
        foreach (int column in columns)
        {
            double offset = (column - anchor) * slope;
            int topRow = Round(top + offset);
            int bottomRow = Round(bottom + offset);
            Add(topRow, column);
            Add(bottomRow, column);
        }
        return samples == 0 ? 0 : count / (double)samples;

        void Add(int row, int column)
        {
            if (row <= 0 || row >= ProfileHeight - 1)
                return;
            int i = row * width + column - left;
            count += (ink[i - width] ? 1 : 0) + (ink[i] ? 1 : 0) + (ink[i + width] ? 1 : 0);
            samples += 3;
        }
    }
}
