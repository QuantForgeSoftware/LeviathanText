using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>Resolve a line's declared current L1 within its revision inventory.</summary>
public static class NativeDiplomaticRevision
{
    public static TextRevision? Resolve(NativeLine line, ILookup<EntityId, TextRevision> revisions)
    {
        if (line.DiplomaticRevisionId is not { } id) return null;
        using var candidates = revisions[id].GetEnumerator();
        if (!candidates.MoveNext()) return null;
        var revision = candidates.Current;
        return !candidates.MoveNext() && revision.ScopeId == line.Id && revision.Layer == TextLayer.L1Diplomatic
            ? revision : null;
    }
}
