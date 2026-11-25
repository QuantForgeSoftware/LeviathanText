using System.Net;
using System.Security.Cryptography;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ImageResolverChecksumTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("lt-resolver-checksum-").FullName;
    private string Cache => Path.Combine(directory, "cache");
    private static readonly byte[] Payload = [0x89, 0x50, 0x4e, 0x47, 1, 2, 3, 4];
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "generated-checksum");
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static (InMemoryStore Store, NativeProject Project) Seed(string location, string algorithm, string? digest)
    {
        var captureId = new EntityId(EntityKind.Capture, "generated-checksum");
        var store = new InMemoryStore();
        var project = new NativeProject { Id = new(EntityKind.Collection, "generated-checksum"), Name = "Generated checksum", Objects = [
            new NativeObject { Id = new(EntityKind.PhysicalObject, "generated-checksum"), Surfaces = [new NativeSurface {
                Id = SurfaceId, Kind = "generated", Regions = [], Lines = [], Captures = [new NativeCapture {
                    Id = captureId, ImageLocation = location, WidthPx = 12, HeightPx = 8, Frame = new CoordinateFrame {
                        ImageRef = captureId, ImageChecksum = new Checksum { Algorithm = algorithm, Digest = digest! } }
                }] }] }] };
        store.SaveProject(project); return (store, store.LoadProject(project.Id)!);
    }
    private string Local(byte[] bytes)
    {
        var path = Path.Combine(directory, "generated.png"); File.WriteAllBytes(path, bytes); return path;
    }
    private static NativeCapture Capture(NativeProject project) => project.Objects[0].Surfaces[0].Captures[0];
    private static void Unchanged(InMemoryStore store, NativeProject project, string before) => Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!));

    [Fact]
    public void Changed_local_sha256_refuses_without_repair_or_project_change()
    {
        var path = Local([9, 8, 7]); var (store, project) = Seed(path, "sha256", Hash(Payload)); var before = NativeJson.Save(project);
        var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, Cache).EnsureLocal(project, SurfaceId));
        Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code); Assert.Equal(new byte[] { 9, 8, 7 }, File.ReadAllBytes(path));
        Unchanged(store, project, before); Assert.False(Directory.Exists(Cache));
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Malformed_declared_sha256_refuses_local_and_remote_before_publication(bool remote)
    {
        foreach (var digest in new string?[] { null, "", "abc", new('a', 63), new('g', 64), new('a', 65), new('ａ', 64) })
        {
            var path = remote ? "https://generated.invalid/image.png" : Local(Payload);
            var (store, project) = Seed(path, "SHA256", digest); var before = NativeJson.Save(project); var handler = new Handler(Payload);
            using var client = new HttpClient(handler);
            var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, Cache, client).EnsureLocal(project, SurfaceId));
            Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code); Assert.Equal(0, handler.Calls); Unchanged(store, project, before);
            Assert.False(Directory.Exists(Cache)); if (!remote) Assert.Equal(Payload, File.ReadAllBytes(path));
        }
    }
    [Fact]
    public void Remote_declared_sha256_mismatch_refuses_before_cache_or_native_publication()
    {
        var (store, project) = Seed("https://generated.invalid/image.png", "sha256", Hash([9, 8, 7])); var before = NativeJson.Save(project);
        var handler = new Handler(Payload); using var client = new HttpClient(handler);
        var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, Cache, client).EnsureLocal(project, SurfaceId));
        Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code); Assert.Equal(1, handler.Calls); Assert.Empty(Directory.GetFiles(Cache));
        Unchanged(store, project, before); Assert.True(handler.Content!.Disposed);
    }
    [Fact]
    public void Existing_corrupt_content_addressed_cache_is_retained_and_refused()
    {
        Directory.CreateDirectory(Cache); var path = Path.Combine(Cache, Hash(Payload) + ".png"); byte[] corrupt = [9, 8, 7]; File.WriteAllBytes(path, corrupt);
        var (store, project) = Seed("https://generated.invalid/image.png", "unavailable", "pending"); var before = NativeJson.Save(project);
        var handler = new Handler(Payload); using var client = new HttpClient(handler);
        var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, Cache, client).EnsureLocal(project, SurfaceId));
        Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code); Assert.Equal(corrupt, File.ReadAllBytes(path)); Assert.Single(Directory.GetFiles(Cache));
        Unchanged(store, project, before); Assert.True(handler.Content!.Disposed);
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Complete_uppercase_sha256_is_verified_without_changing_local_metadata_and_remote_stays_offline(bool remote)
    {
        var path = remote ? "https://generated.invalid/image.png" : Local(Payload);
        var (store, project) = Seed(path, "SHA256", Hash(Payload).ToUpperInvariant()); var before = NativeJson.Save(project); var original = Capture(project);
        var handler = new Handler(Payload); using var client = new HttpClient(handler); var resolver = new ImageResolver(store, Cache, client);
        var result = resolver.EnsureLocal(project, SurfaceId);
        Assert.Equal(Payload, File.ReadAllBytes(result.Capture.ImageLocation)); Assert.Equal(original.Id, result.Capture.Id);
        Assert.Equal(original.Frame.ImageRef, result.Capture.Frame.ImageRef); Assert.Equal(original.WidthPx, result.Capture.WidthPx); Assert.Equal(original.HeightPx, result.Capture.HeightPx);
        if (!remote) { Assert.Same(project, result.Project); Unchanged(store, project, before); Assert.Equal(original, result.Capture); Assert.Equal(0, handler.Calls); }
        else { Assert.Equal(Hash(Payload), result.Capture.Frame.ImageChecksum.Digest); resolver.EnsureLocal(store.LoadProject(project.Id)!, SurfaceId); Assert.Equal(1, handler.Calls); }
    }
    [Theory]
    [InlineData("unavailable", false)] [InlineData("legacy-sha1", false)]
    [InlineData("unavailable", true)] [InlineData("legacy-sha1", true)]
    public void Unknown_and_unavailable_legacy_checksums_keep_compatibility_without_verification_claim(string algorithm, bool remote)
    {
        var path = remote ? "https://generated.invalid/image.png" : Local(Payload); var (store, project) = Seed(path, algorithm, "legacy opaque value");
        var before = NativeJson.Save(project); var handler = new Handler(Payload); using var client = new HttpClient(handler);
        var result = new ImageResolver(store, Cache, client).EnsureLocal(project, SurfaceId); Assert.Equal(Payload, File.ReadAllBytes(result.Capture.ImageLocation));
        if (!remote) { Unchanged(store, project, before); Assert.Equal(algorithm, result.Capture.Frame.ImageChecksum.Algorithm); Assert.Equal("legacy opaque value", result.Capture.Frame.ImageChecksum.Digest); }
        else { Assert.Equal("sha256", result.Capture.Frame.ImageChecksum.Algorithm); Assert.Equal(Hash(Payload), result.Capture.Frame.ImageChecksum.Digest); }
        Assert.Equal(remote ? 1 : 0, handler.Calls);
    }
    [Fact]
    public void Existing_valid_content_addressed_cache_is_verified_and_reused()
    {
        Directory.CreateDirectory(Cache); var path = Path.Combine(Cache, Hash(Payload) + ".png"); File.WriteAllBytes(path, Payload); var before = File.GetLastWriteTimeUtc(path);
        var (store, project) = Seed("https://generated.invalid/image.png", "unavailable", "pending"); var handler = new Handler(Payload); using var client = new HttpClient(handler);
        var result = new ImageResolver(store, Cache, client).EnsureLocal(project, SurfaceId);
        Assert.Equal(path, result.Capture.ImageLocation); Assert.Equal(Payload, File.ReadAllBytes(path)); Assert.Equal(before, File.GetLastWriteTimeUtc(path));
    }
    private sealed class Handler(byte[] payload) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public Content? Content { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++; Content = new Content(payload); Content.Headers.ContentType = new("image/png");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = Content });
        }
    }
    private sealed class Content(byte[] payload) : ByteArrayContent(payload)
    {
        public bool Disposed { get; private set; }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
    public void Dispose() => Directory.Delete(directory, recursive: true);
}
