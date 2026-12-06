using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Infrastructure;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class WorkspaceNeonArchiveTests
{
    [Fact]
    public void Archive_review_queue_creates_new_output_without_replacing_inputs()
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "Ἀρχή", "", "Λόγος.");
        var storePath = fixture.Command[1];
        var captureBytes = File.ReadAllBytes(fixture.ImagePath);
        var before = fixture.Project.Version;

        foreach (var input in new[] { storePath, fixture.ImagePath })
            Assert.Equal(1, Program.Main([.. fixture.Command, "--review-queue", input]));
        Assert.Equal(before, fixture.Project.Version);
        Assert.Equal(captureBytes, File.ReadAllBytes(fixture.ImagePath));

        var queue = Path.Combine(Path.GetDirectoryName(storePath)!, "queue.csv");
        Assert.Equal(0, Program.Main([.. fixture.Command, "--review-queue", queue]));
        var output = File.ReadAllBytes(queue);
        Assert.NotEmpty(output);
        Assert.Equal(1, Program.Main([.. fixture.Command, "--review-queue", queue]));
        Assert.Equal(output, File.ReadAllBytes(queue));
        Assert.Equal(before + 1, fixture.Project.Version);
        Assert.Empty(fixture.ReviewQueueStages);
    }

    [Fact]
    public void A_late_review_queue_collision_preserves_the_destination_and_identifies_the_saved_replay()
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "Ἀρχή", "", "Λόγος.");
        var before = fixture.Project;
        var folder = Path.GetDirectoryName(fixture.ImagePath)!;
        var target = Path.Combine(folder, "queue.csv");
        var occupied = "another writer's queue";
        var store = new BeforeSaveStore(fixture.Store, () =>
        {
            Assert.Single(fixture.ReviewQueueStages);
            Assert.False(File.Exists(target));
            File.WriteAllText(target, occupied);
        });

        var error = Assert.Throws<IOException>(() => fixture.Replay(before, store, "--review-queue", target));

        Assert.Contains("Archive replay completed with 3 verified lines in the workspace", error.Message, StringComparison.Ordinal);
        Assert.Contains("already exists", error.Message, StringComparison.Ordinal);
        Assert.Equal(occupied, File.ReadAllText(target));
        Assert.Empty(fixture.ReviewQueueStages);
        var committed = fixture.Project;
        Assert.Equal(before.Version + 1, committed.Version);
        Assert.Equal(new[] { "Ἀρχή", "", "Λόγος." }, fixture.Page.Revisions.Select(row => row.Text));

        var retry = Path.Combine(folder, "retry.csv");
        Assert.Equal(0, Program.Main([.. fixture.Command, "--review-queue", retry]));
        Assert.Contains("Λόγος.", File.ReadAllText(retry), StringComparison.Ordinal);
        Assert.Equal(occupied, File.ReadAllText(target));
        fixture.AssertSame(committed);
        Assert.Empty(fixture.ReviewQueueStages);
    }

    [Fact]
    public void A_failed_archive_verification_leaves_neither_a_review_queue_nor_staging_file()
    {
        using var fixture = new Workspace();
        fixture.Archive("first", 0, "ἀρχή");
        var before = fixture.Project;
        var target = Path.Combine(Path.GetDirectoryName(fixture.ImagePath)!, "queue.csv");

        Assert.Throws<InvalidDataException>(() => fixture.Replay(before, null, "--review-queue", target));

        fixture.AssertSame(before);
        Assert.False(File.Exists(target));
        Assert.Empty(fixture.ReviewQueueStages);
    }

    [Fact]
    public void Archive_replay_appends_exact_L0_and_preserves_edited_layers_on_retry()
    {
        using var fixture = new Workspace();
        fixture.Archive("first", 0, "Ἀρχή,", "");
        fixture.Archive("last", 2, "Λόγος\u0345.");
        var registered = fixture.Page;
        var unplaced = registered.Lines[0] with { Id = new(EntityKind.Line, "without-geometry"), Polygon = [], Baseline = [] };
        fixture.SavePage(registered with { Lines = [.. registered.Lines, unplaced] });
        var lineId = fixture.Page.Lines[0].Id;
        fixture.Append(lineId, TextLayer.L0RawRecognition, "old machine text", new AgentRef
        {
            Id = "old-model", IsModel = true, ModelIdentity = "old-model@1",
        });
        var l1 = fixture.Append(lineId, TextLayer.L1Diplomatic, "reviewed text");
        var l2 = fixture.Append(lineId, TextLayer.L2Editorial, "editorial text");
        var original = fixture.Page;
        long beforeVersion = fixture.Project.Version;

        Assert.Equal(0, Program.Main(fixture.Command));
        var after = fixture.Page;
        Assert.Equal(beforeVersion + 1, fixture.Project.Version);
        Assert.Equal(original.Lines.Select(line => line.Id), after.Lines.Select(line => line.Id));
        Assert.Equal(l1.Id, after.Lines[0].DiplomaticRevisionId);
        Assert.Equal(original.Revisions.Select(ContractJson.ToJson),
            after.Revisions.Take(original.Revisions.Count).Select(ContractJson.ToJson));
        Assert.Contains(after.Revisions, revision => revision.Id == l2.Id);
        var added = after.Revisions.Skip(original.Revisions.Count).ToArray();
        Assert.Equal(new[] { "Ἀρχή,", "", "Λόγος\u0345." }, added.Select(row => row.Text));
        Assert.Equal(registered.Lines.Select(line => line.Id), added.Select(row => row.ScopeId));
        Assert.DoesNotContain(added, row => row.ScopeId == unplaced.Id);
        Assert.All(added, row =>
        {
            Assert.Equal(TextLayer.L0RawRecognition, row.Layer);
            Assert.True(row.Author.IsModel);
            Assert.Equal("gemini-4-neon@greek-lines-v1-google", row.Author.ModelIdentity);
            Assert.True(row.Confidence.IsNone);
        });

        var fullProject = ContractJson.ToJson(fixture.Project);
        fixture.Archive("duplicate-identical", 2, "Λόγος\u0345.");
        Assert.Equal(0, Program.Main(fixture.Command));
        Assert.Equal(fullProject, ContractJson.ToJson(fixture.Project));
        Assert.Equal(beforeVersion + 1, fixture.Project.Version);
    }

    [Fact]
    public void A_missing_or_conflicting_last_batch_leaves_even_the_verified_prefix_unwritten()
    {
        using var fixture = new Workspace();
        fixture.Archive("first", 0, "ἀρχή", "καί");
        var before = fixture.Project;
        Assert.Throws<InvalidDataException>(() => fixture.Replay(before));
        fixture.AssertSame(before);

        fixture.Archive("last", 2, "λόγος");
        fixture.Archive("disagreement", 2, "λογος");
        var conflict = Assert.Throws<InvalidDataException>(() => fixture.Replay(before));
        Assert.Contains("Conflicting", conflict.Message, StringComparison.Ordinal);
        fixture.AssertSame(before);
        Assert.Equal(1, Program.Main([.. fixture.Command, "--model", GeminiNeonSettings.ModelId]));
        Assert.Equal(1, Program.Main([.. fixture.Command, "--package", "missing-package"]));
        fixture.AssertSame(before);
    }

    [Theory]
    [InlineData("λόγος")]
    [InlineData("και\u0301")]
    public void Complete_partitions_with_different_raw_readings_fail_before_saving(string alternate)
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "ἀρχή", "καί", "τέλος");
        fixture.Archive("left", 0, "ἀρχή", alternate);
        fixture.Archive("tail", 2, "τέλος");
        var before = fixture.Project;

        var error = Assert.Throws<InvalidDataException>(() => fixture.Replay(before));

        Assert.Contains("Conflicting saved Neon partitions at row 2", error.Message, StringComparison.Ordinal);
        fixture.AssertSame(before);
    }

    [Fact]
    public void An_equivalent_new_partition_keeps_the_same_revisions_and_project_version()
    {
        using var fixture = new Workspace();
        fixture.Archive("left", 0, "ἀρχή", "καί");
        fixture.Archive("tail", 2, "τέλος");
        var before = fixture.Project;
        fixture.Replay(before);
        var first = fixture.Project;
        Assert.Equal(before.Version + 1, first.Version);
        Assert.Equal(3, fixture.Page.Revisions.Count);

        fixture.Archive("whole", 0, "ἀρχή", "καί", "τέλος");
        fixture.Replay(first);

        fixture.AssertSame(first);
    }

    [Fact]
    public void A_differing_batch_outside_every_complete_partition_does_not_prevent_replay()
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "ἀρχή", "καί", "τέλος");
        fixture.Archive("unusable-prefix", 0, "λόγος");

        fixture.Replay(fixture.Project);

        Assert.Equal(new[] { "ἀρχή", "καί", "τέλος" }, fixture.Page.Revisions.Select(row => row.Text));
    }

    [Fact]
    public void The_archive_flag_cannot_fall_through_to_a_live_recognition_command()
    {
        using var errors = new StringWriter();
        var previous = Console.Error;
        try
        {
            Console.SetError(errors);
            Assert.Equal(1, Program.Main(["image", "ocr", "page.png", "output.json", "--neon-archive", "archive"]));
            Assert.Contains("Use --neon-archive with recognize surface", errors.ToString(), StringComparison.Ordinal);
        }
        finally { Console.SetError(previous); }
    }

    [Fact]
    public void Reordered_geometry_and_a_pixel_equivalent_capture_with_different_source_bytes_fail_closed()
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "α", "β", "γ");
        var sample = fixture.Page;
        fixture.SavePage(sample with { Lines = [sample.Lines[1], sample.Lines[0], sample.Lines[2]] });
        var reordered = fixture.Project;
        Assert.Throws<InvalidDataException>(() => fixture.Replay(reordered));
        fixture.AssertSame(reordered);

        using (var stream = File.Open(fixture.ImagePath, FileMode.Append)) stream.WriteByte(0);
        var updatedCapture = sample.Captures[0] with
        {
            Frame = sample.Captures[0].Frame! with { ImageChecksum = fixture.ImageChecksum() },
        };
        fixture.SavePage(sample with { Captures = [updatedCapture] });
        var renamedSource = fixture.Project;
        var sourceError = Assert.Throws<InvalidDataException>(() => fixture.Replay(renamedSource));
        Assert.Contains("exact capture", sourceError.Message, StringComparison.Ordinal);
        fixture.AssertSame(renamedSource);
    }

    [Fact]
    public void Concurrent_edit_is_preserved_when_archive_replay_hits_the_store_version_check()
    {
        using var fixture = new Workspace();
        fixture.Archive("whole", 0, "ἀρχή", "καί", "λόγος");
        var snapshot = fixture.Project;
        var lineId = fixture.Page.Lines[0].Id;
        var concurrent = new BeforeSaveStore(fixture.Store,
            () => fixture.Append(lineId, TextLayer.L1Diplomatic, "parallel edit"));
        var error = Assert.Throws<LeviathanException>(() => fixture.Replay(snapshot, concurrent));
        Assert.Equal(ErrorCode.RevisionConflict, error.Error.Code);
        var revision = Assert.Single(fixture.Page.Revisions);
        Assert.Equal("parallel edit", revision.Text);
        Assert.Equal(revision.Id, fixture.Page.Lines[0].DiplomaticRevisionId);
        Assert.Equal(snapshot.Version + 1, fixture.Project.Version);
    }

    [Fact]
    public void Banded_capture_mutation_is_refused_before_completing_the_batch()
    {
        using var fixture = new Workspace();
        const int side = 5001;
        string local = Path.ChangeExtension(fixture.ImagePath, ".jpg");
        using (var large = new SKBitmap(side, side))
        {
            large.Erase(SKColors.White);
            using var jpeg = large.Encode(SKEncodedImageFormat.Jpeg, 75);
            File.WriteAllBytes(local, jpeg.ToArray());
        }
        Checksum checksum;
        using (var stream = File.OpenRead(local)) checksum = ImageDecoder.ChecksumOf(stream);
        var surface = fixture.Page;
        var capture = surface.Captures[0] with
        {
            ImageLocation = local, WidthPx = side, HeightPx = side,
            Frame = surface.Captures[0].Frame! with { ImageChecksum = checksum },
        };
        fixture.SavePage(surface with { Captures = [capture] });
        var snapshot = fixture.Project;
        using var model = new MutatingImageBatch(local);

        var error = Assert.Throws<InvalidDataException>(() => new RecognitionPipeline(fixture.Store).Run(snapshot, surface.Id,
            new RecognitionPipeline.Options { Package = model, ExpectedCaptureChecksum = checksum }));

        Assert.Contains("changed during archive replay", error.Message, StringComparison.Ordinal);
        Assert.Equal(3, model.CropsAdded);
        fixture.AssertSame(snapshot);
    }

    private sealed class MutatingImageBatch(string imagePath) : IOcrLineModel, IOcrLineBatch
    {
        public int CropsAdded { get; private set; }
        public string ModelName => "generated";
        public string DeclaredName => ModelName;
        public string? Attribution => null;
        public string InputContractHash => "generated";
        public string TransformDescription => "generated";
        public string Version(string legacyFallback) => legacyFallback;
        public void RequireStandardGeometry() { }
        public void Dispose() { }
        public IOcrLineBatch StartBatch(CancellationToken cancellation = default) => this;
        public IReadOnlyList<RecognitionResult> Complete() => throw new InvalidOperationException("The changed source must fail first.");

        public void Add(SKBitmap crop)
        {
            if (++CropsAdded != 1) return;
            using var stream = File.Open(imagePath, FileMode.Append);
            stream.WriteByte(0);
        }
    }

    private sealed class BeforeSaveStore(LocalStore store, Action onSave) : IProjectStore
    {
        public long SaveProject(NativeProject project)
        {
            onSave();
            return store.SaveProject(project);
        }

        public NativeProject? LoadProject(EntityId id) => store.LoadProject(id);
        public IReadOnlyList<(EntityId Id, string Name)> ListProjects() => store.ListProjects();
    }

    private sealed class Workspace : IDisposable
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("lt-workspace-neon-");
        private readonly EntityId _projectId;
        private readonly EntityId _surfaceId;
        private readonly string _layout;
        private readonly string[] _crops;
        private static readonly int[][] Boxes = [[2, 2, 39, 17], [2, 22, 39, 37], [2, 42, 39, 57]];
        public LocalStore Store { get; }
        public NativeProject Project => Store.LoadProject(_projectId)!;
        public NativeSurface Page => Project.Objects[0].Surfaces[0];
        public string ImagePath => Path.Combine(_root.FullName, "page.png");
        public IEnumerable<FileInfo> ReviewQueueStages => _root.EnumerateFiles(".lt-review-queue-*.tmp");
        private string StorePath => Path.Combine(_root.FullName, "proof.db");
        private string[] Options => ["--neon-archive", _root.FullName];
        public string[] Command => ["--store", StorePath, "recognize", "surface", _projectId.ToString(), _surfaceId.ToString(), .. Options];

        public Workspace()
        {
            using var bitmap = new SKBitmap(40, 62);
            bitmap.Erase(SKColors.White);
            for (int i = 0; i < Boxes.Length; i++) bitmap.SetPixel(6 + i, 6 + i * 20, SKColors.Black);
            using var image = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(ImagePath, image.ToArray());
            _layout = Path.Combine(_root.FullName, "page.xml");
            var lines = Boxes.Select((box, i) => $"""
                <TextLine id="l{i}"><Coords points="{box[0]},{box[1]} {box[2]},{box[1]} {box[2]},{box[3]} {box[0]},{box[3]}"/></TextLine>
                """);
            File.WriteAllText(_layout, $"""
                <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
                  <Page imageFilename="page.png" imageWidth="40" imageHeight="62">
                    <TextRegion id="body"><Coords points="0,0 40,0 40,62 0,62"/>{string.Concat(lines)}</TextRegion>
                  </Page>
                </PcGts>
                """);
            Store = new LocalStore(StorePath);
            var projects = new ProjectService(Store);
            _projectId = projects.Create("Archive replay test").Id;
            _surfaceId = new InterchangeService(projects).ImportPage(Project, _layout).Imported.Surfaces[0].Id;
            using var decoded = ImageDecoder.Decode(ImagePath);
            _crops = Page.Lines.Select(line =>
            {
                using var crop = LineCropper.Extract(decoded.Bitmap,
                    line.Polygon.Select(point => new SKPoint((float)point.X, (float)point.Y)).ToArray(),
                    GeminiNeonRecognizer.OpticalPolygonCrop).Bitmap;
                return Hash(GeminiNeonRecognizer.EncodeOpticalCrop(crop));
            }).ToArray();
        }

        public Checksum ImageChecksum()
        {
            using var stream = File.OpenRead(ImagePath);
            return ImageDecoder.ChecksumOf(stream);
        }

        public void Archive(string name, int start, params string[] readings)
        {
            var rows = readings.Select((text, i) => new NeonOpticalArchive.Row(Boxes[start + i], text)).ToArray();
            var crops = _crops[start..(start + rows.Length)];
            string contract = GeminiNeonRecognizer.OpticalContractSha256(GeminiNeonSettings.Google);
            var batch = new NeonOpticalArchive.BatchReceipt(0, crops, GeminiNeonRecognizer.OpticalBatchSha256(contract, crops),
                Hash(JsonSerializer.SerializeToUtf8Bytes(rows, Json)), Usage: null);
            var receipt = new NeonOpticalArchive.Receipt(NeonOpticalArchive.Protocol, GeminiNeonSettings.Google,
                GeminiNeonSettings.ModelId, contract, ImageChecksum().Digest, Hash(File.ReadAllBytes(_layout)), [batch]);
            File.WriteAllBytes(Path.Combine(_root.FullName, name + NeonOpticalArchive.Suffix),
                JsonSerializer.SerializeToUtf8Bytes(new { type = "ocr", lines = rows, neonArchive = receipt }, Json));
        }

        public TextRevision Append(EntityId lineId, TextLayer layer, string text, AgentRef? author = null) =>
            new TranscriptionService(Store).AppendLineRevision(Project, lineId, layer, text,
                author ?? new AgentRef { Id = "human", IsModel = false }).Revision;

        public void SavePage(NativeSurface page)
        {
            var project = Project;
            Store.SaveProject(project with { Objects = [project.Objects[0] with { Surfaces = [page] }] });
        }

        public void Replay(NativeProject snapshot, IProjectStore? store = null, params string[] options) =>
            NeonBatchPreviewCommand.ReplayWorkspace(store ?? Store, snapshot, _surfaceId, [.. Options, .. options]);

        public void AssertSame(NativeProject expected)
        {
            Assert.Equal(expected.Version, Project.Version);
            Assert.Equal(ContractJson.ToJson(expected), ContractJson.ToJson(Project));
        }

        public void Dispose()
        {
            Store.Dispose();
            _root.Delete(recursive: true);
        }

        private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    }
}
