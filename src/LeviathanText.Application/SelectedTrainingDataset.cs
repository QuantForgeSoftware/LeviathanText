using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public static class SelectedTrainingDataset
{
    public sealed record Target(string Partition, EntityId ObjectId, EntityId SurfaceId, EntityId CaptureId,
        EntityId FrameRef, string Sha256);

    private sealed record PreparedPage(NativeCapture Capture, string Filename, ReviewedDatasetPage Page);
    private static readonly DateTimeOffset ArchiveTimestamp = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static async Task<FileStream> Export(NativeProject project, IReadOnlyList<Target> targets,
        CancellationToken cancellationToken = default)
    {
        if (targets.Count is < 2 or > ReviewedDatasetSnapshot.MaxPages
            || targets.Select(target => target.SurfaceId).Distinct().Count() != targets.Count
            || targets.Any(target => !ReviewedDatasetSnapshot.IsPartition(target.Partition))
            || targets.Select(target => target.Partition).Distinct(StringComparer.Ordinal).Count() != 2
            || targets.GroupBy(target => target.ObjectId).Any(group => group.Select(target => target.Partition).Distinct().Count() != 1))
            throw new InvalidDataException("Choose distinct pages for training and development. All pages of a physical object must use one partition.");

        var surfaceIds = targets.Select(target => target.SurfaceId).ToHashSet();
        var selected = project.Objects.SelectMany(owner => owner.Surfaces
            .Where(surface => surfaceIds.Contains(surface.Id)).Select(surface => (Owner: owner, Surface: surface))).ToArray();
        if (selected.Length != targets.Count || selected.Select(pair => pair.Surface.Id).Distinct().Count() != selected.Length)
            throw Stale();
        if (selected.Sum(pair => (long)pair.Surface.Lines.Count) > ReviewedDatasetSnapshot.MaxLines)
            throw new InvalidDataException("The selected pages include more than 1,200 lines. Choose fewer pages.");

        var selectedLines = selected.SelectMany(pair => pair.Surface.Lines).Select(line => line.Id).ToHashSet();
        var selectedRevisions = selected.SelectMany(pair => pair.Surface.Lines).Select(line => line.DiplomaticRevisionId)
            .OfType<EntityId>().ToHashSet();
        var allSurfaces = project.Objects.SelectMany(owner => owner.Surfaces).ToArray();
        if (allSurfaces.SelectMany(surface => surface.Lines).Count(line => selectedLines.Contains(line.Id)) != selectedLines.Count
            || allSurfaces.SelectMany(surface => surface.Revisions).Where(revision => selectedRevisions.Contains(revision.Id))
                .GroupBy(revision => revision.Id).Any(group => group.Skip(1).Any()))
            throw new InvalidDataException("The selected lines or current diplomatic revisions have ambiguous identities.");

        var pages = selected.ToDictionary(pair => pair.Surface.Id);
        var prepared = new List<PreparedPage>(targets.Count);
        var imageHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var partitionsBySource = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (owner, surface) = pages[target.SurfaceId];
            if (owner.Id != target.ObjectId || project.Objects.Count(item => item.Id == owner.Id) != 1)
                throw Stale();
            var capture = NativeImageTarget.Capture(project, surface, "A dataset page needs a primary capture.");
            var frame = capture.Frame;
            var checksum = frame?.ImageChecksum;
            if (capture.Id != target.CaptureId || frame?.ImageRef != target.FrameRef || checksum is null
                || !string.Equals(checksum.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
                || !ReviewedDatasetSnapshot.IsSha256(checksum.Digest)
                || !string.Equals(checksum.Digest, target.Sha256, StringComparison.OrdinalIgnoreCase))
                throw Stale();
            if (!imageHashes.Add(checksum.Digest))
                throw new InvalidDataException("Two selected pages repeat the same source image. Choose one capture of that source.");

            var groups = SourceGroups(owner);
            foreach (string group in groups)
            {
                if (partitionsBySource.TryGetValue(group, out var prior) && prior != target.Partition)
                    throw new InvalidDataException("A shared IIIF or PDF source cannot cross training and development partitions.");
                partitionsBySource[group] = target.Partition;
            }
            int width = capture.WidthPx ?? 0, height = capture.HeightPx ?? 0;
            var filename = ProjectBundle.RegisteredImageFilename(surface, capture);
            var extension = Path.GetExtension(filename)?.ToLowerInvariant();
            if (filename is null || extension is not (".png" or ".jpg" or ".jpeg") || width <= 0 || height <= 0)
                throw new InvalidDataException("Dataset pages need a registered local PNG or JPEG source with known dimensions.");
            if (surface.Lines.Select(line => line.Split).Concat(surface.Regions.Select(region => region.Split))
                .Any(sourceSplit => !string.IsNullOrWhiteSpace(sourceSplit) && sourceSplit != target.Partition))
                throw new InvalidDataException("A selected page has reserved, mixed or different source split labels.");

            prepared.Add(PreparePage(project, owner, surface, capture, target, filename, extension, groups, width, height, prepared.Count + 1));
        }

        var manifest = new ReviewedDatasetSnapshot(ReviewedDatasetSnapshot.FormatName, ReviewedDatasetSnapshot.FormatVersion,
            project.Id, project.Version, prepared.Select(item => item.Page).ToArray());
        byte[] json = Encoding.UTF8.GetBytes(ContractJson.ToJson(manifest));
        if (json.Length > ReviewedDatasetSnapshot.MaxManifestBytes)
            throw new InvalidDataException("The dataset manifest exceeds 4 MiB. Choose fewer pages.");

        var output = ProjectBundle.OpenPrivateExportArchive("reviewed-dataset");
        try
        {
            long remaining = ReviewedDatasetSnapshot.MaxArchiveBytes - json.Length;
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                await Write(zip, ReviewedDatasetSnapshot.ManifestEntry, json, CompressionLevel.Optimal, cancellationToken);
                foreach (var item in prepared)
                {
                    byte[] image = await CaptureDisplayService.ReadVerifiedArchiveSource(project, item.Capture, item.Filename, cancellationToken);
                    remaining -= image.Length;
                    if (remaining < 0)
                        throw new InvalidDataException("The selected source images and manifest exceed 64 MiB.");
                    await Write(zip, item.Page.ImageEntry, image, CompressionLevel.NoCompression, cancellationToken);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (output.Length > ReviewedDatasetSnapshot.MaxArchiveBytes)
                throw new InvalidDataException("The dataset ZIP exceeds the 64-MiB download limit.");
            output.Position = 0;
            return output;
        }
        catch
        {
            await output.DisposeAsync();
            throw;
        }
    }

    private static string[] SourceGroups(NativeObject owner)
    {
        var groups = new List<string>();
        foreach (var (kind, identity) in new[] {
            ("iiif-id", owner.ExternalRefs.GetValueOrDefault("iiif-manifest")),
            ("iiif-bytes", owner.Metadata.GetValueOrDefault(InterchangeService.IiifUploadSourceChecksum)),
            ("pdf-bytes", owner.Metadata.GetValueOrDefault(InterchangeService.PdfUploadSourceChecksum)),
        })
            if (!string.IsNullOrWhiteSpace(identity))
            {
                string canonical = kind == "iiif-id" ? identity : identity.ToLowerInvariant();
                groups.Add(kind + ":" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))));
            }
        return groups.ToArray();
    }

    private static PreparedPage PreparePage(NativeProject project, NativeObject owner, NativeSurface surface, NativeCapture capture,
        Target target, string filename, string extension, IReadOnlyList<string> groups, int width, int height, int index)
    {
        var labels = TrainingDataExport.Export(project with { Objects = [owner with { Surfaces = [surface] }] })
            .Lines.ToDictionary(label => label.LineId);
        var revisions = surface.Revisions.ToLookup(revision => revision.Id);
        var reviews = surface.ReviewDecisions.ToLookup(review => (review.LineId, review.RevisionId));
        var regions = surface.Regions.ToLookup(region => region.Id);
        var exclusions = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var rows = new List<ReviewedDatasetLine>();
        foreach (var line in surface.Lines)
        {
            var label = labels[line.Id];
            string? reason = label.ExclusionReason;
            if (reason is null && (label.Status != "clean" || label.AnnotationKinds.Any(kind =>
                kind is nameof(AnnotationKind.NotYetTranscribed) or nameof(AnnotationKind.Unclear) or nameof(AnnotationKind.Illegible)
                    or nameof(AnnotationKind.Lost) or nameof(AnnotationKind.AlternativeReading) or nameof(AnnotationKind.UnidentifiedMark)
                    or nameof(AnnotationKind.Erased))))
                reason = "uncertain-or-unresolved-text";
            if (reason is null && (label.RevisionId is not { } revisionId
                || revisions[revisionId].SingleOrDefault()?.Author is not { IsModel: false }))
                reason = "requires-human-current-l1";
            if (reason is null && (Encoding.UTF8.GetByteCount(label.Text) > 4096 || label.Text.Any(char.IsControl)))
                reason = "invalid-line-label";
            var effective = ReviewService.LatestReviewerDecisions(ReviewService.ChronologicalDecisions(
                reviews[(line.Id, label.RevisionId ?? default)])).ToArray();
            if (reason is null && (effective.Length is 0 or > 24 || effective.Any(decision =>
                decision.Outcome != ReviewOutcome.Accept || string.IsNullOrWhiteSpace(decision.Reviewer) ||
                string.IsNullOrWhiteSpace(decision.Id) || decision.Id.Length > 128)
                || effective.Select(decision => decision.Id).Distinct(StringComparer.Ordinal).Count() != effective.Length))
                reason = "current-l1-not-accepted";
            if (reason is null && (line.FrameRef != capture.Frame.ImageRef
                || regions[line.RegionId].Count() != 1 || regions[line.RegionId].First().FrameRef != capture.Frame.ImageRef
                || !ReviewedDatasetSnapshot.HasGeometry(line.Polygon, line.Baseline, width, height)))
                reason = "invalid-source-geometry";
            if (reason is not null)
            {
                exclusions[reason] = exclusions.GetValueOrDefault(reason) + 1;
                continue;
            }
            rows.Add(new ReviewedDatasetLine(line.Id, label.RevisionId!.Value, label.Text,
                effective.Select(decision => decision.Id).ToArray(), line.Polygon, line.Baseline));
        }

        if (rows.Count == 0)
            throw new InvalidDataException($"Selected page {surface.Id} has no accepted, clean current diplomatic lines with source geometry.");
        var page = new ReviewedDatasetPage(owner.Id, surface.Id, capture.Id, capture.Frame.ImageRef, target.Partition,
            $"sources/{index.ToString("000", System.Globalization.CultureInfo.InvariantCulture)}{extension}", target.Sha256.ToLowerInvariant(), groups,
            width, height, rows, exclusions);
        return new PreparedPage(capture, filename, page);
    }

    private static async Task Write(ZipArchive zip, string name, byte[] bytes, CompressionLevel compression,
        CancellationToken cancellationToken)
    {
        var member = zip.CreateEntry(name, compression);
        member.LastWriteTime = ArchiveTimestamp;
        await using var output = member.Open();
        await output.WriteAsync(bytes, cancellationToken);
    }

    private static LeviathanException Stale() => new(new LeviathanError
    {
        Code = ErrorCode.FrameUnregistered, Scope = "reviewed-dataset", Message = "The selected objects, captures, or source checksums changed.",
    });
}
