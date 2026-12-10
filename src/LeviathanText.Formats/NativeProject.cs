using System.Text.Json.Serialization;
using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>
/// Native project model — the object/surface/capture/region/line hierarchy of
/// domain-and-pipeline.md §1.1, as persisted by the native JSON format. Fragments are a
/// later addition; surfaces carry their geometry entities directly for now.
/// All ids are minted, stable EntityIds; external identifiers (TM, shelfmark, IIIF
/// canvas) are references, never primary keys.
/// </summary>
public sealed record NativeProject
{
    public required EntityId Id { get; init; }
    public required string Name { get; init; }

    /// <summary>
    /// Store-assigned optimistic-concurrency version. Zero means "not yet persisted"; stores
    /// use it to reject a save that would overwrite a newer document.
    /// </summary>
    public long Version { get; init; }

    public required IReadOnlyList<NativeObject> Objects { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeGntReference? GntReference { get; init; }
}

public sealed record NativeGntReference(string Name, string Tsv, string Sha256, int VerseCount);

public sealed record NativeObject
{
    public required EntityId Id { get; init; }

    /// <summary>External references: "TM:123", "inventory:4321", "shelfmark:…".</summary>
    public IReadOnlyDictionary<string, string> ExternalRefs { get; init; } =
        new Dictionary<string, string>();

    /// <summary>Material track of the witness, when known; unknown permitted.</summary>
    public MaterialTrack? Track { get; init; }

    /// <summary>Language period / witness dating / material as free metadata; unknown permitted.</summary>
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Original source documents retained without reinterpretation (bounded size). Importers
    /// attach the exact markup they could not represent so nothing is silently flattened.
    /// </summary>
    public IReadOnlyList<NativeAttachment> Attachments { get; init; } = [];

    /// <summary>
    /// Physical fragment/side groupings. A fragment references surfaces on this object and
    /// carries source identifiers separately from object/surface ids. Optional until source
    /// evidence establishes fragment boundaries.
    /// </summary>
    public IReadOnlyList<NativeFragment> Fragments { get; init; } = [];

    public required IReadOnlyList<NativeSurface> Surfaces { get; init; }

    /// <summary>Optional collection display order. Surfaces retain their source order.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EntityId>? PagePresentationOrder { get; init; }
}

/// <summary>A physical fragment grouping one or more surfaces of the same object.</summary>
public sealed record NativeFragment
{
    public required EntityId Id { get; init; }
    public IReadOnlyDictionary<string, string> ExternalRefs { get; init; } =
        new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Metadata { get; init; } =
        new Dictionary<string, string>();
    public required IReadOnlyList<EntityId> SurfaceIds { get; init; }
}

/// <summary>A bounded, checksummed original document retained beside the native model.</summary>
public sealed record NativeAttachment
{
    /// <summary>Document-scoped id (not an EntityId: attachments are not addressable domain entities).</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string MediaType { get; init; }
    public required string Sha256 { get; init; }

    /// <summary>Exact original content, retained only when within the importer's byte cap.</summary>
    public required string Content { get; init; }

    /// <summary>What the attachment is, e.g. "original-tei-markup".</summary>
    public string? Role { get; init; }
}

public sealed record NativeSurface
{
    public required EntityId Id { get; init; }

    /// <summary>codex-page | papyrus-side | inscription-face | other:…</summary>
    public required string Kind { get; init; }

    /// <summary>External source identifiers (e.g. "tei:surfaceId", "iiif:canvas:&lt;captureId&gt;").</summary>
    public IReadOnlyDictionary<string, string> ExternalRefs { get; init; } =
        new Dictionary<string, string>();

    public required IReadOnlyList<NativeCapture> Captures { get; init; }
    public required IReadOnlyList<NativeRegion> Regions { get; init; }
    public required IReadOnlyList<NativeLine> Lines { get; init; }

    /// <summary>All revisions across layers, keyed by scope (surface- or line-level).</summary>
    public IReadOnlyList<TextRevision> Revisions { get; init; } = [];

    /// <summary>Scholarly annotations anchored to revisions (L3).</summary>
    public IReadOnlyList<Annotation> Annotations { get; init; } = [];

    /// <summary>
    /// Append-only audit of geometry/order edits (manual corrections). Text revisions do not
    /// cover geometry; this list does, without changing entity identity. Bounded snapshots
    /// (before/after as compact JSON) are for recovery and review, not for replay.
    /// </summary>
    public IReadOnlyList<GeometryEdit> GeometryEdits { get; init; } = [];

    /// <summary>
    /// Append-only review decisions (double review / adjudication ledger). Anchored to the
    /// exact text revision that was reviewed, never to "the line" in the abstract.
    /// </summary>
    public IReadOnlyList<ReviewDecision> ReviewDecisions { get; init; } = [];

    /// <summary>
    /// Append-only retractions of annotations. The original annotation stays in the ledger;
    /// active views exclude retracted ids. Retraction is not deletion of evidence.
    /// </summary>
    public IReadOnlyList<AnnotationRetraction> AnnotationRetractions { get; init; } = [];
}

public sealed record AnnotationRetraction
{
    /// <summary>Surface-scoped audit id (not an EntityId).</summary>
    public required string Id { get; init; }
    public required EntityId AnnotationId { get; init; }
    public required string Reviewer { get; init; }
    public required DateTimeOffset At { get; init; }
    public string? Reason { get; init; }
}

public enum ReviewOutcome
{
    Accept,
    Correct,
    Dispute,
}

public sealed record ReviewDecision
{
    /// <summary>Surface-scoped audit id (not an EntityId).</summary>
    public required string Id { get; init; }
    public required EntityId LineId { get; init; }
    public required EntityId RevisionId { get; init; }
    public required string Reviewer { get; init; }
    public required ReviewOutcome Outcome { get; init; }
    public required DateTimeOffset At { get; init; }
    public string? Note { get; init; }
    public EntityId? CorrectedRevisionId { get; init; }
}

public enum GeometryEditKind
{
    LineGeometry,
    LineAdded,
    LineDeleted,
    RegionOrder,
    LineOrder,
    LineSplit,
    LineMerged,
    LineOrientation,
    RegionOrientation,
    RegionOutline,
}

public sealed record GeometryEdit
{
    /// <summary>Surface-scoped audit id (not an EntityId).</summary>
    public required string Id { get; init; }
    public required GeometryEditKind Kind { get; init; }
    public required DateTimeOffset At { get; init; }
    public required string Author { get; init; }
    public EntityId? LineId { get; init; }
    public EntityId? RegionId { get; init; }
    public string? Before { get; init; }
    public string? After { get; init; }
    public string? Note { get; init; }
}

public sealed record NativeCapture
{
    public required EntityId Id { get; init; }

    /// <summary>The frame this capture defines: geometry referencing this capture is expressed against it.</summary>
    public required CoordinateFrame Frame { get; init; }

    /// <summary>Path or URI of the original image; original captures are immutable.</summary>
    public required string ImageLocation { get; init; }

    public int? WidthPx { get; init; }
    public int? HeightPx { get; init; }

    /// <summary>Rights evidence reference into the corpus manifest, when the image is from an external source.</summary>
    public string? RightsEvidenceRef { get; init; }
}

/// <summary>
/// Logical text direction for a region or line. Vertical directions describe the flow of
/// characters, not a claim that recognition supports vertical scripts. A null direction
/// means "not declared"; consumers must not infer RTL or vertical from language alone.
/// </summary>
public enum TextDirection
{
    Ltr,
    Rtl,
    VerticalTopToBottom,
    VerticalBottomToTop,
}

public sealed record NativeRegion
{
    public required EntityId Id { get; init; }
    [JsonConverter(typeof(UnplacedEntityReferenceJsonConverter))]
    public required EntityId FrameRef { get; init; }

    /// <summary>Polygon points in the frame's pixel coordinates; empty polygon = geometry absent (explicit).</summary>
    public IReadOnlyList<PointD> Polygon { get; init; } = [];

    public LayoutSource? LayoutSource { get; init; }
    public int? ReadingOrderIndex { get; init; }

    /// <summary>Declared logical direction (null = inherit/undeclared, never guessed).</summary>
    public TextDirection? Direction { get; init; }

    /// <summary>Optional script code (ISO 15924 such as "Grek"; free text in this bounded profile).</summary>
    public string? Script { get; init; }

    /// <summary>Inherited/effective language tags (BCP-47 or source codes).</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>Source metadata tags such as type/heading; values are source labels.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Tags { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Optional dataset split label carried by the source document.</summary>
    public string? Split { get; init; }
}

public sealed record NativeLine
{
    public required EntityId Id { get; init; }
    [JsonConverter(typeof(UnplacedEntityReferenceJsonConverter))]
    public required EntityId RegionId { get; init; }
    [JsonConverter(typeof(UnplacedEntityReferenceJsonConverter))]
    public required EntityId FrameRef { get; init; }

    /// <summary>Baseline points (may be empty when geometry is absent/unavailable).</summary>
    public IReadOnlyList<PointD> Baseline { get; init; } = [];

    /// <summary>Source line number when the imported witness declares one (not a reading-order index).</summary>
    public int? LineNumber { get; init; }

    /// <summary>Current L1 diplomatic revision for this line, when transcribed.</summary>
    public EntityId? DiplomaticRevisionId { get; init; }

    /// <summary>The TextLine's own Coords polygon (pixel frame); empty when not supplied.</summary>
    public IReadOnlyList<PointD> Polygon { get; init; } = [];

    /// <summary>Declared line direction; null inherits/leaves direction undeclared.</summary>
    public TextDirection? Direction { get; init; }

    /// <summary>Optional line-level script code (ISO 15924 such as "Grek").</summary>
    public string? Script { get; init; }

    /// <summary>Inherited/effective language tags (BCP-47 or source codes).</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>Source metadata tags such as type/heading; values are source labels.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Tags { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Optional dataset split label carried by the source document.</summary>
    public string? Split { get; init; }
}

public readonly record struct PointD(double X, double Y);
