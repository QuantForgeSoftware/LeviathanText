using System.Security.Cryptography;
using LeviathanText.Contracts;
using LeviathanText.Imaging;

namespace LeviathanText.Application;

internal static class LocalImageObservation
{
    internal sealed record Result(Checksum Checksum, int Width, int Height);

    internal static Result? TryRead(string path)
    {
        try
        {
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (source.Length > ImageResolver.MaxBytes) return null;
            return TryCapture(source, Path.GetTempPath(), ImageResolver.MaxBytes, ImageDecoder.Dimensions);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The callback observes only the private bounded snapshot, while its owning handle is alive.
    internal static Result? TryCapture(Stream source, string temporaryDirectory, long limit,
        Func<string, (int Width, int Height)> dimensions)
    {
        try
        {
            var path = Path.Combine(temporaryDirectory, $"lt-image-observation-{Guid.NewGuid():N}.tmp");
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.Read,
                BufferSize = 64 * 1024, Options = FileOptions.DeleteOnClose,
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using var snapshot = new FileStream(path, options);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            long total = 0;
            int count;
            while ((count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, limit - total + 1))) > 0)
            {
                total += count;
                if (total > limit) return null;
                snapshot.Write(buffer, 0, count);
                hash.AppendData(buffer, 0, count);
            }
            snapshot.Flush();
            var observed = dimensions(path);
            return new Result(new Checksum
            {
                Algorithm = "sha256", Digest = Convert.ToHexStringLower(hash.GetHashAndReset()),
            }, observed.Width, observed.Height);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
