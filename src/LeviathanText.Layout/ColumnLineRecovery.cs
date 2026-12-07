using SkiaSharp;

namespace LeviathanText.Layout;

/// <summary>Opt-in missing-line proposals for a verified three-column capture.</summary>
public static class ColumnLineRecovery
{
    public const string Method = "column-line-recovery-v1";
    public const string LeadingMethod = "leading-column-lines-v1";
    public const long MaximumSourcePixels = 24_000_000;

    public readonly record struct Row(double Left, double Top, double Right, double Bottom)
    {
        public double Center => 0.5 * (Top + Bottom);
        public double Height => Bottom - Top;
        public double Width => Right - Left;

        internal (int Top, int Bottom) PaddedY
        {
            get
            {
                double padding = Math.Min(12, 0.25 * Height) / 2;
                return ((int)Math.Floor(Top - padding), (int)Math.Ceiling(Bottom + padding));
            }
        }
    }

    public sealed record SourceColumn(double Left, double Right, IReadOnlyList<Row> Rows);

    /// <summary>
    /// Read only the supplied original bitmap. Corroborate a new row at both preview
    /// budgets before returning its source bounds. Existing rows are never candidates for editing.
    /// </summary>
    public static IReadOnlyList<Row[]> Propose(
        SKBitmap source, IReadOnlyList<SourceColumn> primary, IReadOnlyList<(double Left, double Right)> mate,
        long pixels, long matePixels, PatchLayoutModel model) =>
        Propose(source, primary, mate, pixels, matePixels, model, out _);

    public static IReadOnlyList<Row[]> Propose(
        SKBitmap source, IReadOnlyList<SourceColumn> primary, IReadOnlyList<(double Left, double Right)> mate,
        long pixels, long matePixels, PatchLayoutModel model, out bool leadingRowsAdded)
    {
        leadingRowsAdded = false;
        if (primary.Count != 3 || mate.Count != 3 || (long)source.Width * source.Height > MaximumSourcePixels)
            return [];

        var additions = new Row[primary.Count][];
        for (int index = 0; index < primary.Count; index++)
        {
            additions[index] = [];
            var column = primary[index];
            var peer = mate[index];
            int left = (int)Math.Ceiling(column.Left), right = (int)Math.Floor(column.Right);
            int mateLeft = (int)Math.Ceiling(peer.Left), mateRight = (int)Math.Floor(peer.Right);
            double alignment = 0.15 * (right - left);
            if (column.Rows.Count < 3 || left < 0 || right > source.Width || right <= left
                || mateLeft < 0 || mateRight > source.Width || mateRight <= mateLeft
                || Math.Abs(left - mateLeft) > alignment || Math.Abs(right - mateRight) > alignment)
                continue;

            using var derivative = ColumnLineInk.NormalizeColumn(source, left, right);
            var suggestions = ColumnLineInk.DetectRows(derivative, left, source.Width, pixels, model);
            if (suggestions.Length == 0)
                continue;
            using var peerDerivative = (left, right) == (mateLeft, mateRight)
                ? null : ColumnLineInk.NormalizeColumn(source, mateLeft, mateRight);
            var corroborating = ColumnLineInk.DetectRows(peerDerivative ?? derivative, mateLeft, source.Width, matePixels, model);
            var ink = new ColumnLineInk(derivative, left);
            int columnNumber = 1 + primary.Count(other => other.Left < column.Left);
            var proposed = Select(column.Rows, suggestions, corroborating, ink, right, columnNumber, primary.Count);
            var established = column.Rows.Concat(proposed).ToArray();
            var leading = LeadingColumnRows.Propose(source, established, left, right, columnNumber, primary.Count).ToArray();
            additions[index] = [.. proposed, .. leading];
            leadingRowsAdded |= leading.Length > 0;
        }

        return additions;
    }

    internal static IReadOnlyList<Row> Select(
        IReadOnlyList<Row> primary, IReadOnlyList<Row> donors, IReadOnlyList<Row> mate,
        ColumnLineInk raster, int sourceRight, int column, int columnCount)
    {
        if (primary.Count < 3 || donors.Count == 0 || mate.Count == 0)
            return [];

        var primaryCenters = primary.Select(line => line.Center).ToArray();
        var gaps = primaryCenters.Zip(primaryCenters.Skip(1), (a, b) => b - a).ToArray();
        if (gaps.Any(gap => gap <= 0))
            return [];

        double pitch = Median(gaps);
        double typicalWidth = Median(primary.Select(line => line.Width));
        double leadingLimit = Math.Min(0.25 * raster.Height, primary[0].Center);
        var corroborated = donors.Where(line => mate.Any(peer => Math.Abs(line.Center - peer.Center) <= 0.23 * pitch)).ToArray();
        var centers = primaryCenters.Concat(corroborated.Select(line => line.Center)).Distinct().Order().ToArray();
        var leading = corroborated.Where(line => line.Center < leadingLimit).Reverse();
        var interior = corroborated.Where(line => line.Center >= leadingLimit);
        var additions = new List<Row>();

        foreach (Row donor in leading.Concat(interior))
        {
            bool upper = donor.Center < leadingLimit;
            Row candidate = upper ? ImproveUpperRow(donor, primary, pitch, raster) : donor;
            if (candidate.Height < 0.55 * pitch || candidate.Height > 1.33 * pitch
                || candidate.Width < 0.70 * typicalWidth
                || primary.Any(line => Math.Abs(line.Center - donor.Center) < 0.57 * pitch
                    || PaddedOverlap(line, candidate) > 2)
                || additions.Any(line => Math.Abs(line.Center - donor.Center) < 0.57 * pitch))
                continue;
            bool attached = upper
                ? ReachesPrimary(centers, primaryCenters, donor.Center, pitch)
                : HasAdjacentSequence(centers, donor.Center, pitch);
            if (!attached || !raster.HasWriting(candidate, pitch))
                continue;

            int[] conflicts = Enumerable.Range(0, additions.Count)
                .Where(i => PaddedOverlap(additions[i], candidate) > 2).ToArray();
            if (conflicts.Length == 0)
            {
                additions.Add(candidate);
            }
            else if (conflicts.Length == 1)
            {
                int index = conflicts[0];
                Row existing = additions[index];
                bool oldFirst = existing.Top <= candidate.Top;
                Row earlier = oldFirst ? existing : candidate;
                Row later = oldFirst ? candidate : existing;
                if (TrySeparateDonors(earlier, later, pitch, raster) is { } seam)
                {
                    additions[index] = oldFirst ? seam.First : seam.Second;
                    additions.Add(oldFirst ? seam.Second : seam.First);
                }
            }
        }

        var inset = new List<Row>();
        double leftLimit = raster.SourceLeft + (column > 1 ? 0.55 * pitch : 0);
        double rightLimit = sourceRight - (column < columnCount ? 0.55 * pitch : 0);
        foreach (var added in additions)
        {
            var clipped = added with { Left = Math.Max(added.Left, leftLimit), Right = Math.Min(added.Right, rightLimit) };
            if (clipped == added)
            {
                inset.Add(added);
                continue;
            }
            if (clipped.Width >= 0.70 * added.Width)
            {
                int original = raster.DarkCount(raster.Padded(added));
                if (original != 0 && raster.DarkCount(raster.Padded(clipped)) >= 0.95 * original
                    && raster.HasWriting(clipped, pitch))
                    inset.Add(clipped);
            }
        }

        return inset;
    }

    private static Row ImproveUpperRow(Row donor, IReadOnlyList<Row> primary, double pitch, ColumnLineInk raster)
    {
        Row candidate = donor;
        if (donor.Height >= 0.28 * pitch && donor.Height < 0.55 * pitch)
        {
            var expanded = donor with { Top = donor.Center - 0.41 * pitch, Bottom = donor.Center + 0.41 * pitch };
            if (expanded.PaddedY.Top >= 0 && !primary.Any(line => PaddedOverlap(line, expanded) > 2))
                candidate = expanded;
        }

        Row first = primary[0];
        double step = first.Center - donor.Center;
        if (PaddedOverlap(first, donor) > 2
            && !primary.Skip(1).Any(line => PaddedOverlap(line, donor) > 2)
            && step >= 0.78 * pitch && step <= 1.30 * pitch)
        {
            var clipped = candidate with { Bottom = first.PaddedY.Top - 6 };
            double removed = candidate.Bottom - clipped.Bottom;
            if (removed >= 0 && removed <= 0.26 * pitch && clipped.Height >= 0.62 * pitch
                && PreservesReadout(candidate, clipped, first, first, raster, 0.78, 0.98))
                candidate = clipped;
        }
        return raster.NarrowLeadingRow(candidate, pitch) ?? candidate;
    }

    private static bool HasAdjacentSequence(double[] centers, double center, double pitch)
    {
        double[] nearby = centers.Where(other => Math.Abs(other - center) <= 2.60 * pitch).ToArray();
        for (int i = 0; i + 2 < nearby.Length; i++)
        {
            if (nearby[i] != center && nearby[i + 1] != center && nearby[i + 2] != center)
                continue;
            if (NormalGap(nearby[i + 1] - nearby[i], pitch) && NormalGap(nearby[i + 2] - nearby[i + 1], pitch))
                return true;
        }
        return false;
    }

    private static bool ReachesPrimary(double[] centers, double[] primary, double center, double pitch)
    {
        // A source-supported adjacent path can extend at most four rows in total.
        // Stops at the first original anchor once the path has at least three rows.
        var visited = new HashSet<Path>();
        var queue = new Queue<Path>();
        queue.Enqueue(new Path(center, center, 1, Array.IndexOf(primary, center) >= 0));
        while (queue.TryDequeue(out Path path))
        {
            if (path.Length >= 3 && path.HasPrimary)
                return true;
            if (path.Length == 5)
                continue;
            foreach (double next in centers)
            {
                bool left = next < path.Left && NormalGap(path.Left - next, pitch);
                bool right = next > path.Right && NormalGap(next - path.Right, pitch);
                if (!left && !right)
                    continue;
                var extension = new Path(left ? next : path.Left, right ? next : path.Right, path.Length + 1,
                    path.HasPrimary || Array.IndexOf(primary, next) >= 0);
                if (visited.Add(extension))
                    queue.Enqueue(extension);
            }
        }
        return false;
    }

    private static bool NormalGap(double gap, double pitch) => gap >= 0.72 * pitch && gap <= 1.30 * pitch;

    private static (Row First, Row Second)? TrySeparateDonors(
        Row first, Row second, double pitch, ColumnLineInk raster)
    {
        double step = second.Center - first.Center;
        if (first.Bottom > second.Top || step < 0.80 * pitch || step > 1.25 * pitch)
            return null;
        double seam = Math.Round(0.5 * (first.Bottom + second.Top));
        Row a = first with { Bottom = Math.Min(first.Bottom, seam - 6) };
        Row b = second with { Top = Math.Max(second.Top, seam + 6) };
        if (first.Height - a.Height > 0.10 * pitch || a.Height < 0.52 * pitch
            || second.Height - b.Height > 0.10 * pitch || b.Height < 0.52 * pitch
            || PaddedOverlap(a, b) > 0 || !raster.HasWriting(a, pitch) || !raster.HasWriting(b, pitch))
            return null;
        return PreservesReadout(first, a, second, b, raster, 0.94, 0.995) ? (a, b) : null;
    }

    private static bool PreservesReadout(Row first, Row updatedFirst, Row second, Row updatedSecond,
        ColumnLineInk raster, double minimumRetention, double minimumUnionRetention)
    {
        ColumnLineInk.IntegerBox oldA = raster.Padded(first), oldB = raster.Padded(second);
        ColumnLineInk.IntegerBox newA = raster.Padded(updatedFirst), newB = raster.Padded(updatedSecond);
        int a = raster.DarkCount(oldA), b = raster.DarkCount(oldB);
        int keptA = raster.DarkCount(newA), keptB = raster.DarkCount(newB);
        if (keptA < minimumRetention * a || keptB < minimumRetention * b)
            return false;

        int oldUnion = a + b - raster.DarkCount(oldA.Intersect(oldB));
        int newUnion = keptA + keptB - raster.DarkCount(newA.Intersect(newB));
        return newUnion >= minimumUnionRetention * oldUnion;
    }

    private readonly record struct Path(double Left, double Right, int Length, bool HasPrimary);

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = values.Order().ToArray();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0;
    }

    private static int PaddedOverlap(Row left, Row right)
    {
        var a = left.PaddedY;
        var b = right.PaddedY;
        return Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top));
    }
}
