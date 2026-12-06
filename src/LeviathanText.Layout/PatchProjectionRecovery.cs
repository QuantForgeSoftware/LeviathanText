namespace LeviathanText.Layout;

/// <summary>Recovers a fused terminal band on a single-column page using projection geometry.</summary>
public static class PatchProjectionRecovery
{
    public const string Method = "patch-projection-recovery-v1";

    public readonly record struct Band(int Top, int Bottom)
    {
        public int Height => Bottom - Top;
    }

    public sealed record Selection(int PatchPrefixCount, int ProjectionStart, int ProjectionEnd, int? ProjectionHead)
    {
        public bool Recovered => ProjectionStart < ProjectionEnd;

        public IReadOnlyList<T> Apply<T>(IReadOnlyList<T> patch, IReadOnlyList<T> projection)
        {
            if (!Recovered) return patch;
            var rows = new List<T>(PatchPrefixCount + ProjectionEnd - ProjectionStart);
            rows.Add(ProjectionHead is int head ? projection[head] : patch[0]);
            for (int i = 1; i < PatchPrefixCount; i++) rows.Add(patch[i]);
            for (int i = ProjectionStart; i < ProjectionEnd; i++) rows.Add(projection[i]);
            return rows;
        }
    }

    public static Selection Select(IReadOnlyList<Band> patch, IReadOnlyList<Band> projection)
    {
        var original = new Selection(patch.Count, 0, 0, null);
        if (patch.Count < 5 || projection.Count < 2 || !InReadingOrder(patch) ||
            !InReadingOrder(projection) || projection.Zip(projection.Skip(1)).Any(pair => pair.First.Bottom > pair.Second.Top))
            return original;

        var heights = patch.Select(band => band.Height).Order().ToArray();
        double typicalHeight = (heights[heights.Length / 2] + (double)heights[(heights.Length - 1) / 2]) / 2;
        var last = patch[^1];
        if (last.Height < 3 * typicalHeight)
            return original;

        // Consecutive tall boxes can cover the same lines after expansion of the model's bands.
        int fusedStart = patch.Count - 1;
        while (fusedStart > 0 && patch[fusedStart - 1].Height >= 2 * typicalHeight &&
            patch[fusedStart - 1].Bottom > patch[fusedStart].Top)
            fusedStart--;

        // Keep whole projection crops that intersect the fused region. This permits recovering a
        // clipped last line while avoiding a switch to projection in the rest of the margin.
        int start = 0;
        while (start < projection.Count && projection[start].Bottom <= patch[fusedStart].Top)
            start++;
        int end = start;
        while (end < projection.Count && projection[end].Top < last.Bottom)
            end++;
        if (end - start < 2 ||
            !projection.Skip(start).Take(end - start).All(band => band.Height < last.Height))
            return original;

        int keep = 0;
        while (keep < fusedStart && patch[keep].Bottom <= projection[start].Top)
            keep++;
        if (keep < 2)
            return original;

        // When the first patch crop begins a full line late, reuse a projection crop
        // that covers its lower edge closely and extends upwards into that missing band.
        int? head = null;
        for (int index = 0; index < start; index++)
        {
            var donor = projection[index];
            if (patch[0].Top - donor.Top >= typicalHeight &&
                Math.Abs(donor.Bottom - patch[0].Bottom) <= typicalHeight / 4 &&
                donor.Bottom - patch[0].Top >= 0.75 * patch[0].Height)
            {
                head = index;
                break;
            }
        }
        return new(keep, start, end, head);
    }

    private static bool InReadingOrder(IReadOnlyList<Band> bands)
    {
        for (int i = 0; i < bands.Count; i++)
            if (bands[i].Top < 0 || bands[i].Height <= 0 ||
                (i > 0 && (long)bands[i].Top + bands[i].Bottom < (long)bands[i - 1].Top + bands[i - 1].Bottom))
                return false;
        return true;
    }
}
