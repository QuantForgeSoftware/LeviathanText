using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Bulk text import from a CSV produced outside the workspace (review spreadsheet, adjudication
/// sheet, aligned edition). Every row becomes a normal revision through the transcription
/// service, so conflicts, provenance and layer separation still apply. Unknown line ids or
/// empty text are reported and skipped; nothing is silently dropped.
/// </summary>
public static class LineTextImport
{
    public sealed record RowResult(string LineId, bool Applied, string? Reason);

    public sealed record Result(
        int Applied,
        int Skipped,
        IReadOnlyList<RowResult> Rows,
        NativeProject Project)
    {
        public int? StoppedAtRow { get; init; }
        public int Unattempted { get; init; }
    }

    /// <summary>CSV must have a header with at least line_id and text (order free).</summary>
    public static Result Import(
        NativeProject project, string csv, TextLayer layer, string author,
        TranscriptionService transcription, IProjectStore store) =>
        Import(project, csv, layer, author, transcription, store, stopOnWriteDenied: null);

    /// <summary>Optionally stop on a known pre-commit authorization denial.</summary>
    public static Result Import(
        NativeProject project,
        string csv,
        TextLayer layer,
        string author,
        TranscriptionService transcription,
        IProjectStore store,
        Predicate<Exception>? stopOnWriteDenied)
    {
        var rows = ParseCsv(csv);
        if (rows.Count == 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "csv",
                Message = "CSV is empty.",
            });

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int idColumn = header.IndexOf("line_id");
        int textColumn = header.IndexOf("text");
        int revisionColumn = header.IndexOf("revision_id");
        int surfaceColumn = header.IndexOf("surface_id");
        if (idColumn < 0 || textColumn < 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "csv",
                Message = "CSV header must contain line_id and text.",
            });
        RequireUniqueEvidenceColumn(header, "revision_id", revisionColumn);
        if (revisionColumn >= 0)
            RequireUniqueEvidenceColumn(header, "surface_id", surfaceColumn);

        int applied = 0, skipped = 0;
        var results = new List<RowResult>();
        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (row.Count <= Math.Max(idColumn, textColumn))
            {
                results.Add(new RowResult("", false, "row has too few columns"));
                skipped++;
                continue;
            }

            var lineText = row[idColumn].Trim();
            var text = row[textColumn];
            if (string.IsNullOrWhiteSpace(lineText) || string.IsNullOrWhiteSpace(text))
            {
                results.Add(new RowResult(lineText, false, "line_id or text is empty"));
                skipped++;
                continue;
            }

            EntityId lineId;
            try { lineId = EntityId.Parse(lineText, EntityKind.Line); }
            catch (Exception)
            {
                results.Add(new RowResult(lineText, false, "malformed line id"));
                skipped++;
                continue;
            }

            try
            {
                if (revisionColumn >= 0)
                {
                    if (row.Count <= revisionColumn) throw new FormatException("missing revision_id field");
                    var sourceText = row[revisionColumn].Trim();
                    EntityId? sourceRevisionId = null;
                    if (sourceText.Length != 0)
                    {
                        if (!EntityId.TryParse(sourceText, EntityKind.TranscriptionRevision, out var parsed))
                            throw new FormatException("invalid revision_id");
                        sourceRevisionId = parsed;
                    }
                    var suppliedSurface = surfaceColumn >= 0 && surfaceColumn < row.Count ? row[surfaceColumn] : null;
                    transcription.RequireCsvDiplomaticSource(project, lineId, sourceRevisionId, suppliedSurface);
                }

                var line = project.Objects.SelectMany(o => o.Surfaces).SelectMany(s => s.Lines)
                    .FirstOrDefault(l => l.Id == lineId);
                if (line is null)
                {
                    results.Add(new RowResult(lineText, false, "line not found"));
                    skipped++;
                    continue;
                }

                // A source L1 precondition does not supply a parent for another layer.
                var parent = layer == TextLayer.L1Diplomatic ? line.DiplomaticRevisionId : null;
                var (updated, _, revision) = transcription.AppendLineRevision(project, lineId, layer, text,
                    new AgentRef { Id = author, IsModel = false }, parent);
                project = updated;
                applied++;
                results.Add(new RowResult(lineText, true, revision.Id.ToString()));
            }
            catch (Exception ex) when (stopOnWriteDenied?.Invoke(ex) == true)
            {
                return new Result(applied, skipped, results, project)
                {
                    StoppedAtRow = i + 1,
                    Unattempted = rows.Skip(i + 1).Count(remaining => !remaining.All(string.IsNullOrWhiteSpace)),
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                results.Add(new RowResult(lineText, false, ex.Message));
                skipped++;
            }
        }

        return new Result(applied, skipped, results, store.LoadProject(project.Id) ?? project);
    }

    internal static void RequireUniqueEvidenceColumn(
        List<string> header, string name, int column, string scope = "csv", string? message = null)
    {
        if (column >= 0 && header.LastIndexOf(name) != column)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = scope,
                Message = message ?? $"CSV header contains duplicate {name} columns.",
            });
    }

    /// <summary>Minimal RFC-4180 CSV parser (quoted fields may contain commas/quotes/newlines).</summary>
    public static List<List<string>> ParseCsv(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false, closedQuote = false;

        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"') { field.Append('"'); i++; }
                    else { inQuotes = false; closedQuote = true; }
                }
                else field.Append(c);
                continue;
            }

            if (closedQuote && c is not (',' or '\r' or '\n'))
                throw QuoteError("CSV contains text after the closing quote of a field.");
            switch (c)
            {
                case '"':
                    if (field.Length > 0)
                        throw QuoteError("CSV contains a quote inside an unquoted field.");
                    inQuotes = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    closedQuote = false;
                    break;
                case '\r':
                    if (closedQuote && i + 1 < csv.Length && csv[i + 1] != '\n')
                        throw QuoteError("CSV contains text after the closing quote of a field.");
                    break;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    closedQuote = false;
                    rows.Add(row);
                    row = [];
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }
        if (inQuotes) throw QuoteError("CSV ends inside a quoted field.");
        if (field.Length > 0 || row.Count > 0 || closedQuote)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    private static LeviathanException QuoteError(string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation,
        Scope = "csv",
        Message = message,
    });
}
