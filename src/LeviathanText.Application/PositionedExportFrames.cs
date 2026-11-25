using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

internal enum PositionedMarkupFormat { Page, Alto, Hocr, Abbyy }

internal static class PositionedExportFrames
{
    internal sealed record IncompatibleGeometry(EntityId[] LineIds, EntityId[] RegionIds)
    {
        internal bool HasAny => LineIds.Length > 0 || RegionIds.Length > 0;
    }

    internal static HashSet<EntityId> Declared(NativeProject project) =>
        project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(surface => surface.Captures)
            .Select(capture => capture.Frame?.ImageRef ?? default)
            .Where(frame => frame.Kind is EntityKind.Capture or EntityKind.Derivative)
            .ToHashSet();

    internal static bool IsDifferent(EntityId frame, NativeCapture? capture, IReadOnlySet<EntityId> declared) =>
        capture is { Frame.ImageRef: var selected }
        && selected.Kind is (EntityKind.Capture or EntityKind.Derivative)
        && frame != selected
        && declared.Contains(frame);

    internal static IncompatibleGeometry Inspect(NativeSurface surface, NativeCapture capture,
        PositionedMarkupFormat format, IReadOnlySet<EntityId> declared)
    {
        var regionIds = surface.Regions.Select(region => region.Id).ToHashSet();
        var revisions = format == PositionedMarkupFormat.Alto
            ? surface.Revisions.ToLookup(revision => revision.Id) : null;
        var lines = surface.Lines.Where(line =>
                (format == PositionedMarkupFormat.Hocr || regionIds.Contains(line.RegionId))
                && IsDifferent(line.FrameRef, capture, declared)
                && HasEmittedLineGeometry(line))
            .Select(line => line.Id).OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();
        var regions = format is PositionedMarkupFormat.Page or PositionedMarkupFormat.Alto
            ? surface.Regions.Where(region => region.Polygon.Count > 0 && IsDifferent(region.FrameRef, capture, declared))
                .Select(region => region.Id).OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray()
            : Array.Empty<EntityId>();
        return new IncompatibleGeometry(lines, regions);

        bool HasEmittedLineGeometry(NativeLine line)
        {
            if (line.Polygon.Count > 0 || line.Baseline.Count >= 2) return true;
            if (line.Baseline.Count == 0) return false;
            // ALTO omits a one-point BASELINE but uses its origin when emitting a String.
            return format != PositionedMarkupFormat.Alto
                || NativeDiplomaticRevision.Resolve(line, revisions!) is not null;
        }
    }

    internal static string FormatName(PositionedMarkupFormat format) => format.ToString().ToLowerInvariant();
}
