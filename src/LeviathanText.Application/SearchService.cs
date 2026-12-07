using System.Globalization;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Core.Unicode;
using LeviathanText.Formats;
using ScalarText = LeviathanText.Core.Unicode.ScalarText;

namespace LeviathanText.Application;

/// <summary>
/// Text search across a project's revisions or the declared current diplomatic readings. Two modes:
/// <list type="bullet">
/// <item><c>literal</c> — ordinal substring on the stored text (marks are significant);</item>
/// <item><c>base</c> — comparison after canonical decomposition, removing combining marks
/// and applying simple invariant case mapping (nothing is stored or exported folded).</item>
/// </list>
/// Hits report the revision/layer and a scalar range in the <b>stored</b> text.
/// </summary>
public static class SearchService
{
    public const int MaxHits = 200;
    public const string AllRevisionsScope = "all-revisions";
    public const string CurrentDiplomaticScope = "current-diplomatic";

    public sealed record Hit(
        EntityId SurfaceId,
        EntityId LineId,
        EntityId RevisionId,
        TextLayer Layer,
        string Author,
        string Snippet,
        ScalarRange Match,
        int ScalarLength);

    public sealed record Result(string Query, string Mode, int TotalHits, bool Truncated, IReadOnlyList<Hit> Hits);

    public sealed record WorkspaceHit(EntityId ProjectId, string ProjectName, Hit Hit);

    public sealed record WorkspaceResult(string Query, string Mode, long TotalHits, bool Truncated,
        IReadOnlyList<WorkspaceHit> Hits);

    public static Result Search(NativeProject project, string query, string mode = "literal") =>
        Search(project, query, mode, AllRevisionsScope);

    public static Result Search(NativeProject project, string query, string mode, string scope)
    {
        ArgumentNullException.ThrowIfNull(project);
        bool baseMode = ValidateQueryMode(query, mode);
        bool currentDiplomatic = string.Equals(scope, CurrentDiplomaticScope, StringComparison.OrdinalIgnoreCase);
        if (!currentDiplomatic && !string.Equals(scope, AllRevisionsScope, StringComparison.OrdinalIgnoreCase))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "search",
                Message = "Search scope must be 'all-revisions' or 'current-diplomatic'.",
            });

        string matchQuery = PrepareQuery(query, baseMode);
        var hits = new List<Hit>();
        int total = 0;
        foreach (var (surfaceId, revision, range) in FindMatches(project, matchQuery, baseMode, currentDiplomatic))
        {
            total++;
            if (hits.Count < MaxHits) hits.Add(CreateHit(surfaceId, revision, range));
        }
        return new Result(query, baseMode ? "base" : "literal", total, total > hits.Count, hits);
    }

    /// <summary>Search current diplomatic heads in the caller's readable projects with one global result limit.</summary>
    public static WorkspaceResult SearchWorkspace(IEnumerable<NativeProject> readableProjects, string query,
        string mode = "literal", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(readableProjects);
        bool baseMode = ValidateQueryMode(query, mode);
        string matchQuery = PrepareQuery(query, baseMode);
        var hits = new List<WorkspaceHit>();
        long total = 0;
        foreach (var project in readableProjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (surfaceId, revision, range) in FindMatches(project, matchQuery, baseMode,
                         currentDiplomatic: true, cancellationToken: cancellationToken))
            {
                total++;
                if (hits.Count < MaxHits)
                    hits.Add(new WorkspaceHit(project.Id, project.Name, CreateHit(surfaceId, revision, range)));
            }
        }
        return new WorkspaceResult(query, baseMode ? "base" : "literal", total, total > hits.Count, hits);
    }

    private static IEnumerable<(EntityId SurfaceId, TextRevision Revision, ScalarRange Range)> FindMatches(
        NativeProject project, string matchQuery, bool baseMode, bool currentDiplomatic,
        CancellationToken cancellationToken = default)
    {
        var surfaces = project.Objects.SelectMany(o => o.Surfaces);
        var revisions = currentDiplomatic
            ? CurrentDiplomaticReadings(surfaces)
            : surfaces.SelectMany(surface => surface.Revisions.OrderBy(r => r.CreatedAt)
                .Select(revision => (surface.Id, Revision: revision)));
        foreach (var (surfaceId, revision) in revisions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var match = baseMode
                ? FindBaseMatch(revision.Text, matchQuery)
                : FindLiteralMatch(revision.Text, matchQuery);
            if (match is { } range) yield return (surfaceId, revision, range);
        }
    }

    private static Hit CreateHit(EntityId surfaceId, TextRevision revision, ScalarRange range) => new(
        surfaceId, revision.ScopeId, revision.Id, revision.Layer, revision.Author.Id, Snippet(revision.Text, range.Start),
        range, ScalarText.ScalarLength(revision.Text));

    private static bool ValidateQueryMode(string query, string mode)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = "search",
                Message = "Search query is empty.",
            });

        bool baseMode = mode.Equals("base", StringComparison.OrdinalIgnoreCase);
        if (!baseMode && !mode.Equals("literal", StringComparison.OrdinalIgnoreCase))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = mode,
                Message = "Search mode must be 'literal' or 'base'.",
            });
        return baseMode;
    }

    private static string PrepareQuery(string query, bool baseMode)
    {
        if (!baseMode) return query;
        var folded = Fold(query);
        if (string.IsNullOrWhiteSpace(folded))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = "search",
                Message = "Base search needs a character other than whitespace or combining marks.",
            });
        return folded;
    }

    private static IEnumerable<(EntityId SurfaceId, TextRevision Revision)> CurrentDiplomaticReadings(
        IEnumerable<NativeSurface> surfaces)
    {
        var pages = surfaces.ToArray();
        var lines = pages.SelectMany(page => page.Lines).ToLookup(line => line.Id);
        var heads = lines.SelectMany(group => group)
            .Where(line => line.DiplomaticRevisionId.HasValue)
            .Select(line => line.DiplomaticRevisionId.GetValueOrDefault())
            .ToHashSet();
        if (heads.Count == 0) yield break;
        var revisionOwners = pages.SelectMany(page => page.Revisions)
            .Where(revision => heads.Contains(revision.Id)).ToLookup(revision => revision.Id);

        foreach (var page in pages)
        {
            var revisionsOnPage = page.Revisions.Where(revision => heads.Contains(revision.Id))
                .ToLookup(revision => revision.Id);
            var readings = page.Lines
                .Where(line => line.DiplomaticRevisionId is { } head
                    && lines[line.Id].Count() == 1 && revisionOwners[head].Count() == 1)
                .Select(line => NativeDiplomaticRevision.Resolve(line, revisionsOnPage))
                .OfType<TextRevision>().OrderBy(revision => revision.CreatedAt);
            foreach (var revision in readings)
                yield return (page.Id, revision);
        }
    }

    private static ScalarRange? FindLiteralMatch(string text, string query)
    {
        int index = text.IndexOf(query, StringComparison.Ordinal);
        if (index < 0) return null;
        int start = ScalarText.ScalarLength(text.AsSpan(0, index));
        return new ScalarRange(start, start + ScalarText.ScalarLength(query));
    }

    /// <summary>Mark/case-folded search; maps the hit back to scalar offsets in the stored text.</summary>
    private static ScalarRange? FindBaseMatch(string text, string normalizedQuery)
    {
        var storedScalar = new List<int>(text.Length); // folded UTF-16 index -> stored scalar
        var normalizedText = Fold(text, storedScalar);
        int found = normalizedText.IndexOf(normalizedQuery, StringComparison.Ordinal);
        if (found < 0) return null;

        return new ScalarRange(storedScalar[found], storedScalar[found + normalizedQuery.Length - 1] + 1);
    }

    private static string Fold(string value, List<int>? storedScalar = null)
    {
        var builder = new StringBuilder(value.Length);
        Span<char> utf16 = stackalloc char[2];
        int scalar = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (!IsMark(rune))
            {
                foreach (var part in rune.ToString().Normalize(NormalizationForm.FormD).EnumerateRunes())
                {
                    if (IsMark(part)) continue;
                    var length = Rune.ToUpperInvariant(part).EncodeToUtf16(utf16);
                    builder.Append(utf16[..length]);
                    if (storedScalar is not null)
                        for (int i = 0; i < length; i++) storedScalar.Add(scalar);
                }
            }
            scalar++;
        }
        return builder.ToString();
    }

    private static bool IsMark(Rune rune) => Rune.GetUnicodeCategory(rune) is
        UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

    private static string Snippet(string text, int scalarStart, int radius = 32)
    {
        var scalars = new List<string>();
        foreach (var rune in text.EnumerateRunes()) scalars.Add(rune.ToString());
        int from = Math.Max(0, scalarStart - radius);
        int to = Math.Min(scalars.Count, scalarStart + radius);
        var body = string.Concat(scalars.Skip(from).Take(to - from));
        return (from > 0 ? "…" : "") + body + (to < scalars.Count ? "…" : "");
    }
}
