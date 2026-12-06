using System.Text;
using LeviathanText.Layout;

namespace LeviathanText.Cli;

internal static class SavedRecoveryGuard
{
    private const int AnchorLength = 24;

    internal readonly record struct Reading(int Left, int Top, int Right, int Bottom, string Text)
    {
        internal PatchProjectionRecovery.Band Band => new(Top, Bottom);
        internal (int, int, int, int) Bounds => (Left, Top, Right, Bottom);
    }

    internal sealed record Seam(int DuplicateLetters, int DistinctAnchors, int SingleCopies, int RepeatedAnchors);

    internal sealed record Decision(string Reason, int? LargestGapPx, double? TypicalHeightPx, IReadOnlyList<Seam> Seams)
    {
        public string Method => "saved-overlap-evidence-v1";
    }

    internal static Decision Check(IReadOnlyList<Reading> learned, IReadOnlyList<Reading> proposed)
    {
        var oldBounds = learned.Select(row => row.Bounds).ToHashSet();
        var newBounds = proposed.Select(row => row.Bounds).ToHashSet();
        var discarded = learned.Where(row => !newBounds.Contains(row.Bounds)).ToArray();
        var added = proposed.Where(row => !oldBounds.Contains(row.Bounds)).ToArray();

        var heights = learned.Select(row => row.Band.Height).Order().ToArray();
        double typicalHeight = (heights[(heights.Length - 1) / 2] + (double)heights[heights.Length / 2]) / 2;
        int largestGap = LargestGap(discarded, proposed);
        if (largestGap > typicalHeight)
            return new("coverage-gap", largestGap, typicalHeight, []);

        var seams = new List<Seam>();
        for (int i = 1; i < learned.Count; i++)
        {
            var first = learned[i - 1];
            var second = learned[i];
            if (newBounds.Contains(first.Bounds) || newBounds.Contains(second.Bounds) ||
                Math.Max(first.Top, second.Top) >= Math.Min(first.Bottom, second.Bottom) ||
                Math.Max(first.Left, second.Left) >= Math.Min(first.Right, second.Right))
                continue;

            string duplicate = FindDuplicate(GreekLetters(first.Text), GreekLetters(second.Text));
            if (duplicate.Length == 0)
                continue;

            int top = Math.Min(first.Top, second.Top);
            int bottom = Math.Max(first.Bottom, second.Bottom);
            string replacement = string.Concat(added.Where(row => row.Top < bottom && row.Bottom > top)
                .Select(row => GreekLetters(row.Text)));
            var anchors = Enumerable.Range(0, duplicate.Length - AnchorLength + 1)
                .Select(offset => duplicate.Substring(offset, AnchorLength)).ToHashSet(StringComparer.Ordinal);
            int single = 0;
            int repeated = 0;
            foreach (string anchor in anchors)
            {
                int index = replacement.IndexOf(anchor, StringComparison.Ordinal);
                if (index < 0)
                    continue;
                if (replacement.IndexOf(anchor, index + 1, StringComparison.Ordinal) >= 0)
                    repeated++;
                else
                    single++;
            }
            seams.Add(new(duplicate.Length, anchors.Count, single, repeated));
        }

        if (seams.Count == 0)
            return new("no-overlap-duplicate", largestGap, typicalHeight, seams);
        bool confirmed = seams.All(seam => seam.RepeatedAnchors == 0 &&
            10L * seam.SingleCopies >= 9L * seam.DistinctAnchors);
        return new(confirmed ? "confirmed-duplicate" : "duplicate-not-preserved", largestGap, typicalHeight, seams);
    }

    private static int LargestGap(IEnumerable<Reading> discarded, IEnumerable<Reading> proposed)
    {
        var events = discarded.SelectMany(row => new[] { (row.Top, 1, 0), (row.Bottom, -1, 0) })
            .Concat(proposed.SelectMany(row => new[] { (row.Top, 0, 1), (row.Bottom, 0, -1) }))
            .GroupBy(e => e.Item1).OrderBy(group => group.Key);
        int oldCoverage = 0, newCoverage = 0, previous = 0, gap = 0, largest = 0;
        foreach (var group in events)
        {
            gap = oldCoverage > 0 && newCoverage == 0 ? gap + (group.Key - previous) : 0;
            largest = Math.Max(largest, gap);
            oldCoverage += group.Sum(e => e.Item2);
            newCoverage += group.Sum(e => e.Item3);
            previous = group.Key;
        }
        return largest;
    }

    private static string FindDuplicate(string first, string second)
    {
        for (int length = Math.Min(first.Length, second.Length); length >= AnchorLength; length--)
        {
            if (first.AsSpan(first.Length - length).SequenceEqual(second.AsSpan(0, length)))
                return second[..length];
        }
        return string.Empty;
    }

    private static string GreekLetters(string text)
    {
        var letters = new StringBuilder(text.Length);
        foreach (char character in text.Normalize(NormalizationForm.FormD))
        {
            char lower = char.ToLowerInvariant(character);
            if (lower is >= 'α' and <= 'ω')
                letters.Append(lower == 'ς' ? 'σ' : lower);
        }
        return letters.ToString();
    }
}
