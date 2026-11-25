using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class ImageTargetIdentityTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lt-image-target-").FullName;
    static EntityId Id(EntityKind kind, string suffix) => new(kind, suffix);
    readonly EntityId selected = Id(EntityKind.Surface, "selected");
    string Cache => Path.Combine(root, "cache");
    byte[] Png()
    {
        using var bitmap = new SKBitmap(32, 24);
        using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black }; canvas.DrawRect(3, 8, 24, 4, paint);
        using var image = SKImage.FromBitmap(bitmap); using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
    (LocalStore Store, NativeProject Project, string File, string Image, byte[] Bytes) Seed(string mode, bool remote)
    {
        var bytes = Png(); var image = Path.Combine(root, "generated.png"); File.WriteAllBytes(image, bytes);
        NativeCapture Capture(string suffix) => new() { Id = Id(EntityKind.Capture, suffix),
            ImageLocation = remote ? "https://generated.invalid/image.png" : image, WidthPx = 32, HeightPx = 24,
            Frame = new CoordinateFrame { ImageRef = Id(EntityKind.Capture, suffix), ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" } } };
        NativeSurface Surface(string suffix) => new() { Id = Id(EntityKind.Surface, suffix), Kind = "generated",
            Captures = [Capture(suffix)], Regions = [], Lines = [] };
        var first = Surface("selected"); var other = Surface("other") with { Kind = "OTHER EVIDENCE α\u0313😀" };
        if (mode.StartsWith("surface", StringComparison.Ordinal)) other = other with { Id = selected };
        if (mode == "capture-local") first = first with { Captures = [first.Captures[0], first.Captures[0] with { ImageLocation = "OTHER CAPTURE EVIDENCE" }] };
        if (mode == "capture-global") other = other with { Captures = [other.Captures[0] with { Id = first.Captures[0].Id }] };
        if (mode == "healthy-multiple-captures") first = first with { Captures = [.. first.Captures, Capture("secondary")] };
        var objects = new List<NativeObject> { new() { Id = Id(EntityKind.PhysicalObject, "first"), Surfaces = [first] } };
        if (mode == "surface-local") objects[0] = objects[0] with { Surfaces = [first, other] };
        else objects.Add(new NativeObject { Id = Id(EntityKind.PhysicalObject, "second"), Surfaces = [other] });
        if (mode == "unrelated-duplicates") objects[1] = objects[1] with { Surfaces = [other, other with { Kind = "SECOND UNRELATED EVIDENCE" }] };
        var project = new NativeProject { Id = Id(EntityKind.Collection, "generated"), Name = "Generated identity", Objects = objects };
        var file = Path.Combine(root, "generated.db"); var store = new LocalStore(file); store.SaveProject(project);
        return (store, store.LoadProject(project.Id)!, file, image, bytes);
    }
    static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    void Proof(string mode, string action, byte[] before, byte[] after, NativeProject old, NativeProject current, int calls, Exception? error)
    {
        var output = Environment.GetEnvironmentVariable("IMAGE_TARGET_IDENTITY_PROOF_OUT"); if (string.IsNullOrEmpty(output)) return;
        var directory = Directory.CreateDirectory(Path.Combine(output, mode + "-" + action)).FullName;
        void Write(string name, byte[] bytes) { using var stream = new FileStream(Path.Combine(directory, name), FileMode.CreateNew); stream.Write(bytes); }
        Write("before.db", before); Write("after.db", after);
        Write("before.native.json", System.Text.Encoding.UTF8.GetBytes(NativeJson.Save(old)));
        Write("after.native.json", System.Text.Encoding.UTF8.GetBytes(NativeJson.Save(current)));
        Write("receipt.json", JsonSerializer.SerializeToUtf8Bytes(new { error = error?.GetType().Name, code = (error as LeviathanException)?.Error.Code.ToString(),
            beforeSha256 = Hash(before), afterSha256 = Hash(after), databaseUnchanged = before.AsSpan().SequenceEqual(after), httpCalls = calls,
            cacheFiles = Directory.Exists(Cache) ? Directory.GetFiles(Cache).Length : 0, versionBefore = old.Version, versionAfter = current.Version }));
    }
    public static TheoryData<string, string> AmbiguousCases
    {
        get
        {
            var result = new TheoryData<string, string>();
            foreach (var mode in new[] { "surface-local", "surface-global", "capture-local", "capture-global" })
                foreach (var action in new[] { "local", "remote", "layout" }) result.Add(mode, action);
            return result;
        }
    }
    [Theory, MemberData(nameof(AmbiguousCases))]
    public void Ambiguous_addressed_image_target_refuses_before_side_effects(string mode, string action)
    {
        var (store, project, file, image, bytes) = Seed(mode, action == "remote"); using (store)
        {
            var before = File.ReadAllBytes(file); var native = NativeJson.Save(project); var handler = new Handler(bytes); using var client = new HttpClient(handler);
            var error = Record.Exception(() =>
            {
                if (action == "layout") new LayoutService(store).Detect(project, selected);
                else new ImageResolver(store, Cache, client).EnsureLocal(project, selected);
            });
            var current = store.LoadProject(project.Id)!; var after = File.ReadAllBytes(file);
            Proof(mode, action, before, after, project, current, handler.Calls, error);
            Assert.True(error is LeviathanException, $"Expected typed refusal; actual={error?.GetType().Name ?? "success"}, databaseUnchanged={before.AsSpan().SequenceEqual(after)}, httpCalls={handler.Calls}");
            Assert.Equal(ErrorCode.StageContractViolation, ((LeviathanException)error!).Error.Code);
            Assert.Equal(before, after); Assert.Equal(native, NativeJson.Save(current)); Assert.Equal(0, handler.Calls);
            Assert.False(Directory.Exists(Cache)); Assert.Equal(bytes, File.ReadAllBytes(image));
        }
    }
    [Theory]
    [InlineData("local", "healthy-multiple-captures")] [InlineData("remote", "healthy-multiple-captures")] [InlineData("layout", "healthy-multiple-captures")]
    [InlineData("local", "unrelated-duplicates")] [InlineData("remote", "unrelated-duplicates")] [InlineData("layout", "unrelated-duplicates")]
    public void Unique_selected_target_preserves_other_page_and_distinct_secondary_capture(string action, string mode)
    {
        var (store, project, _, image, bytes) = Seed(mode, action == "remote"); using (store)
        {
            var other = project.Objects[1]; var captures = project.Objects[0].Surfaces[0].Captures;
            var handler = new Handler(bytes); using var client = new HttpClient(handler);
            var result = action == "layout" ? new LayoutService(store).Detect(project, selected).Project : new ImageResolver(store, Cache, client).EnsureLocal(project, selected).Project;
            Assert.Equal(JsonSerializer.Serialize(other), JsonSerializer.Serialize(result.Objects[1]));
            if (captures.Count > 1) Assert.Equal(captures[1], result.Objects[0].Surfaces[0].Captures[1]);
            Assert.Equal(bytes, File.ReadAllBytes(image));
            Assert.Equal(action == "remote" ? 1 : 0, handler.Calls);
            if (action == "layout") Assert.NotEmpty(result.Objects[0].Surfaces[0].Regions);
        }
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_surface_keeps_typed_InputMissing(bool layout)
    {
        var (store, project, file, _, _) = Seed("healthy", false); using (store)
        {
            var before = File.ReadAllBytes(file);
            var error = Assert.Throws<LeviathanException>(() =>
            {
                if (layout) new LayoutService(store).Detect(project, Id(EntityKind.Surface, "missing"));
                else new ImageResolver(store, Cache).EnsureLocal(project, Id(EntityKind.Surface, "missing"));
            });
            Assert.Equal(ErrorCode.InputMissing, error.Error.Code); Assert.Equal(before, File.ReadAllBytes(file));
        }
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_capture_keeps_typed_InputMissing(bool layout)
    {
        var (store, project, file, _, _) = Seed("healthy", false); using (store)
        {
            project = project with { Objects = [project.Objects[0] with { Surfaces = [project.Objects[0].Surfaces[0] with { Captures = [] }] }] };
            store.SaveProject(project); var before = File.ReadAllBytes(file);
            var error = Assert.Throws<LeviathanException>(() =>
            {
                if (layout) new LayoutService(store).Detect(project, selected);
                else new ImageResolver(store, Cache).EnsureLocal(project, selected);
            });
            Assert.Equal(ErrorCode.InputMissing, error.Error.Code); Assert.Equal(before, File.ReadAllBytes(file)); Assert.False(Directory.Exists(Cache));
        }
    }
    sealed class Handler(byte[] bytes) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++; var content = new ByteArrayContent(bytes); content.Headers.ContentType = new("image/png");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }
}
