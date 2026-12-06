using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Review queue derived from persisted L0 revisions (mean raw confidence stored on each).
/// Unlike the in-memory queue returned by a recognition call, this survives process restarts
/// and is reproducible; empty outputs rank first, then lowest confidence, then missing
/// confidence.
/// </summary>
public static class PersistedReviewQueue
{
    public sealed record Entry(
        EntityId LineId,
        EntityId RevisionId,
        double? MeanConfidence,
        bool EmptyOutput,
        string Text,
        ScalarRange? WorstSpan);

    public static IReadOnlyList<Entry> Build(NativeProject project, EntityId? surfaceId = null)
    {
        var entries = new List<Entry>();
        foreach (var surface in project.Objects.SelectMany(o => o.Surfaces))
        {
            if (surfaceId is { } wanted && surface.Id != wanted) continue;

            var latestByLine = new Dictionary<EntityId, TextRevision>();
            foreach (var revision in surface.Revisions)
            {
                if (revision.Layer != TextLayer.L0RawRecognition) continue;
                if (!latestByLine.TryGetValue(revision.ScopeId, out var prior) || revision.CreatedAt > prior.CreatedAt)
                    latestByLine[revision.ScopeId] = revision;
            }

            foreach (var line in surface.Lines)
            {
                if (!latestByLine.TryGetValue(line.Id, out var latest)) continue;

                var spans = latest.GraphemeConfidences
                    .Where(c => !c.Confidence.IsNone)
                    .ToList();
                double? mean = spans.Count > 0
                    ? spans.Average(c => c.Confidence.Value)
                    : latest.Confidence.IsNone ? null : latest.Confidence.Value;
                var worst = spans.Count > 0
                    ? spans.MinBy(c => c.Confidence.Value)!.Range
                    : (ScalarRange?)null;

                entries.Add(new Entry(
                    line.Id,
                    latest.Id,
                    mean,
                    string.IsNullOrWhiteSpace(latest.Text),
                    latest.Text,
                    worst));
            }
        }

        return [.. entries
            .OrderBy(e => e.EmptyOutput ? 0 : 1)
            .ThenBy(e => e.MeanConfidence ?? double.NegativeInfinity)
            .ThenBy(e => e.Text.Length)];
    }
}
