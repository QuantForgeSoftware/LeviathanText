using System.Security.Cryptography;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

/// <summary>
/// Resolves a capture to local image bytes for analysis stages. Local paths pass
/// through; http(s) URLs are fetched once into a checksummed cache (bounded size) and
/// the capture is rewritten to the local path with the recorded checksum, so later
/// stages work offline and provenance is explicit.
/// </summary>
public sealed class ImageResolver(IProjectStore store, string cacheDirectory, HttpClient? http = null)
{
    public const long MaxBytes = 64L * 1024 * 1024;

    public sealed record Result(NativeProject Project, NativeSurface Surface, NativeCapture Capture);

    public Result EnsureLocal(NativeProject project, EntityId surfaceId) =>
        ResolvePrimary(project, surfaceId, saveBinding: true);

    /// <summary>Prepare remote bytes and leave the capture binding for the caller's guarded project save.</summary>
    internal Result PrepareLocal(NativeProject project, EntityId surfaceId, Action beforeCacheWrite) =>
        ResolvePrimary(project, surfaceId, saveBinding: false, beforeCacheWrite);

    private Result ResolvePrimary(NativeProject project, EntityId surfaceId, bool saveBinding, Action? beforeCacheWrite = null)
    {
        var surface = NativeImageTarget.Surface(project, surfaceId);
        var capture = NativeImageTarget.Capture(project, surface, "Surface has no capture.");
        return EnsureLocal(project, surface, capture, allowRemote: true, saveBinding, beforeCacheWrite);
    }

    public Result EnsureLocalForFrame(NativeProject project, EntityId surfaceId, EntityId frameRef)
    {
        var surface = NativeImageTarget.Surface(project, surfaceId);
        var capture = NativeImageTarget.CaptureForFrame(project, surface, frameRef);
        return EnsureLocal(project, surface, capture, allowRemote: ReferenceEquals(capture, surface.Captures[0]),
            saveBinding: true, beforeCacheWrite: null);
    }

    private Result EnsureLocal(NativeProject project, NativeSurface surface, NativeCapture capture, bool allowRemote,
        bool saveBinding, Action? beforeCacheWrite)
    {
        if (File.Exists(capture.ImageLocation))
        {
            VerifyLocalChecksum(capture);
            return new Result(project, surface, capture);
        }

        if (!allowRemote)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.FrameUnregistered, Scope = capture.Id.ToString(),
                Message = "The line geometry's secondary capture requires directly available local image bytes.",
            });

        if (!Uri.TryCreate(capture.ImageLocation, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = capture.ImageLocation,
                Message = "Capture image is neither a readable local file nor an http(s) URL.",
            });

        var expectedRemote = DeclaredSha256(capture);
        Directory.CreateDirectory(cacheDirectory);
        using var ownedClient = http is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(60) } : null;
        var client = http ?? ownedClient!;
        // Headers-only completion keeps HttpClient from buffering an unbounded
        // body before the actual-byte admission below. Its normal Timeout ends
        // at headers in this mode, so retain one deadline through body reads.
        var deadline = client.Timeout == Timeout.InfiniteTimeSpan
            ? TimeSpan.FromSeconds(60) : TimeSpan.FromSeconds(Math.Min(60, client.Timeout.TotalSeconds));
        using var cancellation = new CancellationTokenSource(deadline);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token)
            .GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > MaxBytes)
            throw RemoteTooLarge(capture.ImageLocation);

        using var buffer = new MemoryStream();
        using (var stream = response.Content.ReadAsStreamAsync(cancellation.Token).GetAwaiter().GetResult())
        {
            var chunk = new byte[81920];
            int read;
            while ((read = stream.ReadAsync(chunk.AsMemory(), cancellation.Token).GetAwaiter().GetResult()) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                    throw RemoteTooLarge(capture.ImageLocation);
                buffer.Write(chunk, 0, read);
            }
        }

        var bytes = buffer.ToArray();
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (expectedRemote is not null)
            VerifySha256(expectedRemote, digest, capture.ImageLocation);
        var extension = (response.Content.Headers.ContentType?.MediaType) switch
        {
            "image/png" => ".png",
            "image/tiff" or "image/tif" => ".tif",
            _ => ".jpg",
        };
        var path = Path.Combine(cacheDirectory, digest + extension);
        beforeCacheWrite?.Invoke();
        if (File.Exists(path)) VerifySha256(digest, HashFile(path), path);
        else File.WriteAllBytes(path, bytes);

        var updatedCapture = capture with
        {
            ImageLocation = path,
            Frame = capture.Frame with { ImageChecksum = new Checksum { Algorithm = "sha256", Digest = digest } },
        };
        var updatedSurface = surface with
        {
            Captures = [.. surface.Captures.Select(c => c.Id == capture.Id ? updatedCapture : c)],
        };
        var updatedProject = project with
        {
            Objects = [.. project.Objects.Select(o => o.Surfaces.Any(s => s.Id == surface.Id)
                ? o with { Surfaces = [.. o.Surfaces.Select(s => s.Id == surface.Id ? updatedSurface : s)] }
                : o)],
        };
        if (saveBinding)
            updatedProject = updatedProject with { Version = store.SaveProject(updatedProject) };
        return new Result(updatedProject, updatedSurface, updatedCapture);
    }
    internal static void VerifyLocalChecksum(NativeCapture capture, string? observedSha256 = null)
    {
        var expected = DeclaredSha256(capture);
        if (expected is not null)
            VerifySha256(expected, observedSha256 ?? HashFile(capture.ImageLocation), capture.ImageLocation);
    }

    internal static Action<Checksum>? LocalChecksumVerifier(NativeCapture capture)
    {
        var expected = DeclaredSha256(capture);
        return expected is null ? null : observed => VerifySha256(expected, observed.Digest, capture.ImageLocation);
    }

    // Verify only a declared known algorithm. Legacy opaque checksums retain
    // compatibility and are not attested by a local passthrough.
    private static string? DeclaredSha256(NativeCapture capture)
    {
        var checksum = capture.Frame?.ImageChecksum;
        if (checksum is null || !string.Equals(checksum.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)) return null;
        var digest = checksum.Digest;
        if (digest is null || digest.Length != 64 || !digest.All(char.IsAsciiHexDigit))
            throw ChecksumFailure(capture.ImageLocation, "Recorded SHA-256 is not a complete 64-hex digest.");
        return digest;
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static void VerifySha256(string expected, string observed, string location)
    {
        if (!string.Equals(expected, observed, StringComparison.OrdinalIgnoreCase))
            throw ChecksumFailure(location, "Observed image bytes do not match the expected SHA-256. Source and cache bytes were retained.");
    }

    private static LeviathanException ChecksumFailure(string location, string message) => new(new LeviathanError
    {
        Code = ErrorCode.ChecksumMismatch,
        Scope = location,
        Message = message,
    });

    private static LeviathanException RemoteTooLarge(string location) => new(new LeviathanError
    {
        Code = ErrorCode.RejectedArchive,
        Scope = location,
        Details = new Dictionary<string, string> { ["maxBytes"] = MaxBytes.ToString() },
        Message = "Remote image exceeds the configured size limit.",
    });

}
