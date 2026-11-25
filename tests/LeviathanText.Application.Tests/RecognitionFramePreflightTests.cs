using System.Net;
using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application.Tests;

public sealed class RecognitionFramePreflightTests
{
    [Theory]
    [InlineData("secondary", false)]
    [InlineData("secondary", true)]
    [InlineData("unplaced", false)]
    [InlineData("unresolved", false)]
    [InlineData("legacy-carrier", false)]
    public void Refuses_placed_geometry_from_other_or_unknown_frames_before_side_effects(string scenario, bool remote)
    {
        using var paths = new GeneratedPaths();
        var project = MakeProject(paths, scenario, remote);
        var surface = project.Objects[0].Surfaces[0];
        var store = new NoStore();
        using var transport = new NoTransport();
        using var http = new HttpClient(transport);
        int labelCalls = 0, modelCalls = 0;
        var options = new RecognitionPipeline.Options
        {
            LabelSetFactory = () => { labelCalls++; throw new ReachedLabelFactory(); },
            ModelFactory = () => { modelCalls++; throw new InvalidOperationException("No model admission."); },
        };
        var before = NativeJson.Save(project);
        var original = File.ReadAllBytes(paths.Image);
        var error = Assert.Throws<LeviathanException>(() =>
            new RecognitionPipeline(store, new ImageResolver(store, paths.Cache, http))
                .Run(project, surface.Id, options));
        Assert.Equal(ErrorCode.FrameUnregistered, error.Error.Code);
        Assert.Equal(surface.Lines[1].Id.ToString(), error.Error.Scope);
        Assert.Equal(0, labelCalls);
        Assert.Equal(0, modelCalls);
        Assert.Equal(0, transport.Calls);
        Assert.Equal(0, store.Calls);
        Assert.False(Directory.Exists(paths.Cache));
        Assert.Equal(before, NativeJson.Save(project));
        Assert.Equal(original, File.ReadAllBytes(paths.Image));
    }

    [Theory]
    [InlineData("primary")]
    [InlineData("derivative")]
    [InlineData("no-geometry")]
    public void Exact_primary_frame_or_no_usable_geometry_reaches_existing_label_admission(string scenario)
    {
        using var paths = new GeneratedPaths();
        var project = MakeProject(paths, scenario, remote: false);
        var before = NativeJson.Save(project);
        var store = new NoStore();
        var options = new RecognitionPipeline.Options
        {
            LabelSetFactory = () => throw new ReachedLabelFactory(),
            ModelFactory = () => throw new InvalidOperationException("No model admission."),
        };
        Assert.Throws<ReachedLabelFactory>(() => new RecognitionPipeline(store)
            .Run(project, project.Objects[0].Surfaces[0].Id, options));
        Assert.Equal(0, store.Calls);
        Assert.Equal(before, NativeJson.Save(project));
    }

    private static NativeProject MakeProject(GeneratedPaths paths, string scenario, bool remote)
    {
        var seed = SampleProjectBuilder.Build();
        var obj = seed.Objects[0];
        var surface = obj.Surfaces[0];
        var original = surface.Captures[0];
        var primaryFrame = scenario is "legacy-carrier" or "derivative"
            ? new EntityId(EntityKind.Derivative, "primary-frame") : original.Id;
        var secondaryId = new EntityId(EntityKind.Capture, "other-pixels");
        var secondaryFrame = new EntityId(EntityKind.Derivative, "secondary-frame");
        var primary = original with
        {
            ImageLocation = remote ? "https://generated.invalid/never-contact.png" : paths.Image,
            Frame = new CoordinateFrame { ImageRef = primaryFrame,
                ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "generated" } },
        };
        var secondary = primary with { Id = secondaryId, Frame = primary.Frame with { ImageRef = secondaryFrame } };
        var line = surface.Lines[0] with { FrameRef = primaryFrame, Polygon = [], Baseline = [new(0, 0), new(1, 1)] };
        var other = line with
        {
            Id = new(EntityKind.Line, "other"),
            FrameRef = scenario switch
            {
                "secondary" => secondaryFrame,
                "unplaced" or "no-geometry" => default,
                "unresolved" => new EntityId(EntityKind.Derivative, "missing"),
                "legacy-carrier" => original.Id,
                _ => primaryFrame,
            },
            Baseline = scenario == "no-geometry" ? [] : line.Baseline,
        };
        surface = surface with { Captures = [primary, secondary], Lines = [line, other] };
        return seed with { Objects = [obj with { Surfaces = [surface] }] };
    }

    private sealed class GeneratedPaths : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("lt-recognition-frame-");
        public string Image => Path.Combine(_dir.FullName, "before.png");
        public string Cache => Path.Combine(_dir.FullName, "cache");
        public GeneratedPaths() => File.WriteAllBytes(Image, [1, 2, 3, 4]); // No decode is admitted.
        public void Dispose() => _dir.Delete(recursive: true);
    }

    private sealed class ReachedLabelFactory : Exception;

    private sealed class NoStore : IProjectStore
    {
        public int Calls { get; private set; }
        public long SaveProject(NativeProject project) { Calls++; throw new InvalidOperationException("No store."); }
        public NativeProject? LoadProject(EntityId id) { Calls++; throw new InvalidOperationException("No store."); }
        public IReadOnlyList<(EntityId Id, string Name)> ListProjects() { Calls++; throw new InvalidOperationException("No store."); }
    }

    private sealed class NoTransport : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        }
    }
}
