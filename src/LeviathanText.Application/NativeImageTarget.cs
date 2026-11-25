using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>Resolve only the addressed image identities before image-stage side effects.</summary>
internal static class NativeImageTarget
{
    internal static NativeSurface Surface(NativeProject project, EntityId surfaceId)
    {
        var matches = project.Objects.SelectMany(obj => obj.Surfaces)
            .Where(surface => surface.Id == surfaceId).Take(2).ToArray();
        if (matches.Length > 1) throw Ambiguous(surfaceId, "The surface identity is ambiguous.");
        return matches.FirstOrDefault() ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = surfaceId.ToString(), Message = "No such surface in the project.",
        });
    }

    internal static NativeCapture Capture(NativeProject project, NativeSurface surface, string missingMessage)
    {
        // Preserve the existing first-capture policy; reject an ambiguous identity,
        // rather than selecting or rewriting every occurrence of that identity.
        var capture = surface.Captures.FirstOrDefault() ?? throw new LeviathanException(new LeviathanError
        {
            Code = ErrorCode.InputMissing, Scope = surface.Id.ToString(), Message = missingMessage,
        });
        return RequireUniqueCapture(project, capture);
    }

    internal static NativeCapture CaptureForFrame(NativeProject project, NativeSurface surface, EntityId frameRef)
    {
        var matches = surface.Captures.Where(capture => capture.Frame?.ImageRef == frameRef).Take(2).ToArray();
        if (frameRef.Kind is not (EntityKind.Capture or EntityKind.Derivative) || matches.Length != 1)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.FrameUnregistered, Scope = surface.Id.ToString(),
                Message = "The line geometry does not have one directly matching capture on this surface.",
            });
        var capture = RequireUniqueCapture(project, matches[0]);
        return CaptureDisplayService.ResolveCapture(project, surface.Id, capture.Id);
    }

    private static NativeCapture RequireUniqueCapture(NativeProject project, NativeCapture capture)
    {
        if (project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Captures)
            .Count(candidate => candidate.Id == capture.Id) != 1)
            throw Ambiguous(capture.Id, "The selected capture identity is ambiguous.");
        return capture;
    }

    private static LeviathanException Ambiguous(EntityId id, string message) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation, Scope = id.ToString(),
        Message = message + " No image-stage evidence was changed.",
        Details = new Dictionary<string, string> { ["reason"] = "ambiguous-image-target" },
    });
}
