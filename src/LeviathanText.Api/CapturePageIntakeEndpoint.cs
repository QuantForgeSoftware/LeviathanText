using System.Text;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

namespace LeviathanText.Api;

internal static class CapturePageIntakeEndpoint
{
    private const int ByteLimit = TeiXml.MaxAttachmentBytes;

    public static async Task<IResult> Upload(HttpContext http, IConfiguration configuration, LocalStore store,
        ICaptureDisplayService display, InterchangeService interchange, string id, string surfaceId, string captureId,
        string frameRef, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
        var capture = EntityId.Parse(captureId, EntityKind.Capture);
        var request = http.Request;
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            var initial = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            var selected = InterchangeService.RequirePageUploadTarget(initial, surface, capture);
            var expectedPreview = request.Headers.IfMatch.ToString();
            if (frameRef != selected.Frame.ImageRef.ToString() || !CaptureAccessPolicy.ValidMatchHeader(expectedPreview))
                return Changed();
            if (!string.Equals(request.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                return Results.Json(new { message = "Send one PAGE XML file as application/octet-stream." },
                    statusCode: StatusCodes.Status415UnsupportedMediaType);
            var names = request.Headers["X-Leviathan-Page-Name"];
            if (names.Count != 1 || names[0] is not { Length: > 0 and <= 4096 } encodedName)
                return Results.BadRequest(new { message = "Supply the PAGE XML filename." });
            if (request.ContentLength > ByteLimit)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                feature.MaxRequestBodySize = ByteLimit;

            string? xml = await ReadXml(request, cancellationToken);
            if (xml is null) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            // Preserve the same source and display binding used when editing capture geometry.
            var pending = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            if (InterchangeService.RequirePageUploadTarget(pending, surface, capture) != selected) return Changed();
            CaptureDisplayDescriptor descriptor;
            using (var rendered = await display.RenderAsync(pending, surface, capture, cancellationToken))
            {
                descriptor = rendered.Descriptor;
                if (rendered.SourceCapture != selected || descriptor.RecordedChecksumStatus != "verified"
                    || expectedPreview != '"' + descriptor.DerivativeId + '"') return Changed();
            }
            cancellationToken.ThrowIfCancellationRequested();
            var current = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            if (InterchangeService.RequirePageUploadTarget(current, surface, capture) != selected) return Changed();
            var imported = interchange.ImportPageOnCapture(current, surface, capture, descriptor, xml,
                Uri.UnescapeDataString(encodedName));
            return Receipt(imported.Object, imported.Surface, capture, frameRef, imported.Version,
                imported.AttachmentSha256, imported.Issues);
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Current project write access was denied." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (LeviathanException error) when (error.Error.Code is ErrorCode.ChecksumMismatch or ErrorCode.FrameUnregistered)
        {
            return Changed();
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        catch (DecoderFallbackException)
        {
            return Results.UnprocessableEntity(new { message = "Save the PAGE XML file as UTF-8 and try again." });
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
    }

    public static async Task<IResult> Confirm(HttpContext http, IConfiguration configuration, LocalStore store,
        ICaptureDisplayService display, string id, string surfaceId, string captureId, string frameRef,
        string attachmentSha256, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        var surface = EntityId.Parse(surfaceId, EntityKind.Surface);
        var capture = EntityId.Parse(captureId, EntityKind.Capture);
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            var project = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            var expectedPreview = http.Request.Headers.IfMatch.ToString();
            var names = http.Request.Headers["X-Leviathan-Page-Name"];
            if (attachmentSha256.Length != 64 || attachmentSha256.AsSpan().IndexOfAnyExcept("0123456789abcdef") >= 0
                || names.Count != 1 || names[0] is not { Length: > 0 and <= 4096 } encodedName)
                return Results.BadRequest();
            if (frameRef != capture.ToString() || !CaptureAccessPolicy.ValidMatchHeader(expectedPreview)) return Changed();

            var retained = InterchangeService.ConfirmPageOnCapture(project, surface, capture, attachmentSha256,
                Uri.UnescapeDataString(encodedName));
            if (retained is not { } match) return Results.NoContent();

            using var rendered = await display.RenderAsync(project, surface, capture, cancellationToken);
            if (rendered.Descriptor.RecordedChecksumStatus != "verified"
                || rendered.Descriptor.SourceFrameRef != frameRef
                || expectedPreview != '"' + rendered.Descriptor.DerivativeId + '"') return Changed();

            var latest = CaptureAccessPolicy.LoadAuthorized(http, store, configuration, projectId, write: true);
            if (latest.Version != project.Version) return Results.NoContent();
            return Receipt(match.Object, match.Surface, capture, frameRef, project.Version, attachmentSha256, match.Issues);
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Current project write access was denied." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (LeviathanException error) when (error.Error.Code is ErrorCode.ChecksumMismatch or ErrorCode.FrameUnregistered)
        {
            return Changed();
        }
        catch (InvalidDataException)
        {
            return Results.NoContent();
        }
    }

    private static IResult Receipt(NativeObject owner, NativeSurface surface, EntityId capture, string frameRef,
        long version, string attachmentSha256, IReadOnlyList<PageXml.ImportIssue> issues) => Results.Ok(new
        {
            objectId = owner.Id, surfaceId = surface.Id, captureId = capture, frameRef,
            lineCount = surface.Lines.Count, regionCount = surface.Regions.Count, version, attachmentSha256,
            issues = issues.GroupBy(issue => issue).Select(group => new
            {
                group.Key.Element, group.Key.Description, group.Key.Severity, count = group.Count(),
            }),
        });

    private static async Task<string?> ReadXml(HttpRequest request, CancellationToken cancellationToken)
    {
        using var output = new MemoryStream((int)(request.ContentLength ?? 0));
        var buffer = new byte[64 * 1024];
        while (true)
        {
            int available = (int)Math.Min(buffer.Length, ByteLimit - output.Length + 1);
            int read = await request.Body.ReadAsync(buffer.AsMemory(0, available), cancellationToken);
            if (read == 0) break;
            if (output.Length + read > ByteLimit) return null;
            output.Write(buffer, 0, read);
        }
        var bytes = output.GetBuffer().AsSpan(0, (int)output.Length);
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])) bytes = bytes[3..];
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
    }

    private static IResult Changed() => Results.Json(new
    {
        code = "capture_display_changed", message = "The source image changed. Refresh the capture preview before uploading PAGE XML.",
    }, statusCode: StatusCodes.Status412PreconditionFailed);
}
