using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

namespace LeviathanText.Api;

internal static class IiifUploadEndpoint
{
    private const int ByteLimit = 2 * 1024 * 1024;

    public static async Task<IResult> Upload(HttpContext http, IConfiguration configuration, LocalStore store,
        ProjectService projects, InterchangeService interchange, string id, bool? preview, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        var request = http.Request;
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            CaptureAccessPolicy.BindAdminWrite(http, store, configuration, projectId);
            _ = projects.Load(projectId);
            var expectedDigest = request.Headers.IfMatch.ToString();
            if (preview != true && !CaptureAccessPolicy.ValidMatchHeader(expectedDigest))
                return Results.BadRequest(new { message = "Preview the exact manifest file before importing it." });
            if (!string.Equals(request.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                return Results.Json(new { message = "Send one IIIF manifest file as application/octet-stream." },
                    statusCode: StatusCodes.Status415UnsupportedMediaType);
            if (request.ContentLength > ByteLimit) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                feature.MaxRequestBodySize = ByteLimit;

            using var buffer = await ReadBody(request, cancellationToken);
            if (buffer is null) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            cancellationToken.ThrowIfCancellationRequested();
            CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true, requireAdmin: true);
            var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
            string digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (preview != true && expectedDigest != '"' + digest + '"')
                return Results.Json(new { message = "The chosen manifest changed. Preview it again before importing." },
                    statusCode: StatusCodes.Status412PreconditionFailed);

            if (bytes.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])) bytes = bytes[3..];
            string json = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
            var manifest = IiifImport.ParseBrowserManifest(json);
            var canvases = manifest.Canvases.Where(canvas => canvas.Images.Count > 0).ToArray();
            if (canvases.Length == 0)
                throw new InvalidDataException("The manifest contains no supported IIIF canvases with images.");
            if (preview == true)
            {
                return Results.Ok(new
                {
                    manifestSha256 = digest,
                    manifest.ManifestLabel,
                    manifest.RightsStatement,
                    manifest.RightsUri,
                    pages = canvases.Select(canvas => new { canvas.CanvasId, canvas.CanvasLabel }),
                    warnings = InterchangeService.IiifImportWarnings(manifest, manuscriptPages: true),
                });
            }

            for (int attempt = 0; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true, requireAdmin: true);
                var project = projects.Load(projectId);
                var saved = project.Objects.Where(obj => obj.Metadata.GetValueOrDefault(InterchangeService.IiifUploadSourceChecksum) == digest)
                    .Take(2).ToArray();
                if (saved.Length > 0)
                {
                    if (saved.Length != 1 || !MatchesSavedCanvases(saved[0], canvases))
                        return Results.Conflict(new
                        {
                            code = "iiif_receipt_unavailable",
                            message = "This manifest is already registered, but its saved page associations changed. Check the collection.",
                        });
                    CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true, requireAdmin: true);
                    return Receipt(saved[0], digest, InterchangeService.IiifImportWarnings(manifest, manuscriptPages: true), reused: true);
                }

                try
                {
                    var (imported, warnings) = interchange.ImportUploadedIiif(project, manifest, digest);
                    return Receipt(imported, digest, warnings, reused: false);
                }
                catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict && attempt < 2)
                {
                    // Read the version that won the write before deciding whether to publish or reuse.
                }
            }
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "An administrator must import IIIF into this collection." },
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        catch (Exception error) when (error is JsonException or DecoderFallbackException)
        {
            return Results.UnprocessableEntity(new { message = "Choose a readable IIIF manifest saved as UTF-8 JSON." });
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
    }

    private static bool MatchesSavedCanvases(NativeObject saved, IReadOnlyList<IiifImport.CanvasRecord> canvases)
    {
        if (saved.Surfaces.Count != canvases.Count) return false;
        foreach (var (surface, canvas) in saved.Surfaces.Zip(canvases))
        {
            var canvasId = string.IsNullOrWhiteSpace(canvas.CanvasId) ? null : canvas.CanvasId;
            if (surface.Captures.FirstOrDefault() is not { } capture
                || surface.ExternalRefs.GetValueOrDefault($"iiif:canvas:{capture.Id}") != canvasId
                || surface.ExternalRefs.GetValueOrDefault($"iiif:image:{capture.Id}") != canvas.Images[0].ImageUrl)
                return false;
        }
        return true;
    }

    private static IResult Receipt(NativeObject imported, string digest, IReadOnlyList<string> warnings, bool reused) =>
        Results.Ok(new
        {
            objectId = imported.Id,
            manifestSha256 = digest,
            pages = imported.Surfaces.Select(surface => new { surfaceId = surface.Id, captureId = surface.Captures[0].Id }),
            warnings,
            reused,
        });

    private static async Task<MemoryStream?> ReadBody(HttpRequest request, CancellationToken cancellationToken)
    {
        var output = new MemoryStream((int)(request.ContentLength ?? 0));
        var buffer = new byte[64 * 1024];
        try
        {
            while (true)
            {
                int available = (int)Math.Min(buffer.Length, ByteLimit - output.Length + 1);
                int read = await request.Body.ReadAsync(buffer.AsMemory(0, available), cancellationToken);
                if (read == 0) return output;
                if (output.Length + read > ByteLimit)
                {
                    output.Dispose();
                    return null;
                }
                output.Write(buffer, 0, read);
            }
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }
}
