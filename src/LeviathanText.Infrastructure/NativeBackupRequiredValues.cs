using LeviathanText.Contracts;
using LeviathanText.Formats;
using ScalarText = LeviathanText.Core.Unicode.ScalarText;

namespace LeviathanText.Infrastructure;

/// <summary>
/// Read-only restore admission for declared required values, reference kinds and confidence spans.
/// Container checks run first. This deliberately does not resolve links, require
/// unique legacy identities, reinterpret metadata, or change forensic JSON loading.
/// </summary>
internal static class NativeBackupRequiredValues
{
    public static void Verify(NativeProject project)
    {
        Require(project.Name);
        foreach (var obj in project.Objects)
        {
            RequireId(obj.Id, EntityKind.PhysicalObject);
            if (obj.Track is { } track && !Enum.IsDefined(track))
                throw new InvalidDataException($"Backup object {obj.Id} has an undefined material track.");
            foreach (var attachment in obj.Attachments)
            {
                Require(attachment.Id); Require(attachment.Name); Require(attachment.MediaType);
                Require(attachment.Sha256); Require(attachment.Content);
            }
            foreach (var fragment in obj.Fragments)
            {
                RequireId(fragment.Id, EntityKind.Fragment);
                foreach (var surfaceId in fragment.SurfaceIds) RequireId(surfaceId, EntityKind.Surface);
            }
            foreach (var surface in obj.Surfaces)
            {
                RequireId(surface.Id, EntityKind.Surface); Require(surface.Kind);
                foreach (var capture in surface.Captures)
                {
                    RequireId(capture.Id, EntityKind.Capture); Require(capture.ImageLocation);
                    Require(capture.Frame); Require(capture.Frame.ImageChecksum);
                    RequireId(capture.Frame.ImageRef, EntityKind.Capture, EntityKind.Derivative);
                    Require(capture.Frame.ImageChecksum.Algorithm); Require(capture.Frame.ImageChecksum.Digest);
                    if (capture.WidthPx is < 0 || capture.HeightPx is < 0)
                        throw new InvalidDataException($"Backup capture {capture.Id} has a negative pixel dimension.");
                }
                foreach (var region in surface.Regions)
                {
                    RequireId(region.Id, EntityKind.Region);
                    if (region.ReadingOrderIndex is < 0)
                        throw new InvalidDataException($"Backup region {region.Id} has a negative reading-order index.");
                    if (region.LayoutSource is { } layoutSource && !Enum.IsDefined(layoutSource))
                        throw new InvalidDataException($"Backup region {region.Id} has an undefined layout source.");
                    RequirePlacedFrame(region.FrameRef);
                }
                foreach (var line in surface.Lines)
                {
                    RequireId(line.Id, EntityKind.Line);
                    if (line.RegionId != default) RequireId(line.RegionId, EntityKind.Region);
                    RequirePlacedFrame(line.FrameRef);
                    RequireOptionalId(line.DiplomaticRevisionId, EntityKind.TranscriptionRevision);
                }
                foreach (var revision in surface.Revisions)
                {
                    RequireDefined(revision.Layer);
                    RequireId(revision.Id, EntityKind.TranscriptionRevision);
                    RequireId(revision.ScopeId, EntityKind.Line, EntityKind.Surface);
                    RequireOptionalId(revision.ParentRevisionId, EntityKind.TranscriptionRevision);
                    Require(revision.Text); Require(revision.Author); Require(revision.Author.Id);
                    RequireConfidenceScale(revision.Confidence);
                    if (revision.GraphemeConfidences.Count > 0)
                    {
                        var length = ScalarText.ScalarLength(revision.Text);
                        foreach (var confidence in revision.GraphemeConfidences)
                        {
                            RequireConfidenceScale(confidence.Confidence);
                            if (confidence.Range.End > length)
                                throw new InvalidDataException($"Backup confidence range for {revision.Id} extends outside its revision text.");
                        }
                    }
                }
                foreach (var annotation in surface.Annotations)
                {
                    RequireDefined(annotation.Kind);
                    RequireId(annotation.Id, EntityKind.Annotation);
                    RequireId(annotation.AnchoredRevisionId, EntityKind.TranscriptionRevision);
                    RequireOptionalId(annotation.ExpansionRevisionId, EntityKind.TranscriptionRevision);
                    if (annotation.GapExtent is { } gapExtent && !Enum.IsDefined(gapExtent))
                        throw new InvalidDataException($"Backup annotation {annotation.Id} has an undefined gap extent.");
                    if (annotation.OrderBasis is { } orderBasis && !Enum.IsDefined(orderBasis))
                        throw new InvalidDataException($"Backup annotation {annotation.Id} has an undefined order basis.");
                    if (annotation.Kind == AnnotationKind.Lost && annotation.GapExtent == GapExtent.Estimated
                        && annotation.EstimatedScalarCount is null)
                        throw new InvalidDataException("Backup estimated lost annotation is missing its estimated scalar count.");
                    if (annotation.Kind == AnnotationKind.AlternativeReading && annotation.AlternativeText is null)
                        throw new InvalidDataException("Backup alternative-reading annotation is missing its alternative text.");
                    if (annotation.SequenceIndex < 0)
                        throw new InvalidDataException("Backup correction-sequence annotation has a negative sequence index.");
                    if (annotation.SequenceIndex is not null && annotation.SequenceId is null)
                        throw new InvalidDataException("Backup correction-sequence annotation has an index without a sequence group.");
                    if (annotation.Author is { } author) Require(author.Id);
                }
                foreach (var edit in surface.GeometryEdits)
                {
                    RequireDefined(edit.Kind);
                    Require(edit.Id); Require(edit.Author);
                    RequireOptionalId(edit.LineId, EntityKind.Line); RequireOptionalId(edit.RegionId, EntityKind.Region);
                }
                foreach (var decision in surface.ReviewDecisions)
                {
                    RequireDefined(decision.Outcome);
                    Require(decision.Id); Require(decision.Reviewer);
                    RequireId(decision.LineId, EntityKind.Line); RequireId(decision.RevisionId, EntityKind.TranscriptionRevision);
                    if (decision.Outcome == ReviewOutcome.Correct && decision.CorrectedRevisionId is null)
                        throw new InvalidDataException("Backup correction review decision is missing its corrected revision.");
                    RequireOptionalId(decision.CorrectedRevisionId, EntityKind.TranscriptionRevision);
                }
                foreach (var retraction in surface.AnnotationRetractions)
                {
                    Require(retraction.Id); Require(retraction.Reviewer); RequireId(retraction.AnnotationId, EntityKind.Annotation);
                }
            }
        }
    }

    // Non-Flags enum names can be combined by the JSON converter into undefined
    // underlying values. Admission checks only these declared required core fields.
    static void RequireDefined<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new InvalidDataException("Backup native project contains an undefined required enum value.");
    }

    static void RequireConfidenceScale(Confidence confidence)
    {
        if (!confidence.IsNone && !Enum.IsDefined(confidence.Scale))
            throw new InvalidDataException("Backup native project contains an undefined confidence scale.");
    }

    // Empty strings and unknown/unavailable checksum formats remain source evidence.
    // This gate rejects explicit nulls, not a new naming, checksum or metadata policy.
    static void Require(object? value)
    {
        if (value is null) throw new InvalidDataException("Backup native project contains a null required value.");
    }

    static void RequireId(EntityId id, EntityKind kind, EntityKind? alternate = null)
    {
        if (id == default || id.Kind != kind && id.Kind != alternate)
            throw new InvalidDataException("Backup native project identity or reference has the wrong kind.");
    }

    static void RequireOptionalId(EntityId? id, EntityKind kind)
    {
        if (id is { } present) RequireId(present, kind);
    }

    static void RequirePlacedFrame(EntityId id)
    {
        // JSON null and the supported legacy unplaced sentinel remain absent.
        if (id != default) RequireId(id, EntityKind.Capture, EntityKind.Derivative);
    }
}
