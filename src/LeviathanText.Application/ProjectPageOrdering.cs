using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public static class ProjectPageOrdering
{
    private const int MaxPages = 1000;

    public static bool HasPublisherOrder(NativeObject owner) =>
        owner.ExternalRefs.ContainsKey("iiif-manifest") ||
        owner.Surfaces.Any(surface => surface.ExternalRefs.Keys.Any(key => key.StartsWith("iiif:image:", StringComparison.Ordinal)));

    public static bool CanReorder(NativeObject owner) =>
        owner.Surfaces.Count is >= 2 and <= MaxPages
        && owner.Surfaces.All(surface => surface.Kind == "codex-page")
        && !HasPublisherOrder(owner)
        && owner.Surfaces.Select(surface => surface.Id).Distinct().Count() == owner.Surfaces.Count;

    public static IReadOnlyList<NativeSurface> Pages(NativeObject owner)
    {
        if (owner.PagePresentationOrder is not { } order || order.Count != owner.Surfaces.Count
            || order.Distinct().Count() != order.Count || !CanReorder(owner))
            return owner.Surfaces;

        var byId = owner.Surfaces.ToDictionary(surface => surface.Id);
        return order.All(byId.ContainsKey) ? order.Select(id => byId[id]).ToArray() : owner.Surfaces;
    }

    public static IReadOnlyList<EntityId> Move(NativeObject owner, IReadOnlyList<EntityId> selected, EntityId? before)
    {
        var current = Pages(owner);
        var selectedIds = selected.ToHashSet();
        if (selectedIds.Count == 0 || selectedIds.Count != selected.Count || selectedIds.Count >= current.Count
            || selected.Any(id => id.Kind != EntityKind.Surface) || before is { Kind: not EntityKind.Surface }
            || before is { } target && selectedIds.Contains(target))
            throw InvalidSelection();

        var moving = current.Where(page => selectedIds.Contains(page.Id)).Select(page => page.Id).ToArray();
        var remaining = current.Where(page => !selectedIds.Contains(page.Id)).Select(page => page.Id).ToList();
        int index = before is { } anchor ? remaining.IndexOf(anchor) : remaining.Count;
        if (moving.Length != selected.Count || index < 0)
            throw InvalidSelection();

        remaining.InsertRange(index, moving);
        return remaining;
    }

    private static InvalidDataException InvalidSelection() =>
        new("Choose distinct pages and a destination in the same document.");
}
