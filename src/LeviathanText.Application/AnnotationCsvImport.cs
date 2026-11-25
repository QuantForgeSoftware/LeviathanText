using System.Globalization;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Bulk annotation import from the CSV produced by AnnotationCsv (or an external sheet).
/// Rows go through <see cref="TranscriptionService.AddAnnotation"/>, so range checks, layer
/// anchoring, gap-extent and alternative-reading rules still apply. Invalid rows are reported
/// and skipped; the annotation ledger remains append-only.
/// </summary>
public static class AnnotationCsvImport
{
    public sealed record RowResult(string LineId, string Kind, bool Applied, string? Reason);

    public sealed record Result(int Applied, int Skipped, IReadOnlyList<RowResult> Rows, NativeProject Project);

    public static Result Import(
        NativeProject project, string csv, TranscriptionService transcription, IProjectStore store)
    {
        var rows = LineTextImport.ParseCsv(csv);
        if (rows.Count == 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "csv",
                Message = "CSV is empty.",
            });

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Column(string name) => header.IndexOf(name);
        int lineColumn = Column("line_id"), kindColumn = Column("kind");
        int startColumn = Column("start"), endColumn = Column("end");
        int anchorColumn = Column("anchored_revision"), retractedColumn = Column("retracted");
        int surfaceColumn = Column("surface_id");
        int estimatedCountColumn = Column("estimated_scalar_count"), sequenceIndexColumn = Column("sequence_index");
        if (lineColumn < 0 || kindColumn < 0 || startColumn < 0 || endColumn < 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "csv",
                Message = "CSV header must contain line_id, kind, start and end.",
            });
        LineTextImport.RequireUniqueEvidenceColumn(header, "anchored_revision", anchorColumn);
        LineTextImport.RequireUniqueEvidenceColumn(header, "retracted", retractedColumn);
        if (anchorColumn >= 0)
            LineTextImport.RequireUniqueEvidenceColumn(header, "surface_id", surfaceColumn);

        string? Cell(List<string> row, int column) =>
            column >= 0 && column < row.Count ? row[column] : null;

        int applied = 0, skipped = 0;
        var results = new List<RowResult>();
        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            var lineText = Cell(row, lineColumn)?.Trim() ?? "";
            var kindText = Cell(row, kindColumn)?.Trim() ?? "";
            try
            {
                if (!EntityId.TryParse(lineText, EntityKind.Line, out var lineId))
                    throw new FormatException("malformed line id");
                if (!TryParseDefined(kindText, out AnnotationKind kind))
                    throw new FormatException("unknown annotation kind");
                if (!int.TryParse(Cell(row, startColumn), out var start)
                    || !int.TryParse(Cell(row, endColumn), out var end))
                    throw new FormatException("start/end must be integers");

                if (retractedColumn >= 0)
                {
                    if (!bool.TryParse(Cell(row, retractedColumn), out var retracted))
                        throw new FormatException("invalid annotation retracted flag");
                    if (retracted) throw new FormatException("annotation row is retracted");
                }
                EntityId anchor = default;
                if (anchorColumn >= 0
                    && !EntityId.TryParse(Cell(row, anchorColumn)?.Trim(), EntityKind.TranscriptionRevision, out anchor))
                    throw new FormatException("invalid anchored revision");
                if (anchorColumn >= 0)
                    TranscriptionService.RequireCsvSurface(project, lineId, Cell(row, surfaceColumn));

                var gap = ParseOptionalEnum<GapExtent>(Cell(row, Column("gap_extent")), "unknown annotation gap extent");
                var orderBasis = ParseOptionalEnum<AnnotationOrderBasis>(Cell(row, Column("order_basis")),
                    "unknown annotation order basis");
                var estimatedCell = Cell(row, estimatedCountColumn);
                int? estimatedCount = null;
                if (!string.IsNullOrWhiteSpace(estimatedCell))
                {
                    if (!int.TryParse(estimatedCell, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
                        throw new FormatException("invalid estimated scalar count");
                    estimatedCount = count;
                }
                var indexCell = Cell(row, sequenceIndexColumn);
                int? sequenceIndex = null;
                if (!string.IsNullOrWhiteSpace(indexCell))
                {
                    if (!int.TryParse(indexCell, out var index))
                        throw new FormatException("invalid annotation sequence index");
                    sequenceIndex = index;
                }

                var annotation = new Annotation
                {
                    Id = new EntityId(EntityKind.Annotation, Guid.NewGuid().ToString("N")[..12]),
                    Kind = kind,
                    AnchoredRevisionId = anchor,
                    Range = new ScalarRange(start, end),
                    GapExtent = gap,
                    EstimatedScalarCount = estimatedCount,
                    AlternativeText = NullIfEmpty(Cell(row, Column("alternative_text"))),
                    HandLabel = NullIfEmpty(Cell(row, Column("hand_label"))),
                    Description = NullIfEmpty(Cell(row, Column("description"))),
                    ExpansionText = NullIfEmpty(Cell(row, Column("expansion_text"))),
                    ExpansionRevisionId = ParseRevision(Cell(row, Column("expansion_revision"))),
                    ExpansionRange = ParseRange(Cell(row, Column("expansion_start")), Cell(row, Column("expansion_end"))),
                    SequenceId = NullIfEmpty(Cell(row, Column("sequence_id"))),
                    SequenceIndex = sequenceIndex,
                    OrderBasis = orderBasis,
                };

                var (updated, _, _) = transcription.AddAnnotation(project, lineId, annotation);
                project = updated;
                applied++;
                results.Add(new RowResult(lineText, kindText, true, null));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                skipped++;
                results.Add(new RowResult(lineText, kindText, false, ex.Message));
            }
        }

        return new Result(applied, skipped, results, store.LoadProject(project.Id) ?? project);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool TryParseDefined<T>(string value, out T parsed) where T : struct, Enum =>
        Enum.TryParse(value, ignoreCase: true, out parsed) && !value.Contains(',') && Enum.IsDefined(parsed);

    private static T? ParseOptionalEnum<T>(string? value, string reason) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return TryParseDefined<T>(value, out var parsed) ? parsed : throw new FormatException(reason);
    }

    private static EntityId? ParseRevision(string? value) =>
        EntityId.TryParse(value, EntityKind.TranscriptionRevision, out var id) ? id : null;

    private static ScalarRange? ParseRange(string? start, string? end) =>
        int.TryParse(start, out var from) && int.TryParse(end, out var to) ? new ScalarRange(from, to) : null;
}
