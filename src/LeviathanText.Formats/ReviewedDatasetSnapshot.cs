using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>Portable reviewed source pages and exact native line geometry for an explicit train/development split.</summary>
public sealed record ReviewedDatasetSnapshot(
    string Format, int Version, EntityId ProjectId, long ProjectVersion, IReadOnlyList<ReviewedDatasetPage> Pages)
{
    public const string FormatName = "leviathantext-reviewed-lines";
    public const string ManifestEntry = "dataset.json";
    public const int FormatVersion = 1;
    public const int MaxPages = 12;
    public const int MaxLines = 1200;
    public const int MaxManifestBytes = 4 * 1024 * 1024;
    public const long MaxArchiveBytes = 64L * 1024 * 1024;

    public static bool IsPartition(string? value) => value is "train" or "dev";

    public static bool IsSha256(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);

    public static bool HasGeometry(IReadOnlyList<PointD>? polygon, IReadOnlyList<PointD>? baseline, int width, int height)
    {
        if (polygon is not { Count: >= 3 and <= 128 } || baseline is null || baseline.Count is 1 or > 128
            || polygon.Distinct().Count() < 3 || baseline.Count > 0 && baseline.Distinct().Count() < 2
            || !polygon.Concat(baseline).All(point => double.IsFinite(point.X) && double.IsFinite(point.Y)
                && point.X >= 0 && point.Y >= 0 && point.X <= width && point.Y <= height))
            return false;
        double area = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            var current = polygon[i];
            var next = polygon[(i + 1) % polygon.Count];
            area += current.X * next.Y - current.Y * next.X;
        }
        return Math.Abs(area) >= 1;
    }
}

public sealed record ReviewedDatasetPage(
    EntityId ObjectId, EntityId SurfaceId, EntityId CaptureId, EntityId FrameRef, string Partition,
    string ImageEntry, string SourceSha256, IReadOnlyList<string> SourceGroups, int Width, int Height, IReadOnlyList<ReviewedDatasetLine> Lines,
    IReadOnlyDictionary<string, int> Exclusions);

public sealed record ReviewedDatasetLine(
    EntityId LineId, EntityId RevisionId, string Text, IReadOnlyList<string> AcceptedDecisionIds,
    IReadOnlyList<PointD> Polygon, IReadOnlyList<PointD> Baseline);
