using LeviathanText.Contracts;

namespace LeviathanText.Application;

internal static class CurrentDiplomaticRevision
{
    internal static TextRevision? Resolve(ILookup<EntityId, TextRevision> revisionsById, EntityId line, EntityId revision)
    {
        var candidates = revisionsById[revision];
        var target = candidates.FirstOrDefault();
        return target is not null && !candidates.Skip(1).Any()
            && target.ScopeId == line && target.Layer == TextLayer.L1Diplomatic ? target : null;
    }
}
