using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LeviathanText.Api;

internal static class NamedLayoutJobEndpoint
{
    public sealed record Request(string IdempotencyKey, string Kind, string ProfileName, string ProfileVersion,
        IReadOnlyList<NamedLayoutJob.Page> Pages);

    public static IResult Enqueue(HttpContext http, LocalStore store, IConfiguration configuration,
        LayoutModelRegistry models, JobEnqueuer enqueuer, string id, [FromBody] Request request)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
            if (!JobStreamAccessPolicy.TryRefresh(http, store, configuration, out var user) || user?.Role == UserRole.Reader)
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            var selected = new NamedLayoutJob(request.Kind, request.ProfileName, request.ProfileVersion);
            if (!selected.Valid() || request.IdempotencyKey is not { Length: > 0 and <= 96 }
                || !request.IdempotencyKey.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                || request.Pages is not { Count: > 0 and <= NamedLayoutJob.MaxPages }
                || request.Pages.Any(page => page is null || !NamedLayoutJob.ValidPage(page))
                || request.Pages.Select(page => page.SurfaceId).Distinct().Count() != request.Pages.Count)
                return Results.BadRequest(new { message = "Choose a versioned profile and up to 12 distinct capture-bound pages of one kind." });

            StageArtifact[] inputs = [selected.ProfileInput(projectId), .. request.Pages.Select(NamedLayoutJob.PageInput)];
            var actor = new AgentRef { Id = user?.Id ?? "workspace", IsModel = false };
            if (store.FindJobByIdempotencyKey(request.IdempotencyKey) is { } prior)
            {
                CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                return Receipt(prior);
            }

            var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            if (models.ResolveProfile(selected.Kind, selected.Name) is not { } profile
                || !string.Equals(profile.Info.Version, selected.Version, StringComparison.OrdinalIgnoreCase)
                || !profile.Recipe.FilesStillMatch())
                return ExistingOr(ProfileChanged());

            var selectedIds = request.Pages.Select(page => page.SurfaceId).ToHashSet();
            var all = project.Objects.SelectMany(owner => owner.Surfaces).ToArray();
            var pages = all.Where(page => selectedIds.Contains(page.Id)).ToArray();
            if (pages.Length != selectedIds.Count || pages.Select(page => page.Id).Distinct().Count() != selectedIds.Count)
                return ExistingOr(SourceChanged());
            var byId = pages.ToDictionary(page => page.Id);
            for (int index = 0; index < request.Pages.Count; index++)
            {
                var surface = byId[request.Pages[index].SurfaceId];
                if (!string.Equals(surface.Kind, selected.Kind, StringComparison.OrdinalIgnoreCase)
                    || NamedLayoutJob.Source(surface) is not { } source
                    || NamedLayoutJob.PageInput(source) != inputs[index + 1]
                    || all.SelectMany(page => page.Captures).Count(capture => capture.Id == source.CaptureId) != 1)
                    return ExistingOr(SourceChanged());
                if (surface.Regions.Count > 0 || surface.Lines.Count > 0)
                    return ExistingOr(Results.Conflict(new { code = "already_has_layout", message = "A selected page already has layout. Choose blank pages." }));
            }

            var queued = enqueuer.EnqueueAuthorized("layout.project", actor, inputs, request.IdempotencyKey, priority: 0,
                user?.Id, JobStreamAccessPolicy.CapturedAccountKeyHash(http),
                configuration.GetValue<bool>("LeviathanText:Auth:ProjectMembership"), user is { Id: "usr-bootstrap", Role: UserRole.Admin });
            return Receipt(queued);

            IResult ExistingOr(IResult rejection)
            {
                if (store.FindJobByIdempotencyKey(request.IdempotencyKey) is not { } existing) return rejection;
                CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                return Receipt(existing);
            }

            IResult Receipt(JobRecord? job) =>
                job is not null && job.Owner.Id == actor.Id && job.Type == "layout.project" && job.Inputs.SequenceEqual(inputs)
                    ? Results.Content(ContractJson.ToJson(job), "application/json")
                    : Results.Conflict(new { code = "idempotency_conflict", message = "The request key belongs to a different job." });
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or ProjectWriteAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return ProfileChanged();
        }
    }

    private static IResult ProfileChanged() =>
        Results.Conflict(new { code = "layout_profile_changed", message = "The installed layout profile changed or is unavailable. Refresh the profile list." });

    private static IResult SourceChanged() =>
        Results.Json(new { code = "source_changed", message = "A selected local capture or page type changed. Reload the collection and review the selection." },
            statusCode: StatusCodes.Status412PreconditionFailed);
}
