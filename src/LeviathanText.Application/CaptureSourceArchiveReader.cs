using LeviathanText.Contracts;
using LeviathanText.Formats;

namespace LeviathanText.Application;

public sealed partial class CaptureDisplayService
{
    internal static async Task<byte[]> ReadVerifiedArchiveSource(NativeProject project, NativeCapture capture,
        string filename, CancellationToken cancellationToken)
    {
        var checksum = capture.Frame?.ImageChecksum;
        if (checksum is null || !string.Equals(checksum.Algorithm, "sha256", StringComparison.OrdinalIgnoreCase)
            || checksum.Digest is not { Length: 64 } || !checksum.Digest.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("Every packaged image needs a recorded source SHA-256.");
        try
        {
            byte[] bytes = await ReadLocalSnapshot(capture.ImageLocation, cancellationToken);
            if (!string.Equals(Hash(bytes), checksum.Digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A selected image differs from its recorded SHA-256. Restore its local source and retry.");
            using var checkedImage = DecodePreview(bytes, (width, height) =>
                ValidateObservedFrameDimensions(project, capture.Frame!.ImageRef, width, height), thumbnail: true, cancellationToken);
            string extension = Path.GetExtension(filename);
            if (!extension.Equals(checkedImage.Extension, StringComparison.OrdinalIgnoreCase)
                && !(extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) && checkedImage.Extension == ".jpg"))
                throw new InvalidDataException("The registered filename must match the selected image's PNG or JPEG format.");
            return bytes;
        }
        catch (LeviathanException error) when (error.Error.Code == ErrorCode.FrameUnregistered)
        {
            throw;
        }
        catch (LeviathanException error)
        {
            // The display reader reports local filesystem problems without exposing paths.
            throw new InvalidDataException(error.Error.Message, error);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        {
            throw new InvalidDataException("A selected source could not be verified as a static PNG or JPEG.", error);
        }
    }
}
