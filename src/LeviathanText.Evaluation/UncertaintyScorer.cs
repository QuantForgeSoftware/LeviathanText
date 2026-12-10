using LeviathanText.Contracts;

namespace LeviathanText.Evaluation;

/// <summary>
/// Result of stratifying a line score by excluded (uncertain/illegible/lost) spans.
/// Coverage is the fraction of reference scalars actually scored, so an empty or
/// over-masked output cannot masquerade as a good score (examples.md §1).
/// </summary>
public sealed record UncertaintyScore(
    int TotalReferenceScalars,
    int ExcludedScalars,
    int ScoredReferenceScalars,
    int ScalarDistance,
    double ScalarCer,
    double Coverage);

/// <summary>
/// Scores only the agreed (non-excluded) reference spans. Alignment is computed on
/// the full normalized scalar sequences (case-insensitive by default); operations whose reference scalar falls inside an
/// excluded range are dropped from the score, while insertions (no reference scalar)
/// are always kept as errors. Never pools uncertainty into the main CER.
/// </summary>
public static class UncertaintyScorer
{
    public static UncertaintyScore Score(string reference, string hypothesis, IReadOnlyList<ScalarRange> uncertainRanges)
        => Score(reference, hypothesis, uncertainRanges, TextComparisonProfile.CaseInsensitiveNfc);

    public static UncertaintyScore Score(string reference, string hypothesis, IReadOnlyList<ScalarRange> uncertainRanges, TextComparisonProfile profile)
    {
        if (!Enum.IsDefined(profile)) throw new ArgumentOutOfRangeException(nameof(profile));
        var refScalars = CanonicalText.ToScalars(CanonicalText.Nfc(reference));
        var hypScalars = CanonicalText.ToScalars(TextComparison.Normalize(hypothesis, profile));

        var excluded = new bool[refScalars.Count];
        foreach (var range in uncertainRanges)
        {
            if (range.Start < 0 || range.End > refScalars.Count || range.End < range.Start)
                throw new ArgumentOutOfRangeException(nameof(uncertainRanges), $"Range {range} is outside the reference ({refScalars.Count} scalars).");
            for (int i = range.Start; i < range.End; i++) excluded[i] = true;
        }

        if (profile == TextComparisonProfile.CaseInsensitiveNfc)
            (refScalars, excluded) = FoldRanges(refScalars, excluded);

        var script = EditScript.Compute(refScalars, hypScalars);

        int distance = 0;
        foreach (var op in script.Ops)
        {
            switch (op.Kind)
            {
                case EditKind.Match:
                    break;
                case EditKind.Insert:
                    distance++; // no reference anchor; always counted
                    break;
                default:
                    if (!excluded[op.ReferenceIndex]) distance++;
                    break;
            }
        }

        int excludedCount = excluded.Count(e => e);
        int scored = refScalars.Count - excludedCount;
        double cer = scored == 0 ? (distance == 0 ? 0.0 : 1.0) : (double)distance / scored;
        double coverage = refScalars.Count == 0 ? 1.0 : (double)scored / refScalars.Count;

        return new UncertaintyScore(refScalars.Count, excludedCount, scored, distance, cer, coverage);
    }

    // Ranges remain in the caller's original NFC scalar coordinates. Carry their
    // provenance through full folding, canonical ordering and recomposition. A
    // composed scalar is excluded if any of its source constituents was excluded.
    private static (List<int> Scalars, bool[] Excluded) FoldRanges(IReadOnlyList<int> original, bool[] excluded)
    {
        var provenance = new Dictionary<int, Queue<bool>>();
        var decomposed = new System.Text.StringBuilder();
        for (int i = 0; i < original.Count; i++)
        {
            var folded = CanonicalText.Nfd(TextComparison.Normalize(char.ConvertFromUtf32(original[i]), TextComparisonProfile.CaseInsensitiveNfc));
            decomposed.Append(folded);
            foreach (int scalar in CanonicalText.ToScalars(folded))
            {
                if (!provenance.TryGetValue(scalar, out var flags)) provenance.Add(scalar, flags = new());
                flags.Enqueue(excluded[i]);
            }
        }
        var ordered = CanonicalText.ToScalars(CanonicalText.Nfd(decomposed.ToString()));
        var orderedFlags = ordered.Select(scalar => provenance[scalar].Dequeue()).ToArray();
        var result = CanonicalText.ToScalars(CanonicalText.Nfc(decomposed.ToString()));
        var mapped = new bool[result.Count];
        var canonicalProvenance = new Dictionary<int, Queue<bool>>();
        for (int i = 0; i < ordered.Count; i++)
        {
            if (!canonicalProvenance.TryGetValue(ordered[i], out var flags)) canonicalProvenance.Add(ordered[i], flags = new());
            flags.Enqueue(orderedFlags[i]);
        }
        for (int i = 0; i < result.Count; i++)
            foreach (int scalar in CanonicalText.ToScalars(CanonicalText.Nfd(char.ConvertFromUtf32(result[i]))))
            {
                mapped[i] |= canonicalProvenance[scalar].Dequeue();
            }
        return (result, mapped);
    }

}
