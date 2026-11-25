using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LeviathanText.Core.Text;

namespace LeviathanText.Core.Tests;

public sealed class Utf8Sha256Tests
{
    // Golden bytes/hashes independently authored by generate-oracle.py, frozen before
    // C# execution. UTF16 units preserve malformed sequences without JSON repair.
    [Fact]
    public void All_42_independent_golden_vectors_preserve_exact_bytes_and_digest()
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "utf8-sha256-v1.json")));
        int count = 0;
        foreach (var row in document.RootElement.GetProperty("vectors").EnumerateArray())
        {
            char[] pattern = row.GetProperty("patternUnits").EnumerateArray().Select(x => (char)x.GetInt32()).ToArray();
            char[] suffix = row.GetProperty("suffixUnits").EnumerateArray().Select(x => (char)x.GetInt32()).ToArray();
            int repeats = row.GetProperty("repeats").GetInt32();
            char[] units = new char[checked(pattern.Length * repeats + suffix.Length)]; int at = 0;
            for (int i = 0; i < repeats; i++) foreach (char unit in pattern) units[at++] = unit;
            suffix.CopyTo(units, at); string text = new(units);
            Assert.Equal(row.GetProperty("utf16Units").GetInt32(), text.Length);
            Assert.Equal(row.GetProperty("utf8Bytes").GetInt32(), Encoding.UTF8.GetByteCount(text));
            if (row.TryGetProperty("expectedUtf8Hex", out var bytes))
                Assert.Equal(bytes.GetString(), Convert.ToHexStringLower(Encoding.UTF8.GetBytes(text)));
            Assert.Equal(row.GetProperty("sha256").GetString(), Utf8Sha256.ComputeLowerHex(text));
            count++;
        }
        Assert.Equal(42, count);
    }

    [Fact]
    public void Null_preserves_legacy_framework_exception_and_parameter()
    {
        var baseline = Assert.Throws<ArgumentNullException>(() => Baseline(null!));
        var actual = Assert.Throws<ArgumentNullException>(() => Utf8Sha256.ComputeLowerHex(null!));
        Assert.Equal(baseline.ParamName, actual.ParamName);
        Assert.Equal(baseline.Message, actual.Message);
    }

    [Fact]
    public void Greek_normalization_whitespace_and_line_endings_are_not_rewritten()
    {
        string[] texts = ["ἄ", "α\u0313\u0301", "ἄ ", " ἄ", "ἄ\n", "ἄ\r\n", "\uFEFFἄ", "ἄ\0"];
        Assert.Equal(texts.Length, texts.Select(Utf8Sha256.ComputeLowerHex).Distinct(StringComparer.Ordinal).Count());
        Assert.All(texts, text => Assert.Equal(Baseline(text), Utf8Sha256.ComputeLowerHex(text)));
    }

    [Theory]
    [InlineData("ascii")]
    [InlineData("greek")]
    [InlineData("astral")]
    public void Large_hash_keeps_managed_allocation_below_registered_16KiB_per_call(string kind)
    {
        // Frozen protocol: input/expected/results preparation outside measurement;
        // 3 warmups, 4 synchronous calls, no forced GC or timing assertion.
        string text = kind switch
        {
            "ascii" => new string('a', 524288), "greek" => new string('α', 524288),
            _ => string.Concat(Enumerable.Repeat("😀", 262144)),
        };
        Assert.Equal(524288, text.Length);
        string expected = Baseline(text); int utf8Bytes = Encoding.UTF8.GetByteCount(text);
        for (int i = 0; i < 3; i++) GC.KeepAlive(Baseline(text));
        long oldStart = GC.GetAllocatedBytesForCurrentThread();
        string oldDigest = Baseline(text);
        long oldAllocated = GC.GetAllocatedBytesForCurrentThread() - oldStart;
        Assert.Equal(expected, oldDigest);
        Assert.True(oldAllocated >= utf8Bytes, "Control must observe the legacy full UTF8 buffer allocation.");
        string[] results = new string[4];
        for (int i = 0; i < 3; i++) GC.KeepAlive(Utf8Sha256.ComputeLowerHex(text));
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 4; i++) results[i] = Utf8Sha256.ComputeLowerHex(text);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.InRange(allocated, 0, 4L * 16384);
        Assert.All(results, actual => Assert.Equal(expected, actual));
    }

    private static string Baseline(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
