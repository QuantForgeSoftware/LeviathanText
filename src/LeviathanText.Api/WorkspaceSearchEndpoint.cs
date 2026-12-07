using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;

namespace LeviathanText.Api;

internal static class WorkspaceSearchEndpoint
{
    public static IResult Search(HttpContext http, LocalStore store, IConfiguration configuration,
        string q, string? mode)
    {
        http.Response.Headers.CacheControl = "no-store";
        var scanned = new List<EntityId>();

        try
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId: null);
            var result = SearchService.SearchWorkspace(ReadableProjects(), q, mode ?? "literal", http.RequestAborted);

            // Recheck membership before sending any combined counts, names or snippets.
            foreach (var project in scanned)
                CaptureAccessPolicy.Require(http, store, configuration, project);
            CaptureAccessPolicy.Require(http, store, configuration, projectId: null);
            return Results.Ok(result);
        }
        catch (CaptureAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        IEnumerable<NativeProject> ReadableProjects()
        {
            var principal = http.Items["user"] as UserAccount;
            bool requireMembership = configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership")
                && principal is { Role: not UserRole.Admin };
            foreach (var entry in store.ListProjects().OrderBy(project => project.Name, StringComparer.Ordinal)
                         .ThenBy(project => project.Id.ToString(), StringComparer.Ordinal))
            {
                http.RequestAborted.ThrowIfCancellationRequested();
                if (requireMembership && !store.IsProjectMember(entry.Id, principal!.Id)) continue;
                CaptureAccessPolicy.Require(http, store, configuration, entry.Id);
                if (store.LoadProject(entry.Id) is not { } document) continue;
                if (document.Id != entry.Id)
                    throw new LeviathanException(new LeviathanError
                    {
                        Code = ErrorCode.RevisionConflict,
                        Scope = "search",
                        Message = "An accessible collection has an inconsistent identity.",
                    });
                scanned.Add(entry.Id);
                yield return document;
            }
        }
    }
}
