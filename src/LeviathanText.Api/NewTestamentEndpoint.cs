using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LeviathanText.Api;

internal static class NewTestamentEndpoint
{
    internal sealed class ReadOnlyLookup;
    public sealed record ReferenceInput(string Name, string Tsv);
    public sealed record Request(string? Reading, ReferenceInput? Reference = null);
    public sealed record ReferenceSummary(string Name, string Sha256, int VerseCount);
    public sealed record SaveReferenceRequest(ReferenceInput? Reference, ReferenceSummary? Expected);

    internal static ReferenceSummary? Summarize(NativeGntReference? reference) =>
        reference is null ? null : new(reference.Name, reference.Sha256, reference.VerseCount);

    public static IResult SaveReference(HttpContext http, LocalStore store, IConfiguration configuration,
        ProjectService projects, string id, [FromBody] SaveReferenceRequest request, CancellationToken cancellationToken)
    {
        http.Response.Headers.CacheControl = "no-store";
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        try
        {
            CaptureAccessPolicy.BindWrite(http, store, configuration, projectId);
            var project = projects.Load(projectId);
            if (Summarize(project.GntReference) != request.Expected)
                return ReferenceConflict();

            NativeGntReference? saved = null;
            if (request.Reference is { } supplied)
            {
                var reference = NewTestamentReference.FromTsv(supplied.Name, supplied.Tsv);
                saved = new(reference.Name, supplied.Tsv, reference.Sha256, reference.VerseCount);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (saved != project.GntReference)
                projects.Save(project with { GntReference = saved });
            return Results.Ok(new { gntReference = Summarize(saved) });
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict)
        {
            return ReferenceConflict();
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException)
        {
            return Results.BadRequest(new { message = error.Message });
        }
    }

    private static IResult ReferenceConflict() =>
        Results.Conflict(new { message = "The project changed. Reload the page before saving the GNT reference." });

    public static IResult IdentifyInProject(HttpContext http, LocalStore store, IConfiguration configuration,
        ProjectService projects, string id, string surfaceId, [FromBody] Request request, CancellationToken cancellationToken) =>
        Identify(http, store, configuration, projects, EntityId.Parse(id, EntityKind.Collection),
            EntityId.Parse(surfaceId, EntityKind.Surface), request, cancellationToken);

    public static IResult IdentifySurface(HttpContext http, LocalStore store, IConfiguration configuration,
        ProjectService projects, string surfaceId, [FromBody] Request request, CancellationToken cancellationToken) =>
        Identify(http, store, configuration, projects, null, EntityId.Parse(surfaceId, EntityKind.Surface), request, cancellationToken);

    private static IResult Identify(HttpContext http, LocalStore store, IConfiguration configuration, ProjectService projects,
        EntityId? projectId, EntityId surfaceId, Request request, CancellationToken cancellationToken)
    {
        if (request.Reading is not ("diplomatic" or "raw"))
            return Results.BadRequest(new { message = "Choose diplomatic or raw for the reading." });

        try
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId);
            var project = projectId is { } id ? projects.Load(id) : projects.LoadProjectForSurface(surfaceId);
            if (project is null) return Results.NotFound(new { message = "No project contains this surface." });
            CaptureAccessPolicy.Require(http, store, configuration, project.Id);
            var surfaces = project.Objects.SelectMany(obj => obj.Surfaces).Where(surface => surface.Id == surfaceId).Take(2).ToArray();
            if (surfaces.Length == 0) return Results.NotFound(new { message = "No such surface in this project." });
            if (surfaces.Length > 1) return Results.Conflict(new { message = "The surface identity is ambiguous in this project." });

            var surface = surfaces[0];
            var text = OrderedReadings(surface, request.Reading == "diplomatic");
            var run = LongestRun(text);
            long sourceLength = run.Sum(line => (long)line!.Length) + Math.Max(0, run.Length - 1);
            if (sourceLength > NewTestamentPassageFinder.MaximumSourceLength)
                return Results.UnprocessableEntity(new { message = "The saved reading is too long to identify as a single passage." });

            var reference = request.Reference is { } supplied
                ? NewTestamentReference.FromTsv(supplied.Name, supplied.Tsv)
                : project.GntReference is { } saved
                    ? NewTestamentReference.FromTsv(saved.Name, saved.Tsv)
                    : NewTestamentReference.Default;
            var result = NewTestamentPassageFinder.Identify(string.Join('\n', run), request.Reading, cancellationToken, reference);
            CaptureAccessPolicy.Require(http, store, configuration, project.Id);
            return Results.Ok(new
            {
                result.Reference, result.ReferenceSha256, result.ReferenceVerses, result.Reading, result.HasText, result.Match,
                projectGntReference = Summarize(project.GntReference),
                analyzedLines = run.Length,
                totalLines = text.Length,
            });
        }
        catch (CaptureAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException)
        {
            return Results.BadRequest(new { message = error.Message });
        }
    }

    private static string?[] OrderedReadings(NativeSurface surface, bool diplomatic)
    {
        var regionOrder = surface.Regions.ToLookup(region => region.Id, region => region.ReadingOrderIndex);
        var ordered = surface.Lines.OrderBy(line => regionOrder[line.RegionId].FirstOrDefault(int.MaxValue));
        if (diplomatic)
        {
            var revisions = surface.Revisions.ToLookup(revision => revision.Id);
            return ordered.Select(line => NativeDiplomaticRevision.Resolve(line, revisions)?.Text).ToArray();
        }

        var raw = surface.Revisions.Where(revision => revision.Layer == TextLayer.L0RawRecognition)
            .GroupBy(revision => revision.ScopeId)
            .ToDictionary(group => group.Key, group => group.OrderBy(revision => revision.CreatedAt).Last().Text);
        return ordered.Select(line => raw.GetValueOrDefault(line.Id)).ToArray();
    }

    private static string?[] LongestRun(string?[] lines)
    {
        int bestFirst = 0, bestLength = 0, first = 0;
        long bestLetters = -1, letters = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                first = i + 1;
                letters = 0;
                continue;
            }

            letters += lines[i]!.Count(char.IsLetter);
            int length = i - first + 1;
            if (letters < bestLetters || letters == bestLetters && length <= bestLength) continue;
            bestFirst = first;
            bestLength = length;
            bestLetters = letters;
        }

        // A gap in stored coverage is not an observed manuscript omission.
        return lines[bestFirst..(bestFirst + bestLength)];
    }
}
