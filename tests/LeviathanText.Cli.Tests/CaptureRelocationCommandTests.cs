using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Contracts.Serialization;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class CaptureRelocationCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lt-relocation-cli", Guid.NewGuid().ToString("N"));
    private static readonly EntityId ProjectId = new(EntityKind.Collection, "relocation-cli");
    private static readonly EntityId SurfaceId = new(EntityKind.Surface, "page");
    private string SourceStore => Path.Combine(_root, "source", "store.db");
    private string OldImages => Path.Combine(_root, "source", "images");
    private string MovedImages => Path.Combine(_root, "moved-images");

    [Fact]
    public void Restored_project_rebinds_moved_images_and_exports_original_text_geometry_and_bytes()
    {
        var original = Seed();
        var imageBytes = File.ReadAllBytes(Path.Combine(OldImages, "page.png"));
        var backup = Path.Combine(_root, "backup");
        var restoredStore = Path.Combine(_root, "restored", "store.db");
        Assert.Equal(0, Run(SourceStore, "backup", backup).Exit);
        Assert.Equal(0, Run(restoredStore, "restore", backup).Exit);
        Directory.Move(Path.Combine(_root, "restored", "images"), MovedImages);
        Directory.Delete(OldImages, true);

        var result = Run(restoredStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages);

        Assert.Equal(0, result.Exit);
        using var report = JsonDocument.Parse(result.Output);
        Assert.True(report.RootElement.GetProperty("Applied").GetBoolean());
        Assert.Single(report.RootElement.GetProperty("Captures").EnumerateArray());
        var restored = Load(restoredStore);
        Assert.Equal(original.Version + 1, restored.Version);
        var beforeObject = Assert.Single(original.Objects);
        var afterObject = Assert.Single(restored.Objects);
        var beforeSurface = Assert.Single(beforeObject.Surfaces);
        var afterSurface = Assert.Single(afterObject.Surfaces);
        var beforeCapture = Assert.Single(beforeSurface.Captures);
        var afterCapture = Assert.Single(afterSurface.Captures);
        Assert.Equal(ContractJson.ToJson(beforeCapture with { ImageLocation = Path.Combine(MovedImages, "page.png") }),
            ContractJson.ToJson(afterCapture));
        Assert.Equal(ContractJson.ToJson(beforeSurface with { Captures = afterSurface.Captures }),
            ContractJson.ToJson(afterSurface));
        Assert.Equal(beforeObject.Attachments.Count + 1, afterObject.Attachments.Count);
        Assert.Equal(JsonSerializer.Serialize(beforeObject.Attachments),
            JsonSerializer.Serialize(afterObject.Attachments.Take(beforeObject.Attachments.Count).ToArray()));
        var receipt = afterObject.Attachments[^1];
        Assert.Equal("capture-relocation", receipt.Role);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(receipt.Content))), receipt.Sha256);
        using var receiptJson = JsonDocument.Parse(receipt.Content);
        Assert.Equal("leviathan.capture-relocation.v1", receiptJson.RootElement.GetProperty("schema").GetString());
        Assert.Equal("recorded-sha256", receiptJson.RootElement.GetProperty("captures")[0].GetProperty("Verification").GetString());

        var diplomatic = Run(restoredStore, "export", "diplomatic", ProjectId.ToString(), SurfaceId.ToString());
        Assert.Equal(0, diplomatic.Exit);
        Assert.Contains("Ἐν ἀρχῇ", diplomatic.Output);
        var exportedPage = Run(restoredStore, "export", "page", ProjectId.ToString(), SurfaceId.ToString());
        Assert.Equal(0, exportedPage.Exit);
        Assert.Contains("4,4 36,4 36,20 4,20", exportedPage.Output);
        Assert.Contains("4,18 36,18", exportedPage.Output);
        Assert.Contains("Ἐν ἀρχῇ", exportedPage.Output);

        var bundlePath = Path.Combine(_root, "relocated.zip");
        Assert.Equal(0, Run(restoredStore, "export", "bundle", ProjectId.ToString(), bundlePath, "--images").Exit);
        using var bundle = ZipFile.OpenRead(bundlePath);
        var image = Assert.Single(bundle.Entries, entry => entry.FullName.StartsWith("images/", StringComparison.Ordinal));
        using var imageStream = image.Open();
        using var copy = new MemoryStream();
        imageStream.CopyTo(copy);
        Assert.Equal(imageBytes, copy.ToArray());
        using var projectReader = new StreamReader(bundle.GetEntry("project.json")!.Open());
        Assert.Equal(NativeJson.Save(restored), NativeJson.Save(NativeJson.Load(projectReader.ReadToEnd())));
    }

    [Fact]
    public void Dry_run_verifies_the_moved_tree_without_changing_project_or_receipts()
    {
        var original = Seed();
        Directory.Move(OldImages, MovedImages);

        var result = Run(SourceStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--dry-run");

        Assert.Equal(0, result.Exit);
        using var report = JsonDocument.Parse(result.Output);
        Assert.False(report.RootElement.GetProperty("Applied").GetBoolean());
        Assert.Single(report.RootElement.GetProperty("Captures").EnumerateArray());
        Assert.Equal(NativeJson.Save(original), NativeJson.Save(Load(SourceStore)));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData("  ", true)]
    public void Unavailable_location_preserves_native_value_and_allows_verified_sibling(string? location, bool dryRun)
    {
        var seeded = Seed();
        var obj = Assert.Single(seeded.Objects);
        var surface = Assert.Single(obj.Surfaces);
        var known = Assert.Single(surface.Captures);
        var unavailableId = new EntityId(EntityKind.Capture, "generated-unavailable");
        var unavailable = known with { Id = unavailableId, ImageLocation = location!,
            Frame = known.Frame with { ImageRef = unavailableId } };
        using (var writer = LocalStore.OpenExisting(SourceStore))
            writer.SaveProject(seeded with { Objects = [obj with { Surfaces = [surface with { Captures = [unavailable, known] }] }] });
        var before = Load(SourceStore);
        Directory.Move(OldImages, MovedImages);
        var moved = Path.Combine(MovedImages, "page.png");
        var image = File.ReadAllBytes(moved);
        var beforeDatabase = File.ReadAllBytes(SourceStore);

        var arguments = new List<string> { "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages };
        if (dryRun) arguments.Add("--dry-run");
        var result = Run(SourceStore, arguments.ToArray());
        Assert.Equal(0, result.Exit);
        using var report = JsonDocument.Parse(result.Output);
        Assert.Equal(!dryRun, report.RootElement.GetProperty("Applied").GetBoolean());
        var entry = Assert.Single(report.RootElement.GetProperty("Captures").EnumerateArray());
        Assert.Equal(known.Id.ToString(), entry.GetProperty("CaptureId").GetString());
        var after = Load(SourceStore);
        Assert.Equal(image, File.ReadAllBytes(moved));
        if (dryRun)
        {
            Assert.Equal(beforeDatabase, File.ReadAllBytes(SourceStore));
            Assert.Equal(NativeJson.Save(before), NativeJson.Save(after));
            return;
        }
        var afterObject = Assert.Single(after.Objects);
        Assert.Equal(before.Version + 1, after.Version);
        var afterSurface = Assert.Single(afterObject.Surfaces);
        Assert.Equal(ContractJson.ToJson(unavailable), ContractJson.ToJson(afterSurface.Captures[0]));
        Assert.Equal(ContractJson.ToJson(known with { ImageLocation = moved }), ContractJson.ToJson(afterSurface.Captures[1]));
        var receipt = afterObject.Attachments[^1];
        using var receiptDocument = JsonDocument.Parse(receipt.Content);
        var recorded = Assert.Single(receiptDocument.RootElement.GetProperty("captures").EnumerateArray());
        Assert.Equal(known.Id.ToString(), recorded.GetProperty("CaptureId").GetString());
        Assert.Equal(NativeJson.Save(before), NativeJson.Save(after with
        {
            Version = before.Version,
            Objects = [afterObject with
            {
                Attachments = afterObject.Attachments.Take(obj.Attachments.Count).ToArray(),
                Surfaces = [afterSurface with { Captures = before.Objects[0].Surfaces[0].Captures }],
            }],
        }));
    }

    [Fact]
    public void Missing_store_dry_run_does_not_create_a_store_or_its_directory()
    {
        Directory.CreateDirectory(MovedImages);
        var missingStore = Path.Combine(_root, "missing-store", "store.db");

        Assert.Equal(1, Run(missingStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--dry-run").Exit);

        Assert.False(File.Exists(missingStore));
        Assert.False(Directory.Exists(Path.GetDirectoryName(missingStore)));
    }

    [Fact]
    public void Empty_existing_file_dry_run_does_not_initialize_a_database()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(MovedImages);
        var emptyStore = Path.Combine(_root, "empty.db");
        File.WriteAllBytes(emptyStore, []);

        Assert.Equal(2, Run(emptyStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--dry-run").Exit);

        Assert.Empty(File.ReadAllBytes(emptyStore));
    }

    [Fact]
    public void Dry_run_does_not_upgrade_an_actual_legacy_store()
    {
        var original = Seed();
        Directory.Move(OldImages, MovedImages);
        var legacyStore = Path.Combine(_root, "legacy.db");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = legacyStore, Pooling = false,
        }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE projects (id TEXT PRIMARY KEY, name TEXT NOT NULL, contract_version TEXT NOT NULL, json TEXT NOT NULL);
                PRAGMA user_version = 1;
                INSERT INTO projects (id, name, contract_version, json) VALUES ($id, $name, $contract, $json);
                """;
            command.Parameters.AddWithValue("$id", ProjectId.ToString());
            command.Parameters.AddWithValue("$name", original.Name);
            command.Parameters.AddWithValue("$contract", ContractVersion.Current);
            command.Parameters.AddWithValue("$json", NativeJson.Save(original));
            command.ExecuteNonQuery();
        }
        var before = File.ReadAllBytes(legacyStore);

        Assert.Equal(2, Run(legacyStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--dry-run").Exit);

        Assert.Equal(before, File.ReadAllBytes(legacyStore));
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--dry-run=true")]
    [InlineData("--dry-run --extra")]
    public void Malformed_flags_fail_before_creating_a_store(string flags)
    {
        var missingStore = Path.Combine(_root, "missing-store", "store.db");
        string[] arguments = ["migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, .. flags.Split(' ')];

        Assert.Equal(1, Run(missingStore, arguments).Exit);

        Assert.False(File.Exists(missingStore));
        Assert.False(Directory.Exists(Path.GetDirectoryName(missingStore)));
    }

    [Theory]
    [InlineData("object", false)]
    [InlineData("object", true)]
    [InlineData("surface", false)]
    [InlineData("surface", true)]
    [InlineData("capture", false)]
    [InlineData("capture", true)]
    public void Selected_duplicate_identity_refuses_without_changing_database_or_images(string identity, bool dryRun)
    {
        var seeded = Seed();
        var target = Assert.Single(seeded.Objects);
        var page = Assert.Single(target.Surfaces);
        var capture = Assert.Single(page.Captures);
        var otherObjectId = new EntityId(EntityKind.PhysicalObject, "other");
        var otherSurfaceId = new EntityId(EntityKind.Surface, "other");
        var otherCaptureId = new EntityId(EntityKind.Capture, "other");
        var otherPage = page with
        {
            Id = identity == "surface" ? page.Id : otherSurfaceId,
            Captures = [capture with
            {
                Id = identity == "capture" ? capture.Id : otherCaptureId,
                ImageLocation = "https://example.test/unselected.png",
            }],
            Lines = [], Regions = [], Revisions = [],
        };
        var other = target with
        {
            Id = identity == "object" ? target.Id : otherObjectId,
            Surfaces = [otherPage],
        };
        using (var store = new LocalStore(SourceStore))
            store.SaveProject(seeded with { Objects = [target, other] });
        var nativeBefore = NativeJson.Save(Load(SourceStore));
        var dbBefore = File.ReadAllBytes(SourceStore);
        Directory.CreateDirectory(MovedImages);
        var originalPath = Path.Combine(OldImages, "page.png");
        var movedPath = Path.Combine(MovedImages, "page.png");
        File.Copy(originalPath, movedPath);
        var imageBefore = File.ReadAllBytes(originalPath);

        string[] arguments = ["migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages,
            .. (dryRun ? new[] { "--dry-run" } : Array.Empty<string>())];
        var result = Run(SourceStore, arguments);

        Assert.Equal(2, result.Exit);
        Assert.Empty(result.Output);
        Assert.Contains($"Selected relocation {identity} identity is ambiguous", result.Error);
        Assert.Equal(dbBefore, File.ReadAllBytes(SourceStore));
        Assert.Equal(nativeBefore, NativeJson.Save(Load(SourceStore)));
        Assert.Equal(imageBefore, File.ReadAllBytes(originalPath));
        Assert.Equal(imageBefore, File.ReadAllBytes(movedPath));
    }

    [Fact]
    public void Unselected_duplicates_are_preserved_during_valid_relocation()
    {
        var seeded = Seed();
        var target = Assert.Single(seeded.Objects);
        var page = Assert.Single(target.Surfaces);
        var capture = Assert.Single(page.Captures);
        var otherId = new EntityId(EntityKind.Capture, "remote");
        var other = target with
        {
            Id = new(EntityKind.PhysicalObject, "remote"),
            Surfaces = [page with
            {
                Id = new(EntityKind.Surface, "remote"),
                Captures = [capture with
                {
                    Id = otherId,
                    Frame = capture.Frame with { ImageRef = otherId },
                    ImageLocation = "https://example.test/unselected.png",
                }],
                Lines = [], Regions = [], Revisions = [],
            }],
        };
        using (var store = new LocalStore(SourceStore))
            store.SaveProject(seeded with { Objects = [other, target, other] });
        var before = Load(SourceStore);
        Directory.Move(OldImages, MovedImages);

        var result = Run(SourceStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages);

        Assert.Equal(0, result.Exit);
        var saved = Load(SourceStore);
        Assert.Equal(before.Version + 1, saved.Version);
        Assert.Equal(ContractJson.ToJson(before.Objects[0]), ContractJson.ToJson(saved.Objects[0]));
        Assert.Equal(ContractJson.ToJson(before.Objects[2]), ContractJson.ToJson(saved.Objects[2]));
        Assert.Equal(Path.Combine(MovedImages, "page.png"), saved.Objects[1].Surfaces[0].Captures[0].ImageLocation);
        Assert.Single(saved.Objects[1].Attachments, item => item.Role == "capture-relocation");
    }

    private const string LegacyRelative = "source/images/page.png";

    private NativeProject MakeCaptureRelative(bool knownChecksum)
    {
        var seeded = Seed();
        var obj = seeded.Objects[0];
        var surface = obj.Surfaces[0];
        var capture = surface.Captures[0];
        var next = capture with
        {
            ImageLocation = LegacyRelative,
            Frame = knownChecksum ? capture.Frame : capture.Frame with
            {
                ImageChecksum = new Checksum { Algorithm = "unavailable", Digest = "pending" },
            },
        };
        using var store = new LocalStore(SourceStore);
        store.SaveProject(seeded with { Objects = [obj with { Surfaces = [surface with { Captures = [next] }] }] });
        return store.LoadProject(ProjectId)!;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Explicit_relative_base_rebinds_a_recorded_capture_and_keeps_its_literal_evidence(bool hideOldRoot)
    {
        var before = MakeCaptureRelative(knownChecksum: true);
        var oldImage = Path.Combine(OldImages, "page.png");
        var png = File.ReadAllBytes(oldImage);
        Directory.CreateDirectory(MovedImages);
        var movedImage = Path.Combine(MovedImages, "page.png");
        File.WriteAllBytes(movedImage, png);
        if (hideOldRoot) Directory.Delete(OldImages, true);
        var database = File.ReadAllBytes(SourceStore);
        string[] arguments = ["migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--relative-base", _root];

        var defaultRun = Run(SourceStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--dry-run");
        using var defaultPlan = JsonDocument.Parse(defaultRun.Output);
        Assert.Empty(defaultPlan.RootElement.GetProperty("Captures").EnumerateArray());
        var dry = Run(SourceStore, [.. arguments, "--dry-run"]);
        Assert.Equal(0, dry.Exit);
        using var plan = JsonDocument.Parse(dry.Output);
        var entry = Assert.Single(plan.RootElement.GetProperty("Captures").EnumerateArray());
        Assert.Equal(LegacyRelative, entry.GetProperty("PreviousLocation").GetString());
        Assert.Equal(movedImage, entry.GetProperty("Location").GetString());
        Assert.Equal(database, File.ReadAllBytes(SourceStore));

        Assert.Equal(0, Run(SourceStore, arguments).Exit);
        var after = Load(SourceStore);
        Assert.Equal(before.Version + 1, after.Version);
        var beforeCapture = before.Objects[0].Surfaces[0].Captures[0];
        Assert.Equal(ContractJson.ToJson(beforeCapture with { ImageLocation = movedImage }),
            ContractJson.ToJson(after.Objects[0].Surfaces[0].Captures[0]));
        var receipt = Assert.Single(after.Objects[0].Attachments, item => item.Role == "capture-relocation");
        using var receiptJson = JsonDocument.Parse(receipt.Content);
        Assert.Equal("leviathan.capture-relocation.v2", receiptJson.RootElement.GetProperty("schema").GetString());
        Assert.Equal(_root, receiptJson.RootElement.GetProperty("relativeBase").GetString());
        Assert.Equal(png, File.ReadAllBytes(movedImage));
        if (!hideOldRoot) Assert.Equal(png, File.ReadAllBytes(oldImage));
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("wrong-source")]
    [InlineData("wrong-destination")]
    public void Selected_relative_capture_without_exact_identity_refuses_atomically(string mode)
    {
        var before = MakeCaptureRelative(knownChecksum: mode != "unavailable");
        Directory.CreateDirectory(MovedImages);
        var oldImage = Path.Combine(OldImages, "page.png");
        var newImage = Path.Combine(MovedImages, "page.png");
        File.Copy(oldImage, newImage);
        if (mode == "wrong-source") File.WriteAllBytes(oldImage, [1, 2, 3]);
        if (mode == "wrong-destination") File.WriteAllBytes(newImage, [3, 2, 1]);
        var oldBytes = File.ReadAllBytes(oldImage);
        var newBytes = File.ReadAllBytes(newImage);
        var db = File.ReadAllBytes(SourceStore);

        var result = Run(SourceStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--relative-base", _root);

        Assert.Equal(1, result.Exit);
        Assert.Contains("checksum", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(db, File.ReadAllBytes(SourceStore));
        Assert.Equal(NativeJson.Save(before), NativeJson.Save(Load(SourceStore)));
        Assert.Equal(oldBytes, File.ReadAllBytes(oldImage));
        Assert.Equal(newBytes, File.ReadAllBytes(newImage));
    }

    [Fact]
    public void Explicit_base_leaves_remote_foreign_and_outside_relative_locations_exact()
    {
        var seeded = MakeCaptureRelative(knownChecksum: true);
        var obj = seeded.Objects[0];
        var surface = obj.Surfaces[0];
        var original = surface.Captures[0];
        string[] locations = ["https://example.test/raw.png", "Q:/other/raw.png", @"\\example.test\share\raw.png",
            "../outside.png", "source/elsewhere.png"];
        var unrelated = locations.Select((location, index) =>
        {
            var id = new EntityId(EntityKind.Capture, $"unrelated-{index}");
            return original with { Id = id, ImageLocation = location, Frame = original.Frame with { ImageRef = id } };
        }).ToArray();
        using (var store = new LocalStore(SourceStore))
            store.SaveProject(seeded with { Objects = [obj with { Surfaces = [surface with { Captures = [original, .. unrelated] }] }] });
        Directory.Move(OldImages, MovedImages);

        var result = Run(SourceStore, "migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, "--relative-base", _root);

        Assert.Equal(0, result.Exit);
        var after = Load(SourceStore).Objects[0].Surfaces[0].Captures;
        Assert.Equal(Path.Combine(MovedImages, "page.png"), after[0].ImageLocation);
        Assert.Equal(unrelated.Select(ContractJson.ToJson), after.Skip(1).Select(ContractJson.ToJson));
    }

    [Theory]
    [InlineData("--relative-base")]
    [InlineData("--relative-base relative")]
    [InlineData("--dry-run --dry-run")]
    public void Invalid_rebind_options_refuse_before_opening_a_store(string options)
    {
        var path = Path.Combine(_root, "missing", "store.db");
        string[] args = ["migrate", "rebind-images", ProjectId.ToString(), OldImages, MovedImages, .. options.Split(' ')];
        var result = Run(path, args);
        Assert.Equal(1, result.Exit);
        Assert.Contains("Usage", result.Error);
        Assert.False(File.Exists(path));
    }

    private NativeProject Seed()
    {
        Directory.CreateDirectory(OldImages);
        var image = Path.Combine(OldImages, "page.png");
        using (var bitmap = new SKBitmap(40, 24))
        {
            bitmap.Erase(SKColors.White);
            using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
            using var stream = File.Create(image);
            data.SaveTo(stream);
        }
        var captureId = new EntityId(EntityKind.Capture, "capture");
        var regionId = new EntityId(EntityKind.Region, "region");
        var lineId = new EntityId(EntityKind.Line, "line");
        var revisionId = new EntityId(EntityKind.TranscriptionRevision, "revision");
        var project = new NativeProject
        {
            Id = ProjectId, Name = "generated relocation fixture", Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "object"),
                Attachments = [new NativeAttachment
                {
                    Id = "original", Name = "source.txt", MediaType = "text/plain", Role = "original-source",
                    Content = "source retained", Sha256 = Convert.ToHexStringLower(SHA256.HashData("source retained"u8)),
                }],
                Surfaces = [new NativeSurface
                {
                    Id = SurfaceId, Kind = "codex-page",
                    Captures = [new NativeCapture
                    {
                        Id = captureId, ImageLocation = image, WidthPx = 40, HeightPx = 24,
                        RightsEvidenceRef = "generated-test-fixture",
                        Frame = new CoordinateFrame
                        {
                            ImageRef = captureId, ImageChecksum = new Checksum
                            {
                                Algorithm = "sha256", Digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(image))),
                            },
                        },
                    }],
                    Regions = [new NativeRegion
                    {
                        Id = regionId, FrameRef = captureId, ReadingOrderIndex = 0, LayoutSource = LayoutSource.Manual,
                        Polygon = [new(0, 0), new(39, 0), new(39, 23), new(0, 23)],
                    }],
                    Lines = [new NativeLine
                    {
                        Id = lineId, RegionId = regionId, FrameRef = captureId, DiplomaticRevisionId = revisionId,
                        Polygon = [new(4, 4), new(36, 4), new(36, 20), new(4, 20)], Baseline = [new(4, 18), new(36, 18)],
                    }],
                    Revisions = [new TextRevision
                    {
                        Id = revisionId, ScopeId = lineId, Layer = TextLayer.L1Diplomatic,
                        Author = new AgentRef { Id = "test-fixture", IsModel = false },
                        CreatedAt = new DateTimeOffset(2026, 11, 5, 0, 0, 0, TimeSpan.Zero), Text = "Ἐν ἀρχῇ",
                    }],
                }],
            }],
        };
        using var store = new LocalStore(SourceStore);
        store.SaveProject(project);
        return store.LoadProject(ProjectId)!;
    }

    private static NativeProject Load(string path)
    {
        using var store = new LocalStore(path);
        return store.LoadProject(ProjectId)!;
    }

    private static (int Exit, string Output, string Error) Run(string store, params string[] arguments)
    {
        var original = Console.Out;
        var originalError = Console.Error;
        using var output = new StringWriter();
        using var error = new StringWriter();
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            return (Program.Main(["--store", store, .. arguments]), output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(original);
            Console.SetError(originalError);
        }
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
