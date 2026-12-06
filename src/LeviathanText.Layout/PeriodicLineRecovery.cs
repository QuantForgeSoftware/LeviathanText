using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>
/// Offline recovery for severely incomplete single-column layouts. Uses the longest
/// coherent sequence of manuscript ink pulses to supply missing body crops.
/// </summary>
public static class PeriodicLineRecovery
{
    public const string Method = "periodic-line-recovery-v1";

    public static LayoutResult Recover(SKBitmap page, LayoutResult source, out IReadOnlyList<int> reviewLineIndices)
    {
        reviewLineIndices = [];
        var original = source.Lines;
        if (!CouldHaveLargeGaps(page, original))
            return source;

        var raster = new LayoutRaster(page);
        var ink = ReadInk(raster);
        if (ink is null || HasGutter(ink) || !FindSequence(ink, raster.Width, out var proposed, out double pitch))
            return source;

        var slots = new HashSet<int>();
        var tall = new List<DetectedLine>();
        int unmatched = 0;
        foreach (var row in original)
        {
            if (row.Height >= 1.7 * pitch)
            {
                tall.Add(row);
                continue;
            }
            int slot = FindSlot(row, proposed, pitch);
            if (slot >= 0 && !slots.Add(slot))
                return source;
            if (slot < 0 && Center(row) >= proposed[0].Top && Center(row) <= proposed[^1].Bottom &&
                OverlapsBody(row, proposed[0]))
                unmatched++;
        }
        int deficit = proposed.Count - slots.Count;
        if (unmatched > 1 || unmatched > 0.2 * (slots.Count + unmatched) || deficit < 10 ||
            deficit < 0.3 * proposed.Count)
            return source;

        if (!FindReplacements(tall, proposed, pitch, out var replace, out var margins) ||
            (original.Count > 7 && replace.Count == 0))
            return source;

        var retained = original.Where(row => !replace.Contains(row)).Concat(margins).ToList();
        var newRows = proposed.Where((_, i) => !slots.Contains(i)).ToArray();
        if (newRows.Any(row => retained.Any(old => OverlapsBody(old, row) && VerticalOverlap(old, row) >= 0.55 * row.Height)))
            return source;

        var output = retained.Concat(newRows).OrderBy(Center).ToArray();
        var review = margins.ToHashSet();
        reviewLineIndices = Enumerable.Range(0, output.Length).Where(i => review.Contains(output[i])).ToArray();
        return new LayoutResult(
            output.Select((line, index) => line.OrderIndex == index ? line : line with { OrderIndex = index }).ToArray(),
            $"{source.Method}+{Method}",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{source.ParametersHash}:{Method}"))));
    }

    private static bool CouldHaveLargeGaps(SKBitmap page, IReadOnlyList<DetectedLine> original)
    {
        if (page.Height < 120 || page.Width < 72 ||
            original.Any(row => row.Left < 0 || row.Right <= row.Left || row.Right > page.Width ||
                                row.Top < 0 || row.Bottom <= row.Top || row.Bottom > page.Height) ||
            original.Zip(original.Skip(1)).Any(pair => Center(pair.First) > Center(pair.Second)))
            return false;
        if (original.Count <= 7)
            return true;
        // The shortest permitted pitch is page.Height / 75. Avoid examining a page
        // without any cluster that could meet the later fused-band eligibility test.
        double minPitch = (double)page.Height / 75;
        int start = 0, end = 0;
        foreach (var row in original.Where(row => row.Height >= 1.7 * minPitch).OrderBy(row => row.Top))
        {
            if (row.Top >= end)
                start = row.Top;
            end = Math.Max(end, row.Bottom);
            if (end - start >= 3.1 * minPitch)
                return true;
        }
        return false;
    }

    private sealed record InkPage(bool[] Bits, int Width, int Height, double[] Columns, int Left, int Right)
    {
        internal int BodyWidth => Right - Left;
    }

    private static InkPage? ReadInk(LayoutRaster raster)
    {
        int rows = raster.Height;
        int columns = (raster.Width + 3) / 4;
        var pixels = new float[checked(rows * columns)];
        for (int y = 0; y < rows; y++)
        {
            int offset = y * raster.RowBytes;
            for (int x = 0; x < columns; x++, offset += 4 * raster.BytesPerPixel)
                pixels[y * columns + x] = 255f * raster.Luminance(offset);
        }
        var filter = Gaussian(rows * 0.0034);
        int radius = filter.Length / 2;
        var foreground = new bool[pixels.Length];
        var darkness = new float[columns];
        var columnDensity = new double[columns];
        int top = Round(0.12 * rows), bottom = Round(0.84 * rows);
        for (int y = 0; y < rows; y++)
        {
            Array.Clear(darkness);
            for (int k = 0; k < filter.Length; k++)
                AddRow(pixels, Mirror(y + k - radius, rows) * columns, darkness, (float)filter[k]);
            for (int x = 0; x < columns; x++)
            {
                int index = y * columns + x;
                if (darkness[x] - pixels[index] >= 13f)
                {
                    foreground[index] = true;
                    if (y >= top && y < bottom)
                        columnDensity[x]++;
                }
            }
        }
        for (int x = 0; x < columns; x++)
            columnDensity[x] /= bottom - top;
        int qLeft = Round(0.12 * columns), qRight = Round(0.88 * columns);
        double limit = Percentile(columnDensity[qLeft..qRight], 0.8);
        var weights = columnDensity.Select(d => Math.Max(0, Math.Min(d, limit * 1.4) - limit * 0.45)).ToArray();
        double total = weights.Sum();
        if (total <= 0)
            return null;
        int left = QuantileIndex(weights, 0.03 * total);
        int right = QuantileIndex(weights, 0.97 * total) + 1;
        if (right - left - 1 < 0.36 * columns)
            return null;
        return new InkPage(foreground, columns, rows, columnDensity, left, right);
    }

    private static bool HasGutter(InkPage ink)
    {
        var density = Smooth(ink.Columns, Math.Max(1, 0.018 * ink.BodyWidth))[ink.Left..ink.Right];
        double line = Percentile(density, 0.75) * 0.2;
        var occupied = density.Select(value => value >= line).ToArray();
        int total = occupied.Count(inked => inked);
        int start = -1;
        for (int x = (int)Math.Ceiling(0.25 * density.Length); x <= (int)(0.75 * density.Length) + 1; x++)
        {
            bool gap = x <= 0.75 * density.Length && !occupied[x];
            if (gap && start < 0)
                start = x;
            else if (!gap && start >= 0)
            {
                if (x - start >= 0.08 * density.Length &&
                    occupied.Take(start).Count(inked => inked) >= 0.22 * total &&
                    occupied.Skip(x).Count(inked => inked) >= 0.22 * total)
                    return true;
                start = -1;
            }
        }
        return false;
    }

    private static bool FindSequence(InkPage ink, int originalWidth, out IReadOnlyList<DetectedLine> proposal,
        out double pitch)
    {
        proposal = [];
        pitch = 0;
        int rows = ink.Height;
        int trim = Round(0.12 * ink.BodyWidth);
        int columns = ink.BodyWidth - 2 * trim;
        var strips = new double[3][];
        for (int s = 0, first = ink.Left + trim; s < strips.Length; s++)
        {
            int width = columns / 3 + (s < columns % 3 ? 1 : 0);
            var strip = new double[rows];
            for (int y = 0; y < rows; y++)
            {
                int count = 0;
                int start = y * ink.Width + first;
                for (int x = start; x < start + width; x++)
                    if (ink.Bits[x]) count++;
                strip[y] = (double)count / width;
            }
            strips[s] = strip;
            first += width;
        }
        var aggregate = MeanProfile(strips);
        if (!GetPitch(aggregate, out pitch))
            return false;

        double smoothing = 0.056 * pitch;
        var profiles = strips.Select(profile => Smooth(profile, smoothing)).ToArray();
        var aligned = new List<double[]> { profiles[1] };
        int radius = Round(0.45 * pitch);
        int comparisonStart = Round(0.12 * rows), comparisonEnd = Round(0.84 * rows);
        foreach (double[] side in new[] { profiles[0], profiles[2] })
        {
            double strength = double.NegativeInfinity;
            int best = 0;
            for (int shift = -radius; shift <= radius; shift++)
            {
                double score = Correlation(profiles[1], side, comparisonStart, comparisonEnd, shift);
                if (score > strength)
                {
                    strength = score;
                    best = shift;
                }
            }
            if (strength < 0.65)
                return false;
            var output = new double[rows];
            for (int y = 0; y < rows; y++)
                output[y] = side[(y - best + rows) % rows];
            aligned.Add(output);
        }

        var profile = MeanProfile(aligned);
        int[] peaks = Peaks(profile, (int)Math.Ceiling(0.61 * pitch), 0.045);
        var interior = peaks.Where(peak => peak > 0.18 * rows && peak < 0.8 * rows)
            .Select(peak => profile[peak]).ToArray();
        if (interior.Length == 0)
            return false;
        double level = Percentile(interior, 0.5);
        var accepted = peaks.Where(peak => peak > 0.08 * rows && peak < 0.91 * rows &&
            profile[peak] > 0.5 * level && aligned.Count(strip => strip[peak] > 0.28 * level) >= 2).ToArray();
        var runs = new List<List<int>>();
        foreach (int peak in accepted)
        {
            int step = runs.Count > 0 ? peak - runs[^1][^1] : 0;
            if (step >= 0.64 * pitch && step <= 1.45 * pitch)
                runs[^1].Add(peak);
            else
                runs.Add([peak]);
        }
        var sequence = runs.MaxBy(run => run.Count);
        if (sequence is null || sequence.Count < 18 || sequence.Count < 0.8 * accepted.Length)
            return false;

        var cuts = new List<int> { Math.Max(0, Round(sequence[0] - 0.58 * pitch)) };
        foreach (var (first, second) in sequence.Zip(sequence.Skip(1)))
        {
            int gap = second - first;
            int start = Round(first + 0.27 * gap), end = Round(first + 0.73 * gap);
            int valley = start;
            for (int y = start + 1; y < end; y++)
                if (profile[y] < profile[valley]) valley = y;
            if (profile[valley] > 0.7 * Math.Min(profile[first], profile[second]))
                return false;
            cuts.Add(valley);
        }
        cuts.Add(Math.Min(rows, Round(sequence[^1] + 0.66 * pitch)));
        if (cuts[^1] - cuts[0] < 0.44 * rows)
            return false;

        int padding = Round(0.055 * originalWidth);
        var result = new List<DetectedLine>();
        int supported = 0;
        for (int i = 1; i < cuts.Count; i++)
        {
            int top = cuts[i - 1], bottom = cuts[i];
            if (HasGlyphRuns(ink, top, bottom))
                supported++;
            result.Add(new DetectedLine
            {
                Id = new EntityId(EntityKind.Region, $"periodic{top:x}-{bottom:x}"),
                Left = Math.Max(0, 4 * ink.Left - padding),
                Right = Math.Min(originalWidth, 4 * ink.Right + padding),
                Top = top,
                Bottom = bottom,
                InkDensity = profile.AsSpan(top, bottom - top).ToArray().Average(),
            });
        }
        if (supported < 0.8 * result.Count)
            return false;
        proposal = result;
        return true;
    }

    private static bool GetPitch(double[] profile, out double pitch)
    {
        pitch = 0;
        int height = profile.Length;
        int low = Round((double)height / 75), high = Round((double)height / 19);
        var visible = profile[Round(0.13 * height)..Round(0.82 * height)];
        var background = Smooth(visible, Math.Max(2, height * 0.016));
        for (int i = 0; i < visible.Length; i++)
            visible[i] -= background[i];
        double energy = visible.Sum(value => value * value);
        if (energy <= 0)
            return false;
        var correlation = new double[high + 1];
        for (int lag = 0; lag <= high; lag++)
        {
            for (int i = 0; i < visible.Length - lag; i++)
                correlation[lag] += visible[i] * visible[i + lag];
            correlation[lag] /= energy;
        }
        int[] peaks = Peaks(correlation, 1, 0.04).Where(candidate => candidate >= low).ToArray();
        if (peaks.Length == 0)
            return false;
        double maximum = peaks.Max(candidate => correlation[candidate]);
        int best = peaks.FirstOrDefault(candidate => correlation[candidate] >= 0.85 * maximum &&
            correlation[candidate] >= 0.26);
        if (best == 0 || correlation[best] < 0.72)
            return false;
        pitch = best;
        return true;
    }

    private static bool HasGlyphRuns(InkPage ink, int top, int bottom)
    {
        var runs = new double[bottom - top];
        for (int y = top; y < bottom; y++)
        {
            int offset = y * ink.Width;
            for (int x = ink.Left + 1; x < ink.Right; x++)
                if (ink.Bits[offset + x] && !ink.Bits[offset + x - 1]) runs[y - top]++;
        }
        return Percentile(runs, 0.8) >= 8;
    }

    private static int FindSlot(DetectedLine row, IReadOnlyList<DetectedLine> proposed, double pitch)
    {
        int match = -1;
        double nearest = 0.42 * pitch;
        for (int i = 0; i < proposed.Count; i++)
        {
            double distance = Math.Abs(Center(proposed[i]) - Center(row));
            if (distance < nearest && OverlapsBody(row, proposed[i]))
            {
                nearest = distance;
                match = i;
            }
        }
        return match;
    }

    private static bool FindReplacements(IReadOnlyList<DetectedLine> tall, IReadOnlyList<DetectedLine> proposed,
        double pitch, out HashSet<DetectedLine> replace, out List<DetectedLine> margins)
    {
        replace = [];
        margins = [];
        var clusters = new List<List<DetectedLine>>();
        foreach (var row in tall.OrderBy(row => row.Top))
        {
            if (clusters.Count > 0 && row.Top < clusters[^1].Max(cluster => cluster.Bottom) &&
                OverlapsBody(row, proposed[0]))
                clusters[^1].Add(row);
            else
                clusters.Add([row]);
        }
        foreach (var group in clusters)
        {
            var bounds = group[0] with
            {
                Top = group.Min(row => row.Top),
                Bottom = group.Max(row => row.Bottom),
                Left = group.Min(row => row.Left),
                Right = group.Max(row => row.Right),
            };
            var fit = proposed.Where(row => Center(row) >= bounds.Top && Center(row) <= bounds.Bottom &&
                OverlapsBody(bounds, row)).ToArray();
            if (fit.Length >= 4 && bounds.Height >= 3.1 * pitch && group.All(row => OverlapsBody(row, proposed[0])))
            {
                replace.UnionWith(group);
                if (fit[0].Top - bounds.Top > 0.44 * pitch)
                    margins.Add(bounds with { Id = new EntityId(EntityKind.Region, $"topmargin{bounds.Top:x}"), Bottom = fit[0].Top });
                if (bounds.Bottom - fit[^1].Bottom > 0.44 * pitch)
                    margins.Add(bounds with { Id = new EntityId(EntityKind.Region, $"bottommargin{bounds.Bottom:x}"), Top = fit[^1].Bottom });
            }
            else if (proposed.Any(row => VerticalOverlap(bounds, row) >= 0.5 * row.Height && OverlapsBody(bounds, row)))
                return false;
        }
        return true;
    }

    private static bool OverlapsBody(DetectedLine known, DetectedLine row) =>
        Math.Min(known.Right, row.Right) - Math.Max(known.Left, row.Left) >= 0.6 * (row.Right - row.Left);

    private static int VerticalOverlap(DetectedLine a, DetectedLine b) =>
        Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);

    private static double[] MeanProfile(IReadOnlyList<double[]> strips)
    {
        var profile = new double[strips[0].Length];
        for (int y = 0; y < profile.Length; y++)
            profile[y] = strips.Average(strip => strip[y]);
        return profile;
    }

    private static double Correlation(double[] reference, double[] side, int start, int end, int shift)
    {
        int count = end - start;
        double a = 0, b = 0, aa = 0, bb = 0, ab = 0;
        for (int i = start; i < end; i++)
        {
            double x = reference[i], y = side[i - shift];
            a += x; b += y; aa += x * x; bb += y * y; ab += x * y;
        }
        double denominator = Math.Sqrt(Math.Max(0, (aa - a * a / count) * (bb - b * b / count)));
        return denominator > 0 ? (ab - a * b / count) / denominator : -1;
    }

    private static int[] Peaks(double[] profile, int spacing, double prominence)
    {
        var maxima = new List<int>();
        for (int i = 1; i < profile.Length - 1; i++)
        {
            if (profile[i] <= profile[i - 1]) continue;
            int end = i;
            while (end < profile.Length - 1 && profile[end + 1] == profile[i]) end++;
            if (end < profile.Length - 1 && profile[end + 1] < profile[i])
                maxima.Add((i + end) / 2);
            i = end;
        }
        var separated = new List<int>();
        foreach (int peak in maxima.OrderByDescending(i => profile[i]).ThenByDescending(i => i))
            if (!separated.Any(i => Math.Abs(i - peak) < spacing)) separated.Add(peak);
        return separated.Where(peak =>
        {
            double left = profile[peak], right = profile[peak];
            for (int i = peak - 1; i >= 0 && profile[i] <= profile[peak]; i--)
                left = Math.Min(left, profile[i]);
            for (int i = peak + 1; i < profile.Length && profile[i] <= profile[peak]; i++)
                right = Math.Min(right, profile[i]);
            return profile[peak] - Math.Max(left, right) >= prominence;
        }).Order().ToArray();
    }

    private static double[] Gaussian(double sigma)
    {
        int radius = (int)(4 * sigma + 0.5);
        var weights = new double[2 * radius + 1];
        for (int i = -radius; i <= radius; i++)
            weights[i + radius] = Math.Exp(-0.5 * i * i / (sigma * sigma));
        double total = weights.Sum();
        return weights.Select(weight => weight / total).ToArray();
    }

    private static double[] Smooth(double[] values, double sigma)
    {
        var newValues = new double[values.Length];
        var weights = Gaussian(sigma);
        int radius = weights.Length / 2;
        for (int row = 0; row < newValues.Length; row++)
        {
            for (int i = 0; i < weights.Length; i++)
                newValues[row] += values[Mirror(row + i - radius, values.Length)] * weights[i];
        }
        return newValues;
    }

    private static void AddRow(float[] pixels, int offset, float[] result, float weight)
    {
        int x = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var scale = new Vector<float>(weight);
            for (; x <= result.Length - Vector<float>.Count; x += Vector<float>.Count)
                (new Vector<float>(result, x) + new Vector<float>(pixels, offset + x) * scale).CopyTo(result, x);
        }
        for (; x < result.Length; x++)
            result[x] += pixels[offset + x] * weight;
    }

    private static int QuantileIndex(double[] weights, double target)
    {
        double cumulative = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            cumulative += weights[i];
            if (cumulative >= target) return i;
        }
        return weights.Length - 1;
    }

    private static double Percentile(double[] source, double percentile)
    {
        var sorted = source.Order().ToArray();
        double index = (sorted.Length - 1) * percentile;
        int before = (int)index;
        return sorted[before] + (sorted[(int)Math.Ceiling(index)] - sorted[before]) * (index - before);
    }

    private static int Mirror(int i, int length) => i < 0 ? -i - 1 : (i >= length ? 2 * length - i - 1 : i);
    private static int Round(double value) => (int)Math.Round(value);
    private static double Center(DetectedLine line) => (line.Top + (double)line.Bottom) / 2;

}
