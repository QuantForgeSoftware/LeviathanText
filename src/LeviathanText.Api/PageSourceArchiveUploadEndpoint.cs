using System.Security.Cryptography;
using System.Text;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

namespace LeviathanText.Api;

internal static class PageSourceArchiveUploadEndpoint
{
    public static async Task<IResult> Upload(HttpContext http, IConfiguration configuration, LocalStore store,
        ApiStoreLifetime lifetime, ProjectService projects, InterchangeService interchange, ICaptureDisplayService display,
        string id, bool? preview, CancellationToken cancellationToken)
    {
        var projectId = EntityId.Parse(id, EntityKind.Collection);
        var request = http.Request;
        http.Response.Headers.CacheControl = "no-store";
        string? imageDirectory = null;
        bool published = false;
        try
        {
            CaptureAccessPolicy.BindWrite(http, store, configuration, projectId);
            _ = projects.Load(projectId);
            string expected = request.Headers.IfMatch.ToString();
            if (preview != true && !CaptureAccessPolicy.ValidMatchHeader(expected))
                return Results.BadRequest(new { message = "Preview the exact PAGE and images ZIP before importing." });
            if (request.ContentType != "application/octet-stream")
                return Results.Json(new { message = "Send one PAGE and images ZIP as application/octet-stream." }, statusCode: StatusCodes.Status415UnsupportedMediaType);
            const long limit = PageSourceArchiveReader.MaxArchiveBytes;
            if (request.ContentLength > limit) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                feature.MaxRequestBodySize = limit;

            var temporary = Directory.CreateTempSubdirectory("lt-page-source-archive-");
            try
            {
                await using var encoded = OpenArchive(Path.Combine(temporary.FullName, "upload.zip"));
                string? archiveSha256 = await CopyBody(request.Body, encoded, cancellationToken);
                if (archiveSha256 is null) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                if (preview != true && expected != '"' + archiveSha256 + '"')
                    return Results.Json(new { message = "The ZIP changed. Preview it again before importing." }, statusCode: StatusCodes.Status412PreconditionFailed);

                imageDirectory = preview == true ? temporary.FullName : CreateCaptureDirectory(lifetime.UploadDirectory);
                var prepared = await PageSourceArchiveReader.Read(encoded, archiveSha256, imageDirectory, display, cancellationToken);
                var manifest = prepared.Manifest;
                var (_, manifestSha256) = InterchangeService.DescribePageSourceArchive(manifest);
                CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                if (preview == true)
                    return Results.Ok(new
                    {
                        archiveSha256, manifestSha256, manifest.Format,
                        pages = manifest.Pages.Zip(prepared.Pages).Select(pair => new
                        {
                            pair.First.Position, pair.First.ImageFilename, pair.First.PageMember,
                            pair.First.Width, pair.First.Height, pair.First.RegionCount, pair.First.LineCount,
                            pair.First.ImageSha256, pair.First.PageMemberSha256,
                            issues = pair.Second.Layout.Unsupported.GroupBy(issue => new { issue.Element, issue.Description, issue.Severity })
                                .Take(12).Select(group => new { group.Key.Element, group.Key.Description, group.Key.Severity, count = group.Count() }),
                        }),
                    });

                for (int attempt = 0; ; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                    var project = projects.Load(projectId);
                    var saved = InterchangeService.FindPageSourceArchive(project, manifest);
                    if (saved is not null)
                    {
                        foreach (var (owner, page) in saved.Zip(manifest.Pages))
                        {
                            var capture = owner.Surfaces[0].Captures[0];
                            if (!await CaptureUploadEndpoint.MatchesSavedSource(capture.ImageLocation, page.ImageSha256,
                                CaptureDisplayService.MaxEncodedBytes, cancellationToken)) throw InterchangeService.ArchiveReceiptUnavailable();
                        }
                        CaptureAccessPolicy.Require(http, store, configuration, projectId, write: true);
                        if (projects.Load(projectId).Version != project.Version)
                        {
                            if (attempt < 2) continue;
                            throw InterchangeService.ArchiveReceiptUnavailable();
                        }
                        return Receipt(manifest, manifestSha256, project.Version, saved, reused: true);
                    }

                    try
                    {
                        var (version, objects) = interchange.ImportPageSourceArchive(project, manifest, prepared.Pages, prepared.OriginalMets);
                        published = true;
                        return Receipt(manifest, manifestSha256, version, objects, reused: false);
                    }
                    catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict && attempt < 2)
                    {
                        // The next iteration rechecks both writer authority and exact archive identity.
                    }
                }
            }
            finally { temporary.Delete(recursive: true); }
        }
        catch (Exception error) when (error is CaptureAccessDeniedException or NativeAiAccessDeniedException)
        {
            return Results.Json(new { code = "forbidden", message = "Current project write access was denied." }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        catch (DecoderFallbackException)
        {
            return Results.UnprocessableEntity(new { message = "Use UTF-8 names and XML in the PAGE and images ZIP." });
        }
        catch (NotSupportedException)
        {
            return Results.UnprocessableEntity(new { message = "Choose a ZIP with supported, unencrypted PAGE and image members." });
        }
        catch (InvalidDataException error)
        {
            return Results.UnprocessableEntity(new { message = error.Message });
        }
        finally
        {
            if (preview != true && !published && imageDirectory is not null && Directory.Exists(imageDirectory))
                Directory.Delete(imageDirectory, recursive: true);
        }
    }

    private static IResult Receipt(PageSourceArchiveManifest manifest, string manifestSha256, long version,
        IReadOnlyList<NativeObject> objects, bool reused) => Results.Ok(new
        {
            manifest.ArchiveSha256, manifestSha256, version, reused,
            pages = objects.Zip(manifest.Pages).Select(pair => new
            {
                pair.Second.Position, pair.Second.ImageFilename, pair.Second.ImageSha256,
                objectId = pair.First.Id, surfaceId = pair.First.Surfaces[0].Id, captureId = pair.First.Surfaces[0].Captures[0].Id,
            }),
        });

    private static string CreateCaptureDirectory(string root)
    {
        string path = Path.Combine(root, $"page-archive-{Guid.NewGuid():N}");
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static FileStream OpenArchive(string path)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.None,
            Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose,
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(path, options);
    }

    private static async Task<string?> CopyBody(Stream body, FileStream destination, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[64 * 1024];
        const long limit = PageSourceArchiveReader.MaxArchiveBytes;
        int count;
        while ((count = await body.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, limit - destination.Length + 1)),
            cancellationToken)) != 0)
        {
            if (destination.Length + count > limit) return null;
            hash.AppendData(buffer, 0, count);
            await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
