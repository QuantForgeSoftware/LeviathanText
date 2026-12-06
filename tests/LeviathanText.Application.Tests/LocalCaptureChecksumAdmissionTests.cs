using System.Security.Cryptography;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Infrastructure;
using Microsoft.Data.Sqlite;
using SkiaSharp;

namespace LeviathanText.Application.Tests;

public sealed class LocalCaptureChecksumAdmissionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lt-capture-admission-").FullName;
    private string Database => Path.Combine(_root, "native.db");
    private string Image => Path.Combine(_root, "generated.png");
    private string Cache => Path.Combine(_root, "cache");

    private NativeProject Seed(LocalStore store, string checksum)
    {
        using var surface = SKSurface.Create(new SKImageInfo(120, 80));
        surface.Canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        surface.Canvas.DrawRect(new SKRect(10, 10, 110, 18), paint);
        surface.Canvas.DrawRect(new SKRect(10, 45, 110, 53), paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        File.WriteAllBytes(Image, data.ToArray());

        var digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Image)));
        var declared = checksum switch
        {
            "mismatch" => new Checksum { Algorithm = "sha256", Digest = new string('0', 64) },
            "malformed" => new Checksum { Algorithm = "SHA256", Digest = "short" },
            "matching" => new Checksum { Algorithm = "SHA256", Digest = digest },
            "legacy" => new Checksum { Algorithm = "legacy", Digest = "opaque" },
            _ => new Checksum { Algorithm = "unavailable", Digest = "pending" },
        };
        var captureId = new EntityId(EntityKind.Capture, "generated");
        var project = new NativeProject
        {
            Id = new(EntityKind.Collection, "generated"),
            Name = "Generated checksum admission",
            Objects = [new NativeObject
            {
                Id = new(EntityKind.PhysicalObject, "generated"),
                Surfaces = [new NativeSurface
                {
                    Id = new(EntityKind.Surface, "generated"),
                    Kind = "page",
                    Regions = [],
                    Lines = [],
                    Captures = [new NativeCapture
                    {
                        Id = captureId,
                        Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = declared },
                        ImageLocation = Image,
                        WidthPx = 120,
                        HeightPx = 80,
                    }],
                }],
            }],
        };
        store.SaveProject(project);
        return store.LoadProject(project.Id)!;
    }

    private (string Json, long Version) ReadNative(EntityId projectId)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = Database, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        };
        using var connection = new SqliteConnection(settings.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT json, version FROM projects WHERE id = $id";
        command.Parameters.AddWithValue("$id", projectId.ToString());
        using var rows = command.ExecuteReader();
        Assert.True(rows.Read());
        return (rows.GetString(0), rows.GetInt64(1));
    }

    [Theory]
    [InlineData(false, "mismatch")]
    [InlineData(true, "mismatch")]
    [InlineData(false, "malformed")]
    [InlineData(true, "malformed")]
    [InlineData(false, "matching")]
    [InlineData(true, "matching")]
    [InlineData(false, "legacy")]
    [InlineData(true, "legacy")]
    [InlineData(false, "unavailable")]
    [InlineData(true, "unavailable")]
    public void Layout_checks_existing_capture_before_native_publication(bool useResolver, string checksum)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, checksum);
        var surface = Assert.Single(Assert.Single(project.Objects).Surfaces);
        var original = ReadNative(project.Id);
        var image = File.ReadAllBytes(Image);
        var service = new LayoutService(store, useResolver ? new ImageResolver(store, Cache) : null);

        if (checksum is "mismatch" or "malformed")
        {
            var error = Assert.Throws<LeviathanException>(() => service.Detect(project, surface.Id));
            Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code);
            Assert.Equal(Image, error.Error.Scope);
            Assert.Equal(original, ReadNative(project.Id));
        }
        else
        {
            var outcome = service.Detect(project, surface.Id);
            Assert.Single(outcome.Surface.Regions);
            Assert.Equal(Assert.Single(surface.Captures), Assert.Single(outcome.Surface.Captures));
            Assert.Equal(original.Version + 1, ReadNative(project.Id).Version);
        }

        Assert.Equal(image, File.ReadAllBytes(Image));
        Assert.False(Directory.Exists(Cache));
    }

    [Fact]
    public void Layout_rejects_a_substituted_nonimage_under_the_recorded_checksum()
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, "matching");
        var surface = Assert.Single(Assert.Single(project.Objects).Surfaces);
        var original = ReadNative(project.Id);
        var replacement = "replacement capture"u8.ToArray();
        File.WriteAllBytes(Image, replacement);

        var error = Assert.Throws<LeviathanException>(() => new LayoutService(store).Detect(project, surface.Id));

        Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code);
        Assert.Equal(Image, error.Error.Scope);
        Assert.Equal(original, ReadNative(project.Id));
        Assert.Equal(replacement, File.ReadAllBytes(Image));
    }

    [Theory]
    [InlineData("matching", ErrorCode.StageContractViolation)]
    [InlineData("mismatch", ErrorCode.ChecksumMismatch)]
    [InlineData("malformed", ErrorCode.ChecksumMismatch)]
    public void Layout_preserves_checksum_priority_when_the_pixel_budget_is_invalid(string checksum, ErrorCode code)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, checksum);
        var surface = Assert.Single(Assert.Single(project.Objects).Surfaces);
        var original = ReadNative(project.Id);

        var error = Assert.Throws<LeviathanException>(() => new LayoutService(store).Detect(project, surface.Id, maxPixels: 0));

        Assert.Equal(code, error.Error.Code);
        Assert.Equal(original, ReadNative(project.Id));
    }

    [Fact]
    public void Layout_with_a_verified_capture_retains_the_project_version_check()
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, "matching");
        var surface = Assert.Single(Assert.Single(project.Objects).Surfaces);
        store.SaveProject(project with { Name = "Concurrent rename" });
        var concurrent = ReadNative(project.Id);

        var error = Assert.Throws<LeviathanException>(() => new LayoutService(store).Detect(project, surface.Id));

        Assert.Equal(ErrorCode.RevisionConflict, error.Error.Code);
        Assert.Equal(concurrent, ReadNative(project.Id));
    }

    private sealed class ReachedLabelFactory : Exception;

    [Theory]
    [InlineData(false, "mismatch")]
    [InlineData(true, "mismatch")]
    [InlineData(false, "malformed")]
    [InlineData(true, "malformed")]
    [InlineData(false, "matching")]
    [InlineData(true, "matching")]
    [InlineData(false, "legacy")]
    [InlineData(true, "legacy")]
    [InlineData(false, "unavailable")]
    [InlineData(true, "unavailable")]
    public void Recognition_checks_existing_capture_before_label_and_model_factories(bool useResolver, string checksum)
    {
        using var store = new LocalStore(Database);
        var project = Seed(store, checksum);
        var surface = Assert.Single(Assert.Single(project.Objects).Surfaces);
        var original = ReadNative(project.Id);
        var image = File.ReadAllBytes(Image);
        var pipeline = new RecognitionPipeline(store, useResolver ? new ImageResolver(store, Cache) : null);
        var options = new RecognitionPipeline.Options
        {
            LabelSetFactory = () => throw new ReachedLabelFactory(),
            ModelFactory = () => throw new InvalidOperationException("Unexpected model factory invocation."),
        };

        if (checksum is "mismatch" or "malformed")
        {
            var error = Assert.Throws<LeviathanException>(() => pipeline.Run(project, surface.Id, options));
            Assert.Equal(ErrorCode.ChecksumMismatch, error.Error.Code);
            Assert.Equal(Image, error.Error.Scope);
        }
        else
        {
            Assert.Throws<ReachedLabelFactory>(() => pipeline.Run(project, surface.Id, options));
        }

        Assert.Equal(original, ReadNative(project.Id));
        Assert.Equal(image, File.ReadAllBytes(Image));
        Assert.False(Directory.Exists(Cache));
    }

    public void Dispose()
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database }.ToString());
        SqliteConnection.ClearPool(pool);
        Directory.Delete(_root, recursive: true);
    }
}
