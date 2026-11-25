using System.Net;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class ImageResolverBoundedStreamTests : IDisposable
{
    readonly string cache = Directory.CreateTempSubdirectory("lt-bounded-image-").FullName;
    static readonly EntityId SurfaceId = new(EntityKind.Surface, "generated");
    static (InMemoryStore Store, NativeProject Project) Seed()
    {
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var store = new InMemoryStore();
        var project = new NativeProject { Id = new(EntityKind.Collection, "generated"), Name = "Generated streaming", Objects = [
            new NativeObject { Id = new(EntityKind.PhysicalObject, "generated"), Surfaces = [new NativeSurface {
                Id = SurfaceId, Kind = "generated", Regions = [], Lines = [], Captures = [new NativeCapture {
                    Id = captureId, ImageLocation = "https://generated.invalid/image.png", Frame = new CoordinateFrame {
                        ImageRef = captureId, ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } }
                }] }] }] };
        store.SaveProject(project); return (store, store.LoadProject(project.Id)!);
    }
    [Fact]
    public void Headers_complete_before_body_and_never_serialize_into_HttpClient_buffer()
    {
        var (store, project) = Seed(); var content = new ProbeContent(new GeneratedStream(8), null);
        using var client = new HttpClient(new Handler(content));
        var result = new ImageResolver(store, cache, client).EnsureLocal(project, SurfaceId);
        Assert.Equal(0, content.SerializationAttempts); Assert.Equal(8, content.Body.TotalRead);
        Assert.True(content.Disposed); Assert.True(content.Body.Disposed);
        Assert.Equal(new byte[8], File.ReadAllBytes(result.Capture.ImageLocation));
    }
    [Fact]
    public void Declared_oversize_refuses_before_body_open_without_project_or_cache_publication()
    {
        var (store, project) = Seed(); var before = NativeJson.Save(project);
        var content = new ProbeContent(new GeneratedStream(8), ImageResolver.MaxBytes + 1);
        using var client = new HttpClient(new Handler(content));
        var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, cache, client).EnsureLocal(project, SurfaceId));
        Assert.Equal(ErrorCode.RejectedArchive, error.Error.Code);
        Assert.Equal(0, content.BodyOpens); Assert.Equal(0, content.Body.TotalRead); Assert.Equal(0, content.SerializationAttempts);
        Assert.True(content.Disposed); Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!)); Assert.Empty(Directory.GetFiles(cache));
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Actual_byte_limit_refuses_unknown_or_understated_length(bool understated)
    {
        var (store, project) = Seed(); var before = NativeJson.Save(project);
        var content = new ProbeContent(new GeneratedStream(ImageResolver.MaxBytes * 2), understated ? 1 : null);
        using var client = new HttpClient(new Handler(content));
        var error = Assert.Throws<LeviathanException>(() => new ImageResolver(store, cache, client).EnsureLocal(project, SurfaceId));
        Assert.Equal(ErrorCode.RejectedArchive, error.Error.Code);
        Assert.InRange(content.Body.TotalRead, ImageResolver.MaxBytes + 1, ImageResolver.MaxBytes + 81920);
        Assert.True(content.Disposed); Assert.True(content.Body.Disposed);
        Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!)); Assert.Empty(Directory.GetFiles(cache));
    }
    [Fact]
    public void Client_shorter_deadline_covers_body_after_headers_and_releases_all_resources()
    {
        var (store, project) = Seed(); var before = NativeJson.Save(project);
        var content = new ProbeContent(new GeneratedStream(8, wait: true), null);
        using var client = new HttpClient(new Handler(content)) { Timeout = TimeSpan.FromMilliseconds(100) };
        Assert.ThrowsAny<OperationCanceledException>(() => new ImageResolver(store, cache, client).EnsureLocal(project, SurfaceId));
        Assert.True(content.Body.CancellationObserved); Assert.True(content.Disposed); Assert.True(content.Body.Disposed);
        Assert.Equal(before, NativeJson.Save(store.LoadProject(project.Id)!)); Assert.Empty(Directory.GetFiles(cache));
    }
    sealed class Handler(ProbeContent content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            content.Headers.ContentType = new("image/png");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
    sealed class ProbeContent(GeneratedStream body, long? declaredLength) : HttpContent
    {
        public GeneratedStream Body { get; } = body;
        public int SerializationAttempts { get; private set; }
        public int BodyOpens { get; private set; }
        public bool Disposed { get; private set; }
        protected override bool TryComputeLength(out long length) { length = declaredLength ?? 0; return declaredLength.HasValue; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            SerializationAttempts++;
            return Task.FromException(new InvalidOperationException("Generated control detected eager HTTP buffering before byte admission."));
        }
        protected override Task<Stream> CreateContentReadStreamAsync() { BodyOpens++; return Task.FromResult<Stream>(Body); }
        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => CreateContentReadStreamAsync();
        protected override void Dispose(bool disposing) { Disposed = true; if (disposing) Body.Dispose(); base.Dispose(disposing); }
    }
    sealed class GeneratedStream(long length, bool wait = false) : Stream
    {
        public long TotalRead { get; private set; }
        public bool Disposed { get; private set; }
        public bool CancellationObserved { get; private set; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (wait)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                    throw new InvalidOperationException("Generated slow-body deadline was not cancelled."); }
                catch (OperationCanceledException) { CancellationObserved = true; throw; }
            }
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(buffer.Length, length - TotalRead); buffer.Span[..count].Clear(); TotalRead += count; return count;
        }
        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).GetAwaiter().GetResult();
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => length; public override long Position { get => TotalRead; set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    public void Dispose() => Directory.Delete(cache, recursive: true);
}
