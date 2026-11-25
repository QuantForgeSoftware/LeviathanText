using System.Security.Cryptography;
using LeviathanText.Application;
using LeviathanText.Imaging;

namespace LeviathanText.Application.Tests;

public sealed class LocalImageObservationTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("lt-image-observation-test-").FullName;

    [Fact]
    public void Private_delete_on_close_snapshot_reopens_for_real_metadata_probe()
    {
        using var bitmap = new SkiaSharp.SKBitmap(7, 3);
        bitmap.Erase(SkiaSharp.SKColors.Red);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var bytes = encoded.ToArray();
        string? observedPath = null;
        using var source = new MemoryStream(bytes);
        var result = LocalImageObservation.TryCapture(source, directory, bytes.Length, path =>
        {
            observedPath = path;
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            return ImageDecoder.Dimensions(path);
        });
        Assert.NotNull(observedPath);
        Assert.NotNull(result);
        Assert.Equal(7, result.Width);
        Assert.Equal(3, result.Height);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Checksum.Digest);
        Assert.False(File.Exists(observedPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    [Fact]
    public void Overcap_reads_only_limit_plus_one_and_removes_snapshot()
    {
        using var source = new CountingStream(new byte[128]);
        Assert.Null(LocalImageObservation.TryCapture(source, directory, 17, _ =>
            throw new InvalidOperationException("metadata must not run")));
        Assert.Equal(18, source.BytesRead);
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    [Fact]
    public void Read_and_metadata_faults_remove_snapshot()
    {
        using var fault = new CountingStream(new byte[128], fail: true);
        Assert.Null(LocalImageObservation.TryCapture(fault, directory, 17, _ => (1, 1)));
        Assert.Equal(8, fault.BytesRead);
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
        using var source = new MemoryStream([1, 2, 3]);
        Assert.Null(LocalImageObservation.TryCapture(source, directory, 17, path =>
        {
            Assert.True(File.Exists(path));
            throw new IOException("generated metadata failure");
        }));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    [Fact]
    public void Malformed_metadata_snapshot_cleans_up()
    {
        using var source = new MemoryStream(new byte[] { 0x89, 0x50, 0x4e, 0x47 });
        Assert.Null(LocalImageObservation.TryCapture(source, directory, 17, ImageDecoder.Dimensions));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    private sealed class CountingStream(byte[] bytes, bool fail = false) : MemoryStream(bytes)
    {
        public int BytesRead { get; private set; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (fail && BytesRead > 0) throw new IOException("generated read failure");
            var read = base.Read(buffer, offset, fail ? Math.Min(8, count) : count);
            BytesRead += read;
            return read;
        }
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
