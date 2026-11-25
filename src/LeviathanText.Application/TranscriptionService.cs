using LeviathanText.Contracts;
using LeviathanText.Core.Text;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Transcription write use cases (todo Phase 2: users transcribe/review with layers,
/// revision-based undo and source-linked annotations). All writes go through the
/// revision semantics: stale parents fail with <see cref="ErrorCode.RevisionConflict"/>,
/// annotations anchored to superseded revisions fail with
/// <see cref="ErrorCode.StaleAnnotationAnchor"/>; history is append-only and retrievable.
/// </summary>
public sealed class TranscriptionService(IProjectStore store)
{
    public (NativeProject Project, NativeSurface Surface, TextRevision Revision) AppendLineRevision(
        NativeProject project, EntityId lineId, TextLayer layer, string text, AgentRef author, EntityId? parentRevisionId = null)
    {
        var (foundProject, surface, line) = FindLine(project, lineId);

        var current = CurrentRevision(foundProject, surface, lineId, layer, line);
        if (parentRevisionId is { } requested && (current is null || requested != current.Id))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.RevisionConflict,
                Scope = lineId.ToString(),
                Details = new Dictionary<string, string>
                {
                    ["requestedParent"] = requested.ToString(),
                    ["currentRevision"] = current?.Id.ToString() ?? "none",
                },
                RemedyHint = RemedyHint.RebaseRevision,
                Message = "Write targeted a superseded revision; rebase on the current revision.",
            });

        var revision = new TextRevision
        {
            Id = new EntityId(EntityKind.TranscriptionRevision, Guid.NewGuid().ToString("N")[..12]),
            ScopeId = lineId,
            Layer = layer,
            ParentRevisionId = current?.Id,
            Author = author,
            CreatedAt = DateTimeOffset.UtcNow,
            Text = text,
        };

        surface = surface with
        {
            Revisions = [.. surface.Revisions.Append(revision)],
            Lines = [.. surface.Lines.Select(l => l.Id == lineId && layer == TextLayer.L1Diplomatic
                ? l with { DiplomaticRevisionId = revision.Id }
                : l)],
        };
        foundProject = WithSurface(foundProject, surface);
        foundProject = foundProject with { Version = store.SaveProject(foundProject) };
        return (foundProject, surface, revision);
    }

    /// <summary>
    /// Append a revision with automatic three-way merge. The caller names the revision it
    /// edited (<paramref name="parentRevisionId"/>); if another writer has since appended a
    /// newer revision, non-overlapping edits are merged and overlapping edits fail with a
    /// real conflict. A null parent expects no existing revision of this line and layer.
    /// The store's optimistic version check is retried on a concurrent save.
    /// </summary>
    public (NativeProject Project, NativeSurface Surface, TextRevision Revision, bool Merged)
        AppendLineRevisionMerged(NativeProject project, EntityId lineId, TextLayer layer, string text,
            AgentRef author, EntityId? parentRevisionId)
    {
        const int maxAttempts = 3;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            var stored = store.LoadProject(project.Id) ?? project;
            var (foundProject, surface, line) = FindLine(stored, lineId);
            var current = CurrentRevision(foundProject, surface, lineId, layer, line);
            var effectiveText = text;
            var effectiveParent = current?.Id;
            bool merged = false;

            TextRevision? baseRevision = null;
            if (parentRevisionId is { } requested)
            {
                baseRevision = FindMergeBase(foundProject, surface, current, lineId, layer, requested);
                if (baseRevision is null)
                    throw Conflict(lineId, requested, current?.Id, "The base revision is not in this line's history.");
            }
            else if (current is not null)
            {
                throw Conflict(lineId, null, current.Id,
                    "Another writer created the first revision; reload and choose a reading before saving.");
            }

            if (baseRevision is not null && current is not null && baseRevision.Id != current.Id)
            {
                var result = ThreeWayMerge.Merge(baseRevision.Text, text, current.Text);
                if (!result.Success)
                {
                    var first = result.Conflicts[0];
                    throw new LeviathanException(new LeviathanError
                    {
                        Code = ErrorCode.RevisionConflict,
                        Scope = lineId.ToString(),
                        Details = new Dictionary<string, string>
                        {
                            ["requestedParent"] = baseRevision.Id.ToString(),
                            ["currentRevision"] = current.Id.ToString(),
                            ["conflictStart"] = first.Start.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["conflictEnd"] = first.End.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["localText"] = Clip(first.Local),
                            ["remoteText"] = Clip(first.Remote),
                        },
                        RemedyHint = RemedyHint.RebaseRevision,
                        Message = "Concurrent edits overlap; choose a reading before saving.",
                    });
                }

                effectiveText = result.Text;
                effectiveParent = current.Id;
                merged = result.Text != text;
            }

            var revision = new TextRevision
            {
                Id = new EntityId(EntityKind.TranscriptionRevision, Guid.NewGuid().ToString("N")[..12]),
                ScopeId = lineId,
                Layer = layer,
                ParentRevisionId = effectiveParent,
                Author = author,
                CreatedAt = DateTimeOffset.UtcNow,
                Text = effectiveText,
            };

            surface = surface with
            {
                Revisions = [.. surface.Revisions.Append(revision)],
                Lines = [.. surface.Lines.Select(l => l.Id == lineId && layer == TextLayer.L1Diplomatic
                    ? l with { DiplomaticRevisionId = revision.Id }
                    : l)],
            };
            foundProject = WithSurface(foundProject, surface);
            try
            {
                foundProject = foundProject with { Version = store.SaveProject(foundProject) };
                return (foundProject, surface, revision, merged);
            }
            catch (LeviathanException ex) when (ex.Error.Code == ErrorCode.RevisionConflict && attempt < maxAttempts - 1)
            {
                // Another writer saved between load and save: reload and redo the merge.
            }
        }

        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.RevisionConflict,
            Scope = lineId.ToString(),
            RemedyHint = RemedyHint.RebaseRevision,
            Message = "Could not save after concurrent updates; reload and retry.",
        });
    }

    private static string Clip(string text) => text.Length <= 200 ? text : text[..200];

    private static TextRevision? FindMergeBase(NativeProject project, NativeSurface surface, TextRevision? current,
        EntityId lineId, TextLayer layer, EntityId requested)
    {
        if (current is null || current.ScopeId != lineId || current.Layer != layer)
            return null;
        if (current.Id == requested) return current;

        var revisions = surface.Revisions.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.ToArray());
        var counts = project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Revisions)
            .GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.Count());
        if (counts.TryGetValue(requested, out var requestedCount) && requestedCount > 1)
            throw InvalidTarget(requested, "The requested revision identity is ambiguous; no transcription was saved.");
        var visited = new HashSet<EntityId> { current.Id };
        while (current.ParentRevisionId is { } parent && visited.Add(parent)
            && revisions.TryGetValue(parent, out var matches))
        {
            if (matches.Length != 1 || counts[parent] != 1)
                throw InvalidTarget(parent, "Revision ancestry contains an ambiguous identity; no transcription was saved.");
            var ancestor = matches[0];
            if (ancestor.ScopeId != lineId || ancestor.Layer != layer) break;
            if (ancestor.Id == requested) return ancestor;
            current = ancestor;
        }
        return null;
    }

    private static LeviathanException Conflict(EntityId lineId, EntityId? requested, EntityId? current, string message) =>
        new(new LeviathanError
        {
            Code = ErrorCode.RevisionConflict,
            Scope = lineId.ToString(),
            Details = new Dictionary<string, string>
            {
                ["requestedParent"] = requested?.ToString() ?? "none",
                ["currentRevision"] = current?.ToString() ?? "none",
            },
            RemedyHint = RemedyHint.RebaseRevision,
            Message = message,
        });

    public (NativeSurface Surface, NativeLine Line, TextRevision? Diplomatic, IReadOnlyList<TextRevision> Revisions)
        ReadLine(NativeProject project, EntityId lineId)
    {
        var (_, surface, line) = FindLine(project, lineId);
        var current = CurrentRevision(project, surface, lineId, TextLayer.L1Diplomatic, line);
        var revisions = surface.Revisions.Where(revision => revision.ScopeId == lineId)
            .OrderBy(revision => revision.CreatedAt).ToList();
        return (surface, line, current, revisions);
    }

    internal void RequireCsvDiplomaticSource(
        NativeProject project, EntityId lineId, EntityId? expected, string? suppliedSurface)
    {
        var (_, surface, line) = FindLine(project, lineId);
        var current = CurrentRevision(project, surface, lineId, TextLayer.L1Diplomatic, line);
        if (current?.Id != expected || expected is null && surface.Revisions.Any(revision =>
                revision.ScopeId == lineId && revision.Layer == TextLayer.L1Diplomatic))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.RevisionConflict,
                Scope = lineId.ToString(),
                RemedyHint = RemedyHint.RebaseRevision,
                Message = "The CSV source revision does not match the line's current diplomatic state.",
            });
        if (expected is not null && !string.IsNullOrWhiteSpace(suppliedSurface))
            RequireCsvSurface(surface.Id, suppliedSurface);
    }

    internal static void RequireCsvSurface(NativeProject project, EntityId lineId, string? suppliedSurface)
    {
        if (!string.IsNullOrWhiteSpace(suppliedSurface))
            RequireCsvSurface(FindLine(project, lineId).Surface.Id, suppliedSurface);
    }

    private static void RequireCsvSurface(EntityId actual, string supplied)
    {
        if (!EntityId.TryParse(supplied.Trim(), EntityKind.Surface, out var expected))
            throw new FormatException("invalid surface_id");
        if (actual != expected)
            throw new FormatException("CSV surface_id does not match the line's surface.");
    }

    public IReadOnlyList<TextRevision> RevisionHistory(NativeProject project, EntityId lineId, TextLayer layer)
    {
        var (_, surface, _) = FindLine(project, lineId);
        return surface.Revisions.Where(revision => revision.ScopeId == lineId && revision.Layer == layer)
            .OrderBy(revision => revision.CreatedAt).ToList();
    }

    /// <summary>Every revision of a line across layers, oldest first (audit/display).</summary>
    public IReadOnlyList<TextRevision> AllRevisions(NativeProject project, EntityId lineId)
    {
        var (_, surface, _) = FindLine(project, lineId);
        return [.. surface.Revisions.Where(r => r.ScopeId == lineId).OrderBy(r => r.CreatedAt)];
    }

    /// <summary>Active (non-retracted) annotations of a line's revisions, oldest first.</summary>
    public IReadOnlyList<Annotation> AnnotationsFor(NativeProject project, EntityId lineId)
    {
        var (_, surface, _) = FindLine(project, lineId);
        var revisionIds = surface.Revisions.Where(r => r.ScopeId == lineId).Select(r => r.Id).ToHashSet();
        var retracted = surface.AnnotationRetractions.Select(r => r.AnnotationId).ToHashSet();
        return [.. surface.Annotations.Where(a => revisionIds.Contains(a.AnchoredRevisionId) && !retracted.Contains(a.Id))];
    }

    /// <summary>Retract an annotation (append-only; the annotation record itself is preserved).</summary>
    public (NativeProject Project, NativeSurface Surface, AnnotationRetraction Retraction) RetractAnnotation(
        NativeProject project, EntityId annotationId, string reviewer, string? reason = null)
    {
        if (string.IsNullOrWhiteSpace(reviewer))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotationId.ToString(),
                Message = "A reviewer identity is required.",
            });

        if (project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Annotations)
            .Count(annotation => annotation.Id == annotationId) > 1)
            throw InvalidTarget(annotationId, "The annotation identity is ambiguous; no retraction was recorded.");

        foreach (var obj in project.Objects)
            foreach (var surface in obj.Surfaces)
            {
                var annotation = surface.Annotations.FirstOrDefault(a => a.Id == annotationId);
                if (annotation is null) continue;

                if (surface.AnnotationRetractions.Any(r => r.AnnotationId == annotationId))
                    throw new LeviathanException(new LeviathanError
                    {
                        Code = ErrorCode.StageContractViolation,
                        Scope = annotationId.ToString(),
                        Message = "Annotation is already retracted.",
                    });

                var retraction = new AnnotationRetraction
                {
                    Id = $"ar-{Guid.NewGuid().ToString("N")[..12]}",
                    AnnotationId = annotationId,
                    Reviewer = reviewer,
                    At = DateTimeOffset.UtcNow,
                    Reason = string.IsNullOrWhiteSpace(reason) ? null : reason,
                };
                var updated = surface with { AnnotationRetractions = [.. surface.AnnotationRetractions, retraction] };
                var updatedProject = WithSurface(project, updated);
                updatedProject = updatedProject with { Version = store.SaveProject(updatedProject) };
                return (updatedProject, updated, retraction);
            }

        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = annotationId.ToString(),
            Message = "No such annotation in the project.",
        });
    }

    public (NativeProject Project, NativeSurface Surface, Annotation Annotation) AddAnnotation(
        NativeProject project, EntityId lineId, Annotation annotation)
    {
        var (foundProject, surface, line) = FindLine(project, lineId);

        if (project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Annotations)
            .Any(existing => existing.Id == annotation.Id))
            throw InvalidTarget(annotation.Id, "The annotation identity is already retained; no annotation was added.");

        // Bind empty anchors to the current revision; reject stale anchors loudly.
        var anchor = annotation.AnchoredRevisionId;
        if (anchor == default)
        {
            var current = CurrentRevision(foundProject, surface, lineId, TextLayer.L1Diplomatic, line)
                ?? throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StaleAnnotationAnchor,
                    Scope = lineId.ToString(),
                    Message = "Line has no diplomatic revision to anchor to.",
                });
            annotation = annotation with { AnchoredRevisionId = current.Id };
        }
        else
        {
            var current = CurrentRevision(foundProject, surface, lineId, TextLayer.L1Diplomatic, line);
            if (current is null || anchor != current.Id)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StaleAnnotationAnchor,
                    Scope = annotation.Id.ToString(),
                    Details = new Dictionary<string, string> { ["currentRevision"] = current?.Id.ToString() ?? "none" },
                    RemedyHint = RemedyHint.RebaseRevision,
                    Message = "Annotation is anchored to a superseded revision.",
                });
        }

        // Range and payload validation against the anchored revision (scalar offsets).
        var revision = surface.Revisions.Single(r => r.Id == annotation.AnchoredRevisionId);
        int length = LeviathanText.Core.Unicode.ScalarText.ScalarLength(revision.Text);
        if (annotation.Range.Start < 0 || annotation.Range.End < annotation.Range.Start || annotation.Range.End > length)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Details = new Dictionary<string, string>
                {
                    ["range"] = $"{annotation.Range.Start}..{annotation.Range.End}",
                    ["length"] = length.ToString(),
                },
                Message = "Annotation range falls outside the anchored revision.",
            });

        if (annotation.Kind is not (AnnotationKind.Lost or AnnotationKind.WordBoundary)
            && annotation.Range.IsEmpty)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Message = "Only a lost-text marker or word boundary may have an empty range (a position); other annotations need a span.",
            });

        if (annotation.Kind == AnnotationKind.Lost)
        {
            annotation = annotation.GapExtent is null
                ? annotation with { GapExtent = GapExtent.Unknown }
                : annotation;
            if (annotation.GapExtent == GapExtent.Estimated && annotation.EstimatedScalarCount is null)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StageContractViolation,
                    Scope = annotation.Id.ToString(),
                    Message = "An estimated gap must carry EstimatedScalarCount.",
                });
        }

        if (annotation.Kind == AnnotationKind.AlternativeReading && string.IsNullOrWhiteSpace(annotation.AlternativeText))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Message = "An alternative reading must carry AlternativeText.",
            });

        if (annotation.Kind == AnnotationKind.Abbreviation)
        {
            if (string.IsNullOrWhiteSpace(annotation.ExpansionText))
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StageContractViolation,
                    Scope = annotation.Id.ToString(),
                    Message = "An abbreviation must carry ExpansionText.",
                });
            if (annotation.ExpansionRevisionId is not { } expansionRevisionId || annotation.ExpansionRange is not { } expansionRange)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StageContractViolation,
                    Scope = annotation.Id.ToString(),
                    Message = "An abbreviation must link both ExpansionRevisionId and ExpansionRange.",
                });
            if (project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Revisions)
                .Count(revision => revision.Id == expansionRevisionId) > 1)
                throw InvalidTarget(expansionRevisionId, "The expansion revision identity is ambiguous; no annotation was added.");
            var expansionRevision = surface.Revisions.FirstOrDefault(r =>
                r.Id == expansionRevisionId && r.ScopeId == lineId && r.Layer == TextLayer.L2Editorial);
            if (expansionRevision is null)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.InputMissing,
                    Scope = annotation.Id.ToString(),
                    Message = "The linked expansion revision is not an L2 revision of this line.",
                });
            int expansionLength = LeviathanText.Core.Unicode.ScalarText.ScalarLength(expansionRevision.Text);
            if (expansionRange.Start < 0 || expansionRange.End <= expansionRange.Start || expansionRange.End > expansionLength)
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StageContractViolation,
                    Scope = annotation.Id.ToString(),
                    Message = "The expansion range falls outside the linked L2 revision.",
                });
            var linkedText = LeviathanText.Core.Unicode.ScalarText.Slice(
                expansionRevision.Text, expansionRange.Start, expansionRange.End);
            if (!string.Equals(linkedText, annotation.ExpansionText, StringComparison.Ordinal))
                throw new LeviathanException(new LeviathanError
                {
                    Code = ErrorCode.StageContractViolation,
                    Scope = annotation.Id.ToString(),
                    Message = "ExpansionText does not equal the text at ExpansionRange in the linked L2 revision.",
                });
        }

        if (annotation.SequenceIndex is < 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Message = "SequenceIndex must be non-negative.",
            });
        if (annotation.SequenceIndex is not null && string.IsNullOrWhiteSpace(annotation.SequenceId))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Message = "SequenceIndex requires a SequenceId.",
            });
        if (annotation.SequenceIndex is { } sequenceIndex
            && !string.IsNullOrWhiteSpace(annotation.SequenceId)
            && surface.Annotations.Any(existing =>
                existing.Kind == AnnotationKind.CorrectionSequence
                && existing.SequenceId == annotation.SequenceId
                && existing.SequenceIndex == sequenceIndex
                && existing.OrderBasis is not AnnotationOrderBasis.Inferred))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = annotation.Id.ToString(),
                Message = "An explicit correction-sequence index is already used by another annotation.",
            });
        if (annotation.SequenceIndex is not null && annotation.OrderBasis is null)
            annotation = annotation with { OrderBasis = AnnotationOrderBasis.Explicit };

        surface = surface with { Annotations = [.. surface.Annotations.Append(annotation)] };
        foundProject = WithSurface(foundProject, surface);
        foundProject = foundProject with { Version = store.SaveProject(foundProject) };
        return (foundProject, surface, annotation);
    }

    private static TextRevision? CurrentRevision(NativeProject project, NativeSurface surface,
        EntityId lineId, TextLayer layer, NativeLine line)
    {
        TextRevision? current;
        if (layer == TextLayer.L1Diplomatic)
        {
            if (line.DiplomaticRevisionId is not { } id) return null;
            current = surface.Revisions.FirstOrDefault(revision => revision.Id == id);
            if (current is null)
                throw InvalidTarget(id, "The named diplomatic revision is missing; no transcription was saved.");
        }
        else current = surface.Revisions.Where(revision => revision.ScopeId == lineId && revision.Layer == layer)
            .OrderBy(revision => revision.CreatedAt).LastOrDefault();
        if (current is not null && (current.ScopeId != lineId || current.Layer != layer
            || project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Revisions)
                .Count(revision => revision.Id == current.Id) != 1))
            throw InvalidTarget(current.Id, "The current revision is ambiguous or belongs to another line/layer; no transcription was saved.");
        return current;
    }

    private static (NativeProject Project, NativeSurface Surface, NativeLine Line) FindLine(NativeProject project, EntityId lineId)
    {
        var matches = project.Objects.SelectMany(obj => obj.Surfaces)
            .SelectMany(surface => surface.Lines.Where(line => line.Id == lineId).Select(line => (Surface: surface, Line: line)))
            .Take(2).ToArray();
        if (matches.Length > 1)
            throw InvalidTarget(lineId, "The line identity is ambiguous; no transcription was saved.");
        if (matches.Length == 1)
        {
            RequireUniqueSurface(project, matches[0].Surface.Id);
            return (project, matches[0].Surface, matches[0].Line);
        }

        throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing,
            Scope = lineId.ToString(),
            Message = "No such line in the project.",
        });
    }

    private static void RequireUniqueSurface(NativeProject project, EntityId surfaceId)
    {
        if (project.Objects.SelectMany(obj => obj.Surfaces).Count(surface => surface.Id == surfaceId) != 1)
            throw InvalidTarget(surfaceId, "The surface identity is missing or ambiguous; no native evidence was changed.");
    }

    private static LeviathanException InvalidTarget(EntityId id, string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation, Scope = id.ToString(), Message = message,
        Details = new Dictionary<string, string> { ["reason"] = "ambiguous-transcription-target" },
    });

    private static NativeProject WithSurface(NativeProject project, NativeSurface surface)
    {
        RequireUniqueSurface(project, surface.Id);
        return project with
        {
            Objects = [.. project.Objects.Select(o => o.Surfaces.Any(s => s.Id == surface.Id)
                ? o with { Surfaces = [.. o.Surfaces.Select(s => s.Id == surface.Id ? surface : s)] }
                : o)],
        };
    }
}
