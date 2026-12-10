namespace LeviathanText.Evaluation;

/// <summary>Ground truth for one line/region. A blank (uninscribed) region is explicit, never inferred.</summary>
public sealed record LineTruth(string LineId, string Reference, bool IsBlank = false);

/// <summary>A model output for one line. Null hypothesis = the line was not proposed at all.</summary>
public sealed record LinePrediction(string LineId, string? Hypothesis);

/// <summary>Per-line outcome, retained so a report can drill into failures.</summary>
public sealed record LineOutcome(
    string LineId,
    int ReferenceScalars,
    int ScalarDistance,
    bool Missed,
    int BlankRegionInsertions);

/// <summary>
/// Page-level score. Missed lines and text recognized on blank regions are counted
/// in the denominator, never dropped (examples.md §1, EX-9).
/// </summary>
public sealed record PageScore(
    int LineCount,
    int ReferenceScalarLength,
    int ScalarDistance,
    double ScalarCer,
    int MissedLines,
    int BlankRegionInsertions,
    IReadOnlyList<LineOutcome> Lines);

/// <summary>Aggregates line scores with explicit blank/missed-line handling.</summary>
public static class PageScorer
{
    public static PageScore Evaluate(IEnumerable<(LineTruth Truth, LinePrediction? Prediction)> lines)
        => Evaluate(lines, TextComparisonProfile.CaseInsensitiveNfc);

    public static PageScore Evaluate(IEnumerable<(LineTruth Truth, LinePrediction? Prediction)> lines,
        TextComparisonProfile profile)
    {
        if (!Enum.IsDefined(profile)) throw new ArgumentOutOfRangeException(nameof(profile));
        int lineCount = 0, referenceScalars = 0, distance = 0, missed = 0, blankInsertions = 0;
        var outcomes = new List<LineOutcome>();

        foreach (var (truth, prediction) in lines)
        {
            lineCount++;
            string? hypothesis = prediction?.Hypothesis;

            if (truth.IsBlank)
            {
                int inserted = string.IsNullOrEmpty(hypothesis) ? 0 : CanonicalText.ScalarLength(TextComparison.Normalize(hypothesis, profile));
                blankInsertions += inserted;
                distance += inserted;
                outcomes.Add(new LineOutcome(truth.LineId, 0, inserted, Missed: false, inserted));
                continue;
            }

            string normalizedReference = TextComparison.Normalize(truth.Reference, profile);
            if (string.IsNullOrEmpty(hypothesis))
            {
                // Whole line missed: scored as a full deletion, not omitted.
                int referenceLength = CanonicalText.ScalarLength(normalizedReference);
                referenceScalars += referenceLength;
                missed++;
                distance += referenceLength;
                outcomes.Add(new LineOutcome(truth.LineId, referenceLength, referenceLength, Missed: true, 0));
                continue;
            }

            var reference = CanonicalText.ToScalars(normalizedReference);
            var predicted = CanonicalText.ToScalars(TextComparison.Normalize(hypothesis, profile));
            int lineDistance = EditScript.MeasureDistance(reference, predicted);
            referenceScalars += reference.Count;
            distance += lineDistance;
            outcomes.Add(new LineOutcome(truth.LineId, reference.Count, lineDistance, Missed: false, 0));
        }

        double denominator = referenceScalars + blankInsertions;
        double cer = denominator == 0 ? 0.0 : distance / denominator;

        return new PageScore(lineCount, referenceScalars, distance, cer, missed, blankInsertions, outcomes);
    }
}
