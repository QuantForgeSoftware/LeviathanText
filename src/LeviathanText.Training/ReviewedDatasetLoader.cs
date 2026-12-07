using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Training;

/// <summary>Read a browser snapshot without extracting it, preserving its declared physical-object splits.</summary>
public static class ReviewedDatasetLoader
{
    public sealed record Loaded(ReviewedDatasetSnapshot Manifest, string ManifestSha256, P01LineDataset.Snapshot Lines);
    private const int MaxImageBytes = 16 * 1024 * 1024;
    private const int MaxTotalLinePixels = 64 * 1024 * 1024;

    public static Loaded Load(string file, LinePreprocessingProfile profile)
    {
        profile.Validate();
        profile.RequireStandardGeometry();
        using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > ReviewedDatasetSnapshot.MaxArchiveBytes)
            throw new InvalidDataException("The reviewed dataset ZIP exceeds 64 MiB.");
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        if (zip.Entries.Count is < 3 or > ReviewedDatasetSnapshot.MaxPages + 1)
            throw InvalidManifest();
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var entry in zip.Entries)
            if (entry.Length is <= 0 or > MaxImageBytes || !entries.TryAdd(entry.FullName, entry))
                throw InvalidManifest();
        if (entries.Values.Sum(entry => entry.Length) > ReviewedDatasetSnapshot.MaxArchiveBytes
            || !entries.TryGetValue(ReviewedDatasetSnapshot.ManifestEntry, out var manifestEntry))
            throw InvalidManifest();

        byte[] manifestBytes = Read(manifestEntry, ReviewedDatasetSnapshot.MaxManifestBytes);
        var manifest = ContractJson.FromJson<ReviewedDatasetSnapshot>(new UTF8Encoding(false, true).GetString(manifestBytes));
        ValidateManifest(manifest, entries);

        var train = new List<LabeledLine>();
        var development = new List<LabeledLine>();
        long linePixels = 0;
        foreach (var page in manifest.Pages)
        {
            byte[] bytes = Read(entries[page.ImageEntry], MaxImageBytes);
            var digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (!digest.Equals(page.SourceSha256, StringComparison.OrdinalIgnoreCase) || !MatchesImageSignature(page.ImageEntry, bytes))
                throw new InvalidDataException($"Dataset source {page.ImageEntry} differs from its recorded SHA-256 or image format.");
            using var decoded = ImageDecoder.DecodeBounded(bytes, page.ImageEntry, (long)page.Width * page.Height);
            if (decoded.OriginalWidth != page.Width || decoded.OriginalHeight != page.Height || decoded.IsScaled)
                throw new InvalidDataException($"Dataset source {page.ImageEntry} differs from its recorded full-resolution dimensions.");

            var partition = page.Partition == "train" ? train : development;
            foreach (var row in page.Lines)
            {
                var points = row.Polygon.Select(point => new SKPoint((float)point.X, (float)point.Y)).ToArray();
                var planned = LineCropper.PlanCrop(page.Width, page.Height, points);
                int width = Math.Max(8, (int)Math.Round((float)planned.Width * profile.Height / planned.Height));
                linePixels += (long)width * profile.Height;
                if (linePixels > MaxTotalLinePixels || width > 16_384)
                    throw new InvalidDataException("Reviewed dataset crops exceed the native input budget. Choose fewer pages or correct narrow line geometry.");
                var cropped = LineCropper.Extract(decoded.Bitmap, points);
                using var bitmap = cropped.Bitmap;
                partition.Add(new LabeledLine(row.Text, LinePreprocessor.Apply(bitmap, profile))
                {
                    SourceId = $"{page.SurfaceId}#{row.LineId}",
                });
            }
        }

        var assignment = manifest.Pages.ToDictionary(page => page.SurfaceId.ToString(), page => page.Partition, StringComparer.Ordinal);
        var snapshot = new P01LineDataset.Snapshot(train, development, [], [], train.Count + development.Count, assignment)
        {
            LoadedPartitions = DatasetPartitionAccess.TrainDev,
        };
        return new Loaded(manifest, Convert.ToHexStringLower(SHA256.HashData(manifestBytes)), snapshot);
    }

    private static void ValidateManifest(ReviewedDatasetSnapshot manifest, IReadOnlyDictionary<string, ZipArchiveEntry> entries)
    {
        if (manifest.Format != ReviewedDatasetSnapshot.FormatName || manifest.Version != ReviewedDatasetSnapshot.FormatVersion
            || manifest.ProjectId.Kind != EntityKind.Collection || manifest.ProjectVersion <= 0
            || manifest.Pages is not { Count: >= 2 and <= ReviewedDatasetSnapshot.MaxPages }
            || manifest.Pages.Count + 1 != entries.Count)
            throw InvalidManifest();
        var surfaces = new HashSet<EntityId>();
        var captures = new HashSet<EntityId>();
        var lines = new HashSet<EntityId>();
        var revisions = new HashSet<EntityId>();
        var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = new Dictionary<string, string>(StringComparer.Ordinal);
        var partitions = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < manifest.Pages.Count; index++)
        {
            var page = manifest.Pages[index];
            if (page is null || !ReviewedDatasetSnapshot.IsPartition(page.Partition)
                || page.ObjectId.Kind != EntityKind.PhysicalObject || page.SurfaceId.Kind != EntityKind.Surface
                || page.CaptureId.Kind != EntityKind.Capture || page.FrameRef.Kind is not (EntityKind.Capture or EntityKind.Derivative)
                || !surfaces.Add(page.SurfaceId) || !captures.Add(page.CaptureId) || !hashes.Add(page.SourceSha256)
                || !ReviewedDatasetSnapshot.IsSha256(page.SourceSha256) || page.Lines is not { Count: > 0 }
                || page.ImageEntry is null || !entries.ContainsKey(page.ImageEntry) || !ValidImageEntry(page.ImageEntry, index + 1)
                || page.Width is <= 0 or > 12_000 || page.Height is <= 0 or > 12_000
                || (long)page.Width * page.Height > (page.ImageEntry.EndsWith(".png", StringComparison.Ordinal) ? 16_000_000L : 32_000_000L)
                || page.SourceGroups is not { Count: <= 3 } || page.SourceGroups.Any(group => !ValidGroup(group)))
                throw InvalidManifest();
            partitions.Add(page.Partition);
            foreach (string identity in page.SourceGroups.Select(group => group.ToLowerInvariant()).Prepend(page.ObjectId.ToString()))
            {
                if (groups.TryGetValue(identity, out var earlier) && earlier != page.Partition)
                    throw new InvalidDataException("A physical object or declared source group crosses train and development.");
                groups[identity] = page.Partition;
            }
            foreach (var row in page.Lines)
            {
                if (row is null || row.LineId.Kind != EntityKind.Line || row.RevisionId.Kind != EntityKind.TranscriptionRevision
                    || !lines.Add(row.LineId) || !revisions.Add(row.RevisionId) || lines.Count > ReviewedDatasetSnapshot.MaxLines
                    || string.IsNullOrWhiteSpace(row.Text) || Encoding.UTF8.GetByteCount(row.Text) > 4096 || row.Text.Any(char.IsControl)
                    || row.AcceptedDecisionIds is not { Count: > 0 and <= 24 }
                    || row.AcceptedDecisionIds.Any(id => string.IsNullOrWhiteSpace(id) || id.Length > 128)
                    || row.AcceptedDecisionIds.Distinct(StringComparer.Ordinal).Count() != row.AcceptedDecisionIds.Count
                    || !ReviewedDatasetSnapshot.HasGeometry(row.Polygon, row.Baseline, page.Width, page.Height))
                    throw InvalidManifest();
            }
        }
        if (partitions.Count != 2)
            throw InvalidManifest();
    }

    private static bool ValidGroup(string? group)
    {
        if (group is null) return false;
        int colon = group.IndexOf(':');
        return colon > 0 && (group[..colon] is "iiif-id" or "iiif-bytes" or "pdf-bytes")
            && ReviewedDatasetSnapshot.IsSha256(group[(colon + 1)..]);
    }

    private static bool ValidImageEntry(string entry, int index)
    {
        string stem = "sources/" + index.ToString("000", CultureInfo.InvariantCulture);
        return entry == stem + ".png" || entry == stem + ".jpg" || entry == stem + ".jpeg";
    }

    private static bool MatchesImageSignature(string name, byte[] image) =>
        name.EndsWith(".png", StringComparison.Ordinal) ? image.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            : image.AsSpan().StartsWith(new byte[] { 255, 216, 255 });

    private static byte[] Read(ZipArchiveEntry entry, int limit)
    {
        if (entry.Length <= 0 || entry.Length > limit)
            throw InvalidManifest();
        var bytes = GC.AllocateUninitializedArray<byte>((int)entry.Length);
        using var stream = entry.Open();
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw InvalidManifest();
        return bytes;
    }

    private static InvalidDataException InvalidManifest() =>
        new("The reviewed dataset has unsupported or inconsistent source, geometry, label or partition evidence.");
}
