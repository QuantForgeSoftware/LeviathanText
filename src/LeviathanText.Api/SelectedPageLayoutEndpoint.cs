using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LeviathanText.Api;

internal static class SelectedPageLayoutEndpoint
{
    private static readonly SemaphoreSlim SourcePackageAdmission = new(1, 1);

    public static IResult Download(HttpContext http, LocalStore store, IConfiguration configuration,
        string id, [FromQuery] long version, [FromQuery] string[] target, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (project.Version != version) return Changed();
            if (target.Length is 0 or > ProjectBundle.MaxSelectedPageLayouts)
                return Results.BadRequest(new { message = "Select up to 12 pages with saved layout." });
            if (ParseTargets(target) is not { } pages) return InvalidTargets();

            var archive = ProjectBundle.ExportSelectedPageLayouts(project, pages, cancellationToken);
            var current = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (current.Version != version) return Changed();
            cancellationToken.ThrowIfCancellationRequested();
            return Results.File(archive, "application/zip", $"{projectId}-page-layout.zip");
        }
        catch (CaptureAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Current project read access was denied." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (LeviathanException error) when (error.Error.Code == ErrorCode.FrameUnregistered)
        {
            return Changed();
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
    }

    public static async Task<IResult> DownloadWithSources(HttpContext http, LocalStore store, IConfiguration configuration,
        string id, [FromQuery] long version, [FromQuery] string[] target, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        http.Response.Headers.CacheControl = "no-store";
        FileStream? archive = null;
        bool admitted = false;
        bool responseOwnsAdmission = false;
        try
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId);
            if (target.Length is 0 or > ProjectBundle.MaxSelectedPageLayouts)
                return Results.BadRequest(new { message = "Select up to 12 pages with saved layout." });
            if (ParseTargets(target) is not { } pages) return InvalidTargets();

            await SourcePackageAdmission.WaitAsync(cancellationToken);
            admitted = true;
            var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (project.Version != version) return Changed();
            archive = await ProjectBundle.ExportSelectedPageSources(project, pages, cancellationToken);
            var current = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (current.Version != version) return Changed();
            cancellationToken.ThrowIfCancellationRequested();
            var result = Results.File(archive, "application/zip", $"{projectId}-page-sources.zip");
            http.Response.OnCompleted(static () =>
            {
                SourcePackageAdmission.Release();
                return Task.CompletedTask;
            });
            responseOwnsAdmission = true;
            archive = null; // ASP.NET owns the response stream through the download.
            return result;
        }
        catch (CaptureAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Current project read access was denied." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (LeviathanException error) when (error.Error.Code == ErrorCode.FrameUnregistered)
        {
            return Changed();
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
        finally
        {
            try
            {
                if (archive is not null) await archive.DisposeAsync();
            }
            finally
            {
                if (admitted && !responseOwnsAdmission) SourcePackageAdmission.Release();
            }
        }
    }

    private static List<ProjectBundle.PageLayoutTarget>? ParseTargets(string[] target)
    {
        var pages = new List<ProjectBundle.PageLayoutTarget>(target.Length);
        foreach (var item in target)
        {
            if (item.Length > 210 || item.Split('~') is not [var surface, var capture, var frame]
                || !EntityId.TryParse(surface, EntityKind.Surface, out var surfaceId)
                || !EntityId.TryParse(capture, EntityKind.Capture, out var captureId)
                || !EntityId.TryParse(frame, out var frameRef)
                || frameRef.Kind is not (EntityKind.Capture or EntityKind.Derivative))
                return null;
            pages.Add(new(surfaceId, captureId, frameRef));
        }
        return pages;
    }

    private static IResult InvalidTargets() =>
        Results.BadRequest(new { message = "Supply each selected surface, primary capture and frame." });

    private static IResult Changed() => Results.Json(new
    {
        code = "page_layout_changed", message = "The project version or selected source frame changed. Refresh the pages and try again.",
    }, statusCode: StatusCodes.Status412PreconditionFailed);
}
