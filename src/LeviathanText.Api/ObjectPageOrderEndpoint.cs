using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LeviathanText.Api;

internal static class ObjectPageOrderEndpoint
{
    public sealed record MoveRequest(long ProjectVersion, IReadOnlyList<EntityId> SurfaceIds, EntityId? BeforeSurfaceId);

    public static IResult Move(HttpContext http, IConfiguration configuration, LocalStore store, ProjectService projects,
        string id, string objectId, [FromBody] MoveRequest request, CancellationToken cancellationToken)
    {
        var collection = EntityId.Parse(id, EntityKind.Collection);
        var ownerId = EntityId.Parse(objectId, EntityKind.PhysicalObject);
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            CaptureAccessPolicy.BindWrite(http, store, configuration, collection);
            if (request.ProjectVersion <= 0 || request.SurfaceIds is not { Count: > 0 and <= 1000 })
                return Results.BadRequest(new { message = "Supply the collection version and up to 1,000 selected page IDs." });

            var project = projects.Load(collection);
            if (project.Version != request.ProjectVersion)
                return Stale();
            var owners = project.Objects.Where(obj => obj.Id == ownerId).Take(2).ToArray();
            if (owners.Length != 1)
                return Results.NotFound();
            var owner = owners[0];
            if (!ProjectPageOrdering.CanReorder(owner))
                return Results.UnprocessableEntity(new
                {
                    message = ProjectPageOrdering.HasPublisherOrder(owner)
                        ? "This IIIF document keeps the publisher's page order."
                        : "Choose a document with 2 to 1,000 distinct codex pages.",
                });

            var allIds = project.Objects.SelectMany(item => item.Surfaces).Select(surface => surface.Id);
            var ownerIds = owner.Surfaces.Select(surface => surface.Id).ToHashSet();
            if (allIds.Count(ownerIds.Contains) != ownerIds.Count)
                return Results.Conflict(new { message = "The document has ambiguous page identities." });

            var order = ProjectPageOrdering.Move(owner, request.SurfaceIds, request.BeforeSurfaceId);
            bool changed = !ProjectPageOrdering.Pages(owner).Select(page => page.Id).SequenceEqual(order);
            cancellationToken.ThrowIfCancellationRequested();
            CaptureAccessPolicy.Require(http, store, configuration, collection, write: true);
            long version = project.Version;
            if (changed)
            {
                var updated = owner with
                {
                    PagePresentationOrder = owner.Surfaces.Select(page => page.Id).SequenceEqual(order) ? null : order,
                };
                version = projects.Save(project with { Objects = project.Objects.Select(item => item.Id == ownerId ? updated : item).ToArray() });
            }
            return Results.Ok(new { objectId = ownerId, version, surfaceIds = order, changed });
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
        catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict)
        {
            return Stale();
        }
    }

    private static IResult Stale() => Results.Json(new { message = "Pages changed in this collection. Review the latest order." },
        statusCode: StatusCodes.Status412PreconditionFailed);
}
