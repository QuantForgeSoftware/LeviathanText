using System.Security.Cryptography;
using System.Text;

namespace LeviathanText.Utf8Digest.Prototype;

internal static class Digests
{
    // Exact production body, isolated; no source reference or changed caller policy.
    internal static string Baseline(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    internal static string Candidate(string text)
    {
        // Preserve the original framework exception, including parameter name.
        if (text is null) return Baseline(text!);
        const int chunkSize = 1024;
        Span<byte> buffer = stackalloc byte[Encoding.UTF8.GetMaxByteCount(chunkSize)];
        if (text.Length <= chunkSize)
        {
            int written = Encoding.UTF8.GetBytes(text.AsSpan(), buffer);
            return Convert.ToHexStringLower(SHA256.HashData(buffer[..written]));
        }
        var encoder = Encoding.UTF8.GetEncoder();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        ReadOnlySpan<char> remaining = text.AsSpan();
        while (!remaining.IsEmpty)
        {
            var chunk = remaining[..Math.Min(chunkSize, remaining.Length)];
            int written = encoder.GetBytes(chunk, buffer, flush: chunk.Length == remaining.Length);
            hash.AppendData(buffer[..written]);
            remaining = remaining[chunk.Length..];
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
