using LeviathanText.Core.Text;
using LeviathanText.Formats;

namespace LeviathanText.Infrastructure;

/// <summary>
/// Read-only restore admission for complete declared attachment SHA256 checksums.
/// Unknown legacy checksum encodings remain recoverable, without integrity attestation.
/// Required/container validation must run first; forensic loading remains unchanged.
/// </summary>
internal static class NativeBackupAttachmentIntegrity
{
    public static void Verify(NativeProject project)
    {
        foreach (var obj in project.Objects)
        foreach (var attachment in obj.Attachments)
        {
            if (!IsCompleteSha256(attachment.Sha256)) continue;
            if (!string.Equals(HashUtf8(attachment.Content), attachment.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Backup native attachment content does not match its declared SHA256.");
        }
    }

    static bool IsCompleteSha256(string digest)
    {
        if (digest.Length != 64) return false;
        foreach (char c in digest)
            if (c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f') and not (>= 'A' and <= 'F'))
                return false;
        return true;
    }

    // Required/container validation precedes this read-only integrity check.
    static string HashUtf8(string content) => Utf8Sha256.ComputeLowerHex(content);
}
