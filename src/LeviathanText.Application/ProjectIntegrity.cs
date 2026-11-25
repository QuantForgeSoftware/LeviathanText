using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Read-only integrity audit for persisted native projects. It reports duplicate IDs,
/// dangling references and annotation/revision mismatches without rewriting the document.
/// Recovery remains an explicit copy-and-review operation using backups and revision history.
/// </summary>
public static class ProjectIntegrity
{
    public sealed record Issue(string Code, string Scope, string Message);

    internal const string InvalidRetractionContainer = "invalid-retraction-container";
    internal const string InvalidReviewContainer = "invalid-review-container";
    internal const string InvalidRevisionContainer = "invalid-revision-container";
    internal const string InvalidCaptureFrame = "invalid-capture-frame";
    internal const string InvalidCaptureChecksum = "invalid-capture-checksum";
    internal const string InvalidRevisionText = "invalid-revision-text";
    internal const string InvalidRevisionAuthor = "invalid-revision-author";

    public static IReadOnlyList<Issue> Audit(NativeProject project)
    {
        var issues = new List<Issue>();
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var revisionClaims = new Lazy<ILookup<EntityId, TextRevision>?>(() =>
            IndexCompleteHistory(project, surface => surface.Revisions, revision => revision.Id));
        var annotationClaims = new Lazy<ILookup<EntityId, Annotation>?>(() =>
            IndexCompleteHistory(project, surface => surface.Annotations, annotation => annotation.Id));
        void Register(EntityId id, string scope)
        {
            var key = id.ToString();
            if (ids.TryGetValue(key, out var first))
                issues.Add(new Issue("duplicate-id", scope, $"ID {key} is also used by {first}."));
            else
                ids[key] = scope;
        }

        foreach (var obj in NativeTraversalInventory.Audit(project.Objects, "invalid-object-container", project.Id.ToString(), issues))
        {
            Register(obj.Id, "object");
            var surfaceRows = NativeTraversalInventory.Audit(obj.Surfaces, "invalid-surface-container", obj.Id.ToString(), issues);
            var hasSurfaceInventory = NativeTraversalInventory.Complete(obj.Surfaces);
            var objectSurfaceIds = surfaceRows.Select(s => s.Id).ToHashSet();
            _ = NativeTraversalInventory.Audit(obj.Attachments, "invalid-attachment-container", obj.Id.ToString(), issues);
            foreach (var fragment in NativeTraversalInventory.Audit(obj.Fragments, "invalid-fragment-container", obj.Id.ToString(), issues))
            {
                Register(fragment.Id, $"object {obj.Id}");
                if (fragment.ExternalRefs is null || fragment.Metadata is null)
                    issues.Add(new Issue("invalid-fragment-fields", fragment.Id.ToString(),
                        "Fragment metadata or external references are null instead of a dictionary."));
                if (fragment.SurfaceIds is null)
                {
                    issues.Add(new Issue("invalid-fragment-surface-container", fragment.Id.ToString(),
                        "Fragment surface references are null instead of a collection."));
                    continue;
                }
                if (fragment.SurfaceIds.Count == 0)
                    issues.Add(new Issue("empty-fragment", fragment.Id.ToString(),
                        "Fragment references no surfaces."));
                foreach (var surfaceId in fragment.SurfaceIds)
                    if (hasSurfaceInventory && !objectSurfaceIds.Contains(surfaceId))
                        issues.Add(new Issue("dangling-fragment-surface", fragment.Id.ToString(),
                            $"Fragment surface {surfaceId} does not belong to object {obj.Id}."));
            }
            foreach (var surface in surfaceRows)
            {
                Register(surface.Id, "surface");
                AuditGeometryHistory(surface, issues);
                var captureRows = NativeTraversalInventory.Audit(surface.Captures, "invalid-capture-container", surface.Id.ToString(), issues);
                var regionRows = NativeTraversalInventory.Audit(surface.Regions, "invalid-region-container", surface.Id.ToString(), issues);
                var lineRows = NativeTraversalInventory.Audit(surface.Lines, "invalid-line-container", surface.Id.ToString(), issues);
                var hasCaptureInventory = NativeTraversalInventory.Complete(surface.Captures);
                var hasRegionInventory = NativeTraversalInventory.Complete(surface.Regions);
                var hasLineInventory = NativeTraversalInventory.Complete(surface.Lines);
                var captures = captureRows.Select(c => c.Id).ToHashSet();
                foreach (var group in captureRows.Select(capture => capture.Frame?.ImageRef ?? default)
                             .Where(frame => frame.Kind == EntityKind.Derivative).GroupBy(frame => frame))
                    if (group.Count() == 1) captures.Add(group.Key);
                var regions = regionRows.Select(r => r.Id).ToHashSet();
                var lines = lineRows.Select(l => l.Id).ToHashSet();
                var annotations = surface.Annotations ?? [];
                if (surface.Annotations is null)
                    issues.Add(new Issue("invalid-annotation-container", surface.Id.ToString(),
                        "Annotations are null instead of a collection."));
                // Duplicates are findings, not reasons for the audit to throw: keep the first
                // instance for downstream reference checks.
                var hasRevisionInventory = surface.Revisions is not null;
                var revisionRows = surface.Revisions ?? [];
                if (!hasRevisionInventory)
                    issues.Add(new Issue(InvalidRevisionContainer, surface.Id.ToString(),
                        "Revisions are null instead of a collection."));
                var revisionGroups = revisionRows.OfType<TextRevision>().GroupBy(r => r.Id)
                    .ToDictionary(g => g.Key, g => g.ToArray());
                var revisions = revisionGroups.ToDictionary(pair => pair.Key, pair => pair.Value[0]);
                var terminalAncestry = IndexTerminalAncestry(revisions);
                var annotationsByRevision = annotations.OfType<Annotation>().ToLookup(a => a.AnchoredRevisionId);
                var linesById = lineRows.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());
                foreach (var capture in captureRows)
                {
                    Register(capture.Id, $"surface {surface.Id}");
                    if (capture.Frame is null)
                        issues.Add(new Issue(InvalidCaptureFrame, capture.Id.ToString(), "Capture frame is null."));
                    else if (capture.Frame.ImageChecksum is null)
                        issues.Add(new Issue(InvalidCaptureChecksum, capture.Id.ToString(), "Capture frame checksum is null."));
                }
                foreach (var region in regionRows)
                {
                    Register(region.Id, $"surface {surface.Id}");
                    if (region.Polygon is null)
                        issues.Add(new Issue("invalid-region-geometry-container", region.Id.ToString(), "Region polygon is null instead of a collection."));
                    if (region.Languages is null)
                        issues.Add(new Issue("invalid-region-language-container", region.Id.ToString(), "Region languages are null instead of a collection."));
                    AuditTags(region.Tags, "invalid-region-tag-container", region.Id.ToString(), issues);
                    if (hasCaptureInventory && region.FrameRef != default && !captures.Contains(region.FrameRef))
                        issues.Add(new Issue("dangling-frame", region.Id.ToString(),
                            "Region frame is not a capture on this surface."));
                }
                foreach (var duplicateSource in lineRows
                             .Where(line => line.Tags is not null && line.Tags.TryGetValue("source-id", out var value) && value is { Count: > 0 })
                             .GroupBy(line => line.Tags["source-id"][0], StringComparer.Ordinal)
                             .Where(group => group.Count() > 1))
                    issues.Add(new Issue("duplicate-source-id", surface.Id.ToString(),
                        $"Source line id '{duplicateSource.Key}' occurs {duplicateSource.Count()} times on this surface."));

                foreach (var line in lineRows)
                {
                    Register(line.Id, $"surface {surface.Id}");
                    if (line.Polygon is null || line.Baseline is null)
                        issues.Add(new Issue("invalid-line-geometry-container", line.Id.ToString(), "Line polygon or baseline is null instead of a collection."));
                    if (line.Languages is null)
                        issues.Add(new Issue("invalid-line-language-container", line.Id.ToString(), "Line languages are null instead of a collection."));
                    AuditTags(line.Tags, "invalid-line-tag-container", line.Id.ToString(), issues);
                    // A default region/capture is an unplaced line, not corruption.
                    if (hasRegionInventory && line.RegionId != default && !regions.Contains(line.RegionId))
                        issues.Add(new Issue("dangling-region", line.Id.ToString(),
                            "Line region does not exist on this surface."));
                    if (hasCaptureInventory && line.FrameRef != default && !captures.Contains(line.FrameRef))
                        issues.Add(new Issue("dangling-frame", line.Id.ToString(),
                            "Line frame is not a capture on this surface."));
                    if (hasRevisionInventory && line.DiplomaticRevisionId is { } pointer
                        && (!revisions.TryGetValue(pointer, out var revision)
                            || revision.ScopeId != line.Id
                            || revision.Layer != TextLayer.L1Diplomatic))
                        issues.Add(new Issue("dangling-line-revision", line.Id.ToString(),
                            "Diplomatic revision pointer is missing, wrong-scope or not L1."));
                }

                foreach (var revision in revisionRows)
                {
                    if (revision is null)
                    {
                        issues.Add(new Issue(InvalidRevisionContainer, surface.Id.ToString(),
                            "Revisions contain a null entry."));
                        continue;
                    }
                    Register(revision.Id, $"surface {surface.Id}");
                    bool scopeExists = revision.ScopeId == surface.Id || lines.Contains(revision.ScopeId);
                    if (hasLineInventory && !scopeExists)
                        issues.Add(new Issue("dangling-revision-scope", revision.Id.ToString(),
                            "Revision scope is neither this surface nor one of its lines."));
                    if (revision.ParentRevisionId is { } parent)
                    {
                        if (!revisions.TryGetValue(parent, out var parentRevision))
                        {
                            var foreign = UniqueClaim(revisionClaims.Value, parent);
                            issues.Add(new Issue("dangling-parent", revision.Id.ToString(),
                                foreign is not null && (foreign.ScopeId != revision.ScopeId || foreign.Layer != revision.Layer)
                                    ? "Parent revision is on another surface and has a different scope or layer."
                                    : "Parent revision is missing."));
                        }
                        else if (parentRevision.ScopeId != revision.ScopeId || parentRevision.Layer != revision.Layer)
                            issues.Add(new Issue("parent-scope-mismatch", revision.Id.ToString(),
                                "Parent revision has a different scope or layer."));
                        else if (!terminalAncestry.TryGetValue(parent, out var source)
                                 || (terminalAncestry.TryGetValue(revision.Id, out var target)
                                     && target.Enter <= source.Enter && source.Exit <= target.Exit))
                            issues.Add(new Issue("revision-cycle", revision.Id.ToString(),
                                "Revision ancestry contains a cycle."));
                    }
                    if (revision.Text is null)
                        issues.Add(new Issue(InvalidRevisionText, revision.Id.ToString(), "Revision text is null."));
                    if (revision.Author?.Id is null)
                        issues.Add(new Issue(InvalidRevisionAuthor, revision.Id.ToString(), "Revision author or author ID is null."));
                    int? scalars = revision.Text is { } text
                        ? LeviathanText.Core.Unicode.ScalarText.ScalarLength(text)
                        : null;
                    if (revision.GraphemeConfidences is null)
                        issues.Add(new Issue("invalid-confidence-container", revision.Id.ToString(),
                            "Confidence entries are null instead of a collection."));
                    else foreach (var span in revision.GraphemeConfidences)
                    {
                        if (span is null)
                            issues.Add(new Issue("invalid-confidence-container", revision.Id.ToString(),
                                "Confidence collection contains a null entry."));
                        else if (scalars.HasValue && span.Range.End > scalars.Value)
                            issues.Add(new Issue("confidence-out-of-range", revision.Id.ToString(),
                                $"Confidence range ends at {span.Range.End}, text has {scalars} scalars."));
                    }
                    foreach (var annotation in annotationsByRevision[revision.Id])
                        if (scalars.HasValue && annotation.Range.End > scalars.Value)
                            issues.Add(new Issue("annotation-out-of-range", annotation.Id.ToString(),
                                $"Annotation range ends at {annotation.Range.End}, text has {scalars} scalars."));
                }

                foreach (var annotation in annotations)
                {
                    if (annotation is null)
                    {
                        issues.Add(new Issue("invalid-annotation-container", surface.Id.ToString(),
                            "Annotation collection contains a null entry."));
                        continue;
                    }
                    Register(annotation.Id, $"surface {surface.Id}");
                    if (hasRevisionInventory && !revisions.ContainsKey(annotation.AnchoredRevisionId))
                        issues.Add(new Issue("dangling-annotation-anchor", annotation.Id.ToString(),
                            "Annotation revision is missing."));
                    if (hasRevisionInventory && annotation.ExpansionRevisionId is { } expansion && !revisions.ContainsKey(expansion))
                        issues.Add(new Issue("dangling-expansion", annotation.Id.ToString(),
                            "Expansion revision is missing."));
                    AuditExpansion(annotation, revisionGroups, issues);
                }
                var retractionIds = new HashSet<string>(StringComparer.Ordinal);
                var annotationIds = annotations.OfType<Annotation>().Select(annotation => annotation.Id).ToHashSet();
                if (surface.AnnotationRetractions is null)
                    issues.Add(new Issue(InvalidRetractionContainer, surface.Id.ToString(),
                        "Annotation retractions are null instead of a collection."));
                foreach (var retraction in surface.AnnotationRetractions ?? [])
                {
                    if (retraction is null)
                    {
                        issues.Add(new Issue(InvalidRetractionContainer, surface.Id.ToString(),
                            "Annotation retractions contain a null entry."));
                        continue;
                    }
                    if (!retractionIds.Add(retraction.Id))
                        issues.Add(new Issue("duplicate-retraction-id", retraction.Id,
                            "Two retractions share the same audit id."));
                    if (surface.Annotations is not null && !annotationIds.Contains(retraction.AnnotationId))
                        issues.Add(new Issue("dangling-retraction", retraction.Id,
                            UniqueClaim(annotationClaims.Value, retraction.AnnotationId) is not null
                                ? "Retracted annotation is on another surface."
                                : "Retracted annotation is missing."));
                }
                var reviewIds = new HashSet<string>(StringComparer.Ordinal);
                if (surface.ReviewDecisions is null)
                    issues.Add(new Issue(InvalidReviewContainer, surface.Id.ToString(),
                        "Review decisions are null instead of a collection."));
                foreach (var review in surface.ReviewDecisions ?? [])
                {
                    if (review is null)
                    {
                        issues.Add(new Issue(InvalidReviewContainer, surface.Id.ToString(),
                            "Review decisions contain a null entry."));
                        continue;
                    }
                    if (!reviewIds.Add(review.Id))
                        issues.Add(new Issue("duplicate-review-id", review.Id,
                            "Two review decisions share the same audit id."));
                    if (hasLineInventory && !linesById.ContainsKey(review.LineId))
                        issues.Add(new Issue("dangling-review-line", review.Id, "Reviewed line is missing."));
                    if (!hasRevisionInventory) continue;
                    if (!revisions.TryGetValue(review.RevisionId, out var reviewedRevision))
                        issues.Add(new Issue("dangling-review-revision", review.Id, "Reviewed revision is missing."));
                    else if (reviewedRevision.ScopeId != review.LineId)
                        issues.Add(new Issue("review-scope-mismatch", review.Id,
                            "Reviewed revision belongs to a different line."));
                    if (review.CorrectedRevisionId is { } corrected)
                    {
                        if (!revisions.TryGetValue(corrected, out var correctedRevision))
                            issues.Add(new Issue("dangling-review-correction", review.Id,
                                "Corrected revision is missing."));
                        else if (correctedRevision.ScopeId != review.LineId)
                            issues.Add(new Issue("review-correction-scope-mismatch", review.Id,
                                "Corrected revision belongs to a different line."));
                    }
                }
            }
        }
        return issues;
    }

    private static ILookup<EntityId, T>? IndexCompleteHistory<T>(NativeProject project,
        Func<NativeSurface, IReadOnlyList<T>?> selectHistory, Func<T, EntityId> getId) where T : class
    {
        if (!NativeTraversalInventory.Complete(project.Objects)) return null;
        var histories = new List<IReadOnlyList<T>>();
        foreach (var obj in project.Objects)
        {
            if (!NativeTraversalInventory.Complete(obj.Surfaces)) return null;
            foreach (var surface in obj.Surfaces)
            {
                var history = selectHistory(surface);
                if (history is null || !NativeTraversalInventory.Complete(history)) return null;
                histories.Add(history);
            }
        }
        return histories.SelectMany(history => history).ToLookup(getId);
    }

    private static T? UniqueClaim<T>(ILookup<EntityId, T>? claims, EntityId id) where T : class
    {
        var matches = claims?[id];
        return matches is not null && matches.Any() && !matches.Skip(1).Any() ? matches.First() : null;
    }

    // Canonical (first occurrence) parent links form a functional graph.
    // Walking its reverse edges from terminal roots reaches precisely the
    // acyclic histories; the others reach a cycle. A DFS interval also tells
    // whether a duplicate row's alternate parent leads back to its own ID.
    private static Dictionary<EntityId, (int Enter, int Exit)> IndexTerminalAncestry(
        IReadOnlyDictionary<EntityId, TextRevision> revisions)
    {
        var children = revisions.Values.ToLookup(revision => revision.ParentRevisionId);
        var ranges = new Dictionary<EntityId, (int Enter, int Exit)>(revisions.Count);
        var stack = new Stack<(EntityId Id, bool Closing)>();
        var time = 0;
        foreach (var revision in revisions.Values)
        {
            if (revision.ParentRevisionId is { } parent && revisions.ContainsKey(parent)) continue;
            stack.Push((revision.Id, false));
            while (stack.TryPop(out var node))
            {
                if (node.Closing)
                {
                    ranges[node.Id] = (ranges[node.Id].Enter, time);
                    continue;
                }
                ranges.Add(node.Id, (time++, 0));
                stack.Push((node.Id, true));
                foreach (var child in children[node.Id])
                    stack.Push((child.Id, false));
            }
        }
        return ranges;
    }

    private static void AuditTags(IReadOnlyDictionary<string, IReadOnlyList<string>>? tags, string code, string scope,
        List<Issue> issues)
    {
        if (tags is null || tags.Values.Any(value => value is null))
            issues.Add(new Issue(code, scope, "Tags or a tag-value collection are null."));
    }

    private static void AuditGeometryHistory(NativeSurface surface, List<Issue> issues)
    {
        var scope = surface.Id.ToString();
        if (surface.GeometryEdits is null)
        {
            issues.Add(new Issue("invalid-geometry-history-container", scope,
                "Geometry history is null instead of a collection."));
            return;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edit in surface.GeometryEdits)
        {
            if (edit is null)
            {
                issues.Add(new Issue("invalid-geometry-history-container", scope,
                    "Geometry history contains a null entry."));
                continue;
            }

            if (!string.IsNullOrEmpty(edit.Id) && !ids.Add(edit.Id))
                issues.Add(new Issue("duplicate-geometry-edit-id", scope,
                    $"Geometry edit ID '{edit.Id}' occurs more than once on this surface."));

            if (edit.Kind == GeometryEditKind.LineGeometry)
            {
                AuditSnapshot(edit.Id, edit.Before, "before");
                AuditSnapshot(edit.Id, edit.After, "after");
            }
        }

        void AuditSnapshot(string editId, string? snapshot, string state)
        {
            if (!string.IsNullOrWhiteSpace(snapshot) && GeometryService.ParseLineGeometrySnapshot(snapshot) is null)
                issues.Add(new Issue("invalid-geometry-snapshot", scope,
                    $"Geometry edit '{editId}' has a malformed {state} snapshot."));
        }
    }

    private static void AuditExpansion(Annotation annotation,
        IReadOnlyDictionary<EntityId, TextRevision[]> revisions, List<Issue> issues)
    {
        if (annotation.Kind != AnnotationKind.Abbreviation) return;
        var scope = annotation.Id.ToString();
        if (annotation.ExpansionRevisionId is not { } id || annotation.ExpansionRange is not { } range)
        {
            issues.Add(new Issue("incomplete-expansion-link", scope,
                "Abbreviation does not link both an expansion revision and scalar range."));
            return;
        }
        // The existing dangling-expansion finding covers an absent target. A
        // duplicate source/target cannot authorize choosing one reading here.
        if (!revisions.TryGetValue(id, out var targets)) return;
        revisions.TryGetValue(annotation.AnchoredRevisionId, out var anchors);
        if (targets.Length != 1 || anchors is { Length: > 1 })
        {
            issues.Add(new Issue("ambiguous-expansion", scope,
                "Expansion source or target revision identity is ambiguous."));
            return;
        }
        var target = targets[0];
        if (target.Layer != TextLayer.L2Editorial
            || anchors is { Length: 1 } && target.ScopeId != anchors[0].ScopeId)
            issues.Add(new Issue("expansion-scope-mismatch", scope,
                "Expansion is not an L2 revision in the anchored revision's scope."));
        if (target.Text is null)
        {
            if (range.IsEmpty)
                issues.Add(new Issue("expansion-out-of-range", scope, "Expansion range must be nonempty."));
            return;
        }
        int length = LeviathanText.Core.Unicode.ScalarText.ScalarLength(target.Text);
        if (range.IsEmpty || range.End > length)
        {
            issues.Add(new Issue("expansion-out-of-range", scope,
                $"Expansion range must be nonempty and within {length} scalars."));
            return;
        }
        if (!string.Equals(LeviathanText.Core.Unicode.ScalarText.Slice(target.Text, range.Start, range.End),
            annotation.ExpansionText, StringComparison.Ordinal))
            issues.Add(new Issue("expansion-text-mismatch", scope,
                "Expansion text differs from the exact linked scalar span."));
    }

    public static string ToJson(IReadOnlyList<Issue> issues) =>
        System.Text.Json.JsonSerializer.Serialize(issues, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        });

    public static string ToCsv(IReadOnlyList<Issue> issues)
    {
        var builder = new System.Text.StringBuilder("code,scope,message\n");
        foreach (var issue in issues)
            builder.AppendLine($"{Quote(issue.Code)},{Quote(issue.Scope)},{Quote(issue.Message)}");
        return builder.ToString();
    }

    private static string Quote(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
