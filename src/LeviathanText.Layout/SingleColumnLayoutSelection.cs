namespace LeviathanText.Layout;

/// <summary>Compare two ordered single-column layouts in the same decoded image frame.</summary>
public static class SingleColumnLayoutSelection
{
    public sealed record Decision(bool UseAlternate, string Reason);
    public readonly record struct PrimaryRowMatch(int PrimaryIndex, int AlternateIndex);

    public static Decision Select(IReadOnlyList<DetectedLine> primary, IReadOnlyList<DetectedLine> alternate,
        int imageWidth, int imageHeight)
    {
        if (alternate.Count < 10 || alternate.Count - primary.Count < 3)
            return new(false, "insufficient-row-gain");
        if (primary.Concat(alternate).Any(line => !WithinFrame(line, imageWidth, imageHeight)))
            return new(false, "invalid-frame");

        var centers = alternate.Select(Center).ToArray();
        var gaps = centers.Zip(centers.Skip(1), (first, second) => second - first).ToArray();
        if (gaps.Min() <= 0)
            return new(false, "irregular-order");

        double pitch = Median(gaps);
        int regularGaps = gaps.Count(gap => Between(gap / pitch, 0.62, 1.38));
        if ((double)regularGaps / gaps.Length < 0.78)
            return new(false, "irregular-spacing");

        bool NormalHeight(DetectedLine line) => Between(line.Height / pitch, 0.28, 1.70);
        if (alternate.Count(NormalHeight) < Math.Ceiling(0.85 * alternate.Count))
            return new(false, "irregular-row-height");

        double typicalWidth = Median(alternate.Select(line => (double)Width(line)));
        var healthy = primary.Where(line => Width(line) >= 0.65 * typicalWidth && NormalHeight(line)).ToArray();
        // Prefer the closest vertical match and reserve each alternate row for at most one primary row.
        var matches = from prior in Enumerable.Range(0, healthy.Length)
                      from next in Enumerable.Range(0, alternate.Count)
                      let shift = Math.Abs(Center(healthy[prior]) - centers[next])
                      where shift <= 0.42 * pitch && HorizontalOverlap(healthy[prior], alternate[next]) >= 0.62
                      orderby shift, prior, next
                      select (prior, next);
        var kept = new HashSet<int>();
        var represented = new HashSet<int>();
        foreach (var (prior, next) in matches)
        {
            if (!kept.Contains(prior) && represented.Add(next))
                kept.Add(prior);
        }
        if (kept.Count < Math.Ceiling(0.82 * healthy.Length) || healthy.Length - kept.Count > 2)
            return new(false, "disagrees-with-retained-rows");

        var added = alternate.Where((_, index) => !represented.Contains(index)).ToArray();
        if (added.Length < 3)
            return new(false, "insufficient-new-positions");
        if (added.Any(line => !Between(Center(line) / imageHeight, 0.045, 0.955) ||
                              !Between(line.Height / pitch, 0.35, 1.55) ||
                              !Between(Width(line) / typicalWidth, 0.65, 1.35)))
            return new(false, "added-strip-outlier");

        if (healthy.Length >= 12)
        {
            var healthyCenters = healthy.Select(Center).Order().ToArray();
            if (added.Count(line => FillsInteriorGap(healthyCenters, Center(line), pitch)) < 2)
                return new(false, "no-established-interior-deficit");
        }

        return new(true, "supported-deficit");
    }

    /// <summary>Maps alternate rows to taller primary crops of the same regular writing line.</summary>
    public static IReadOnlyList<PrimaryRowMatch> MatchRetainablePrimaryRows(
        IReadOnlyList<DetectedLine> primary, IReadOnlyList<DetectedLine> alternate)
    {
        const int minimumAnchors = 6;
        if (primary.Count < minimumAnchors || alternate.Count < minimumAnchors)
            return [];

        var centers = alternate.Select(Center).ToArray();
        var gaps = centers.Zip(centers.Skip(1), (first, second) => second - first).ToArray();
        if (gaps.Min() <= 0)
            return [];
        double pitch = Median(gaps);
        if (gaps.Count(gap => Between(gap / pitch, 0.55, 1.45)) * 3 < gaps.Length * 2)
            return [];

        var anchors = MatchBodyRows(primary, alternate, pitch);
        if (anchors.Count < minimumAnchors)
            return [];

        var chosen = alternate.ToArray();
        var retained = new List<PrimaryRowMatch>();
        foreach (var match in anchors)
        {
            var before = primary[match.PrimaryIndex];
            int index = match.AlternateIndex;
            var after = alternate[index];
            if (before.Height - after.Height < 0.10 * pitch ||
                after.Top < before.Top - 0.04 * pitch || after.Bottom > before.Bottom + 0.04 * pitch ||
                (index > 0 && before.Top <= centers[index - 1]) ||
                (index + 1 < alternate.Count && before.Bottom >= centers[index + 1]))
                continue;

            chosen[index] = before;
            retained.Add(match);
        }

        for (int i = 1; i < chosen.Length; i++)
            if (Center(chosen[i]) <= Center(chosen[i - 1]) || VerticalOverlap(chosen[i - 1], chosen[i]) > 0.58 * pitch)
                return [];
        return retained;
    }

    private static List<PrimaryRowMatch> MatchBodyRows(
        IReadOnlyList<DetectedLine> primary, IReadOnlyList<DetectedLine> alternate, double pitch)
    {
        // Prefer more noncrossing matches, then less total movement of their centers.
        var scores = new (int Count, double NegativeDistance)[primary.Count + 1, alternate.Count + 1];
        var moves = new (int Primary, int Alternate)[primary.Count + 1, alternate.Count + 1];
        for (int i = 1; i <= primary.Count; i++)
        for (int j = 1; j <= alternate.Count; j++)
        {
            var prior = primary[i - 1];
            var candidate = alternate[j - 1];
            (int Primary, int Alternate) move = (i - 1, j);
            var score = scores[move.Primary, move.Alternate];
            if (scores[i, j - 1].CompareTo(score) > 0)
                (move, score) = ((i, j - 1), scores[i, j - 1]);

            double distance = Math.Abs(Center(prior) - Center(candidate));
            int sharedWidth = SharedWidth(prior, candidate);
            if (Between(prior.Height / pitch, 0.50, 1.65) && Between(candidate.Height / pitch, 0.50, 1.65) &&
                distance <= 0.33 * pitch &&
                sharedWidth >= 0.80 * (Width(prior) + Width(candidate) - sharedWidth) &&
                VerticalOverlap(prior, candidate) >= 0.60 * Math.Min(prior.Height, candidate.Height))
            {
                var preceding = scores[i - 1, j - 1];
                var match = (preceding.Count + 1, preceding.NegativeDistance - distance);
                if (match.CompareTo(score) > 0)
                    (move, score) = ((i - 1, j - 1), match);
            }
            scores[i, j] = score;
            moves[i, j] = move;
        }

        var ordered = new List<PrimaryRowMatch>();
        for (int i = primary.Count, j = alternate.Count; i > 0 && j > 0;)
        {
            var move = moves[i, j];
            if (move.Primary == i - 1 && move.Alternate == j - 1)
                ordered.Add(new(move.Primary, move.Alternate));
            (i, j) = move;
        }
        ordered.Reverse();
        return ordered;
    }

    internal static bool WithinFrame(DetectedLine line, int width, int height) =>
        line.Left >= 0 && line.Top >= 0 && line.Right <= width && line.Bottom <= height &&
        Width(line) > 0 && line.Height > 0;

    private static int Width(DetectedLine line) => line.Right - line.Left;

    private static double Center(DetectedLine line) => (line.Top + line.Bottom) / 2.0;

    private static int SharedWidth(DetectedLine first, DetectedLine second) =>
        Math.Max(0, Math.Min(first.Right, second.Right) - Math.Max(first.Left, second.Left));

    private static double HorizontalOverlap(DetectedLine first, DetectedLine second) =>
        (double)SharedWidth(first, second) / Math.Max(Width(first), Width(second));

    private static int VerticalOverlap(DetectedLine first, DetectedLine second) =>
        Math.Max(0, Math.Min(first.Bottom, second.Bottom) - Math.Max(first.Top, second.Top));

    private static bool FillsInteriorGap(double[] sortedCenters, double center, double pitch)
    {
        int index = Array.FindIndex(sortedCenters, value => value >= center);
        return index > 0 && sortedCenters[index] - sortedCenters[index - 1] >= 1.55 * pitch;
    }

    private static bool Between(double value, double min, double max) => value >= min && value <= max;

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        int middle = sorted.Length / 2;
        return (sorted.Length & 1) == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
