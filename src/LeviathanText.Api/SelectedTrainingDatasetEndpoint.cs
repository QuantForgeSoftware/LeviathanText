using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LeviathanText.Api;

internal static class SelectedTrainingDatasetEndpoint
{
    private static readonly SemaphoreSlim ExportAdmission = new(1, 1);

    public static async Task<IResult> Download(HttpContext http, LocalStore store, IConfiguration configuration, string id,
        [FromQuery] long version, [FromQuery] string[] target, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        http.Response.Headers.CacheControl = "no-store";
        FileStream? archive = null;
        bool admitted = false;
        bool dispatched = false;
        try
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId);
            if (version <= 0 || target.Length is < 2 or > ReviewedDatasetSnapshot.MaxPages || Parse(target) is not { } pages)
                return Results.BadRequest(new { message = "Select 2 to 12 pages with exact object, capture, frame and source identities." });
            await ExportAdmission.WaitAsync(cancellationToken);
            admitted = true;
            var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (project.Version != version) return Changed();
            archive = await SelectedTrainingDataset.Export(project, pages, cancellationToken);
            var fresh = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId);
            if (fresh.Version != version) return Changed();
            cancellationToken.ThrowIfCancellationRequested();

            var result = Results.File(archive, "application/zip", $"{projectId}-reviewed-dataset.zip");
            http.Response.OnCompleted(static () =>
            {
                ExportAdmission.Release();
                return Task.CompletedTask;
            });
            dispatched = true;
            archive = null;
            return result;
        }
        catch (CaptureAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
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
                if (admitted && !dispatched) ExportAdmission.Release();
            }
        }
    }

    private static List<SelectedTrainingDataset.Target>? Parse(string[] target)
    {
        var pages = new List<SelectedTrainingDataset.Target>(target.Length);
        foreach (var item in target)
        {
            if (item.Length > 370 || item.Split('~') is not [var split, var owner, var surface, var capture, var frame, var sha256]
                || !ReviewedDatasetSnapshot.IsPartition(split)
                || !EntityId.TryParse(owner, EntityKind.PhysicalObject, out var ownerId)
                || !EntityId.TryParse(surface, EntityKind.Surface, out var surfaceId)
                || !EntityId.TryParse(capture, EntityKind.Capture, out var captureId)
                || !EntityId.TryParse(frame, out var frameRef) || frameRef.Kind is not (EntityKind.Capture or EntityKind.Derivative)
                || !ReviewedDatasetSnapshot.IsSha256(sha256))
                return null;
            pages.Add(new(split, ownerId, surfaceId, captureId, frameRef, sha256));
        }
        return pages;
    }

    private static IResult Changed() =>
        Results.Json(new { message = "The collection, selected frames or source identities changed. Reload your selection." },
            statusCode: StatusCodes.Status412PreconditionFailed);
}
