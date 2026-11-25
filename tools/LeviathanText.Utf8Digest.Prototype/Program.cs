using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LeviathanText.Utf8Digest.Prototype;

internal static class Program
{
    private static readonly string[] RequiredSourceNames = ["Digests.cs", "Program.cs", "LeviathanText.Utf8Digest.Prototype.csproj", "generate-oracle.py", "oracle-v1.json"];
    private static readonly string[] Order = ["baseline", "candidate", "candidate", "baseline", "baseline", "candidate", "candidate", "baseline", "baseline", "candidate", "candidate", "baseline"];
    private sealed record Pin(string Path, string Sha256);
    private sealed record Admission(string Protocol, string SourceDirectory, string FixtureRoot, Pin[] Pins, string OracleSha256, string F1Sha256, string F1000Sha256, string ExecutableSha256, bool QuietWindowAuthorized, bool MeasurementAuthorized);
    private sealed record Item(string Name, string Text, string Expected);
    private sealed record Workload(string Name, Item[] Items, int RepeatsPerPass);
    private sealed record Visit(string Workload, string Arm, int Calls, double ElapsedMilliseconds, long AllocatedBytes);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("UTF8-DIGEST-PROTOTYPE-1: default preflight only; no fixture reads, hashes, builds, providers or timing. Explicit pinned admission and output path required.");
            return 0;
        }
        if (args.Length != 3 || args[0] is not ("--semantics" or "--measure")) return 2;
        var clock = Stopwatch.StartNew();
        string output = Path.GetFullPath(args[2]);
        if (Directory.Exists(output) || File.Exists(output)) return 2;
        Directory.CreateDirectory(output);
        try
        {
            byte[] admissionBytes = File.ReadAllBytes(args[1]);
            if (admissionBytes.Length > 131072) throw new InvalidDataException();
            var admission = JsonSerializer.Deserialize<Admission>(admissionBytes, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException();
            bool measure = args[0] == "--measure";
            if (admission.Protocol != "UTF8-DIGEST-ADMISSION-1" || (measure && (!admission.QuietWindowAuthorized || !admission.MeasurementAuthorized))) throw new InvalidDataException();
            ValidatePins(admission);
            Deadline(clock);
            string oraclePath = Path.Combine(admission.SourceDirectory, "oracle-v1.json");
            Verify(oraclePath, admission.OracleSha256);
            var vectors = ReadOracle(oraclePath);
            var fixtureRoot = Path.GetFullPath(admission.FixtureRoot);
            var f1 = ReadFixture(Path.Combine(fixtureRoot, "F1.native.json"), admission.F1Sha256, 2);
            var f1000 = ReadFixture(Path.Combine(fixtureRoot, "F1000.native.json"), admission.F1000Sha256, 2000);
            var cases = vectors.Concat(f1).Concat(f1000).ToArray();
            CheckNull();
            foreach (var item in cases) { Deadline(clock); Check(item); }
            Workload[] workloads = [new("F1", f1, 1000), new("F1000", f1000, 1),
                new("524288unitASCII", [vectors.Single(x => x.Name == "large-ascii")], 1),
                new("524288unitGreek", [vectors.Single(x => x.Name == "large-greek")], 1),
                new("524288unitAstral", [vectors.Single(x => x.Name == "large-astral")], 1)];
            var visits = new List<Visit>(60);
            if (measure)
            {
                foreach (var workload in workloads)
                {
                    Func<string, string> baseline = Digests.Baseline, candidate = Digests.Candidate;
                    int calls = checked(8 * workload.RepeatsPerPass * workload.Items.Length);
                    var results = new string[calls];
                    // Five full workload-pass warmups per arm, not part of measured counters.
                    foreach (var arm in new[] { baseline, candidate })
                        for (int i = 0; i < 5; i++) Execute(workload, arm, 1, results, clock);
                    foreach (string arm in Order)
                    {
                        Deadline(clock);
                        Func<string, string> digest = arm == "baseline" ? baseline : candidate;
                        long allocationStart = GC.GetAllocatedBytesForCurrentThread();
                        long start = Stopwatch.GetTimestamp();
                        Execute(workload, digest, 8, results, clock);
                        long stop = Stopwatch.GetTimestamp();
                        long allocationEnd = GC.GetAllocatedBytesForCurrentThread();
                        var visit = new Visit(workload.Name, arm, calls, Stopwatch.GetElapsedTime(start, stop).TotalMilliseconds, allocationEnd-allocationStart);
                        bool outputsMatch = true;
                        for (int i = 0; i < results.Length; i++)
                            outputsMatch &= results[i] == workload.Items[i % workload.Items.Length].Expected;
                        File.AppendAllText(Path.Combine(output, "visits-v1.jsonl"), JsonSerializer.Serialize(new { visit, outputsMatch })+Environment.NewLine);
                        if (!outputsMatch) throw new InvalidDataException();
                        visits.Add(visit);
                    }
                }
            }
            foreach (var item in cases) { Deadline(clock); Check(item); }
            CheckNull(); ValidatePins(admission);
            var comparisons = workloads.Select(workload =>
            {
                var rows = visits.Where(v => v.Workload == workload.Name).ToArray();
                if (!measure) return new { workload = workload.Name, measured = false, baselineMs = (double?)null, candidateMs = (double?)null, baselineAllocated = (double?)null, candidateAllocated = (double?)null, passed = (bool?)null };
                double a = Median(rows.Where(v => v.Arm == "baseline").Select(v => v.ElapsedMilliseconds/v.Calls));
                double b = Median(rows.Where(v => v.Arm == "candidate").Select(v => v.ElapsedMilliseconds/v.Calls));
                double aa = Median(rows.Where(v => v.Arm == "baseline").Select(v => (double)v.AllocatedBytes/v.Calls));
                double ba = Median(rows.Where(v => v.Arm == "candidate").Select(v => (double)v.AllocatedBytes/v.Calls));
                return new { workload = workload.Name, measured = true, baselineMs = (double?)a, candidateMs = (double?)b, baselineAllocated = (double?)aa, candidateAllocated = (double?)ba, passed = (bool?)(a > 0 && b > 0 && aa >= 0 && ba >= 0 && ba <= aa*0.5 && b <= a*1.1) };
            }).ToArray();
            var report = new { protocol = "UTF8-DIGEST-RESULT-1", mode = args[0], admissionSha256 = Sha(admissionBytes), semanticCases = cases.Length, nullSemanticsVerified = true, semanticParity = true, sourcePinsClosed = true,
                runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, runtimeVersion = Environment.Version.ToString(), architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(), serverGc = GCSettings.IsServerGC, gcLatencyMode = GCSettings.LatencyMode.ToString(), processorCount = Environment.ProcessorCount,
                configuration = "Release required by separately pinned compilation; actual console GC is recorded, not API serverGC equivalence", calls = visits, comparisons, performanceGatePassed = measure ? comparisons.All(c => c.passed == true) : (bool?)null, wallSeconds = clock.Elapsed.TotalSeconds, providerCalls = 0, training = false, productionSourceChanged = false, priorRssFailureRepaired = false };
            File.WriteAllText(Path.Combine(output, "result-v1.json"), JsonSerializer.Serialize(report, JsonOptions));
            Console.WriteLine($"semanticCases={cases.Length}; measured={measure}; no RSS or product integration claim");
            return measure && comparisons.Any(c => c.passed != true) ? 3 : 0; // Gate failure retains all visits and result, but refuses acceptance.
        }
        catch
        {
            File.WriteAllText(Path.Combine(output, "failure-v1.json"), JsonSerializer.Serialize(new { protocol = "UTF8-DIGEST-FAILURE-1", status = "RefusedOrFailed", noPerformanceAcceptance = true, elapsedSeconds = clock.Elapsed.TotalSeconds }, JsonOptions));
            Console.Error.WriteLine("Digest prototype refused or failed; no performance acceptance.");
            return 1;
        }
    }

    private static void Execute(Workload workload, Func<string, string> digest, int passes, string[] results, Stopwatch clock)
    {
        int at = 0;
        for (int pass = 0; pass < passes; pass++)
        for (int repeat = 0; repeat < workload.RepeatsPerPass; repeat++)
        foreach (var item in workload.Items)
        {
            if ((at & 255) == 0) Deadline(clock);
            results[at++] = digest(item.Text);
        }
    }
    private static void Check(Item item)
    {
        if (Digests.Baseline(item.Text) != item.Expected || Digests.Candidate(item.Text) != item.Expected) throw new InvalidDataException();
    }
    private static void CheckNull()
    {
        static (Type?, string?) Outcome(Func<string, string> digest)
        {
            try { _ = digest(null!); return (null,null); }
            catch (ArgumentNullException error) { return (error.GetType(),error.ParamName); }
        }
        var baseline = Outcome(Digests.Baseline); var candidate = Outcome(Digests.Candidate);
        if (baseline.Item1 != typeof(ArgumentNullException) || baseline != candidate) throw new InvalidDataException();
    }
    private static Item[] ReadOracle(string path)
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(path));
        var rows = new List<Item>();
        foreach (var row in json.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var pattern = row.GetProperty("patternUnits").EnumerateArray().Select(Unit).ToArray();
            var suffix = row.GetProperty("suffixUnits").EnumerateArray().Select(Unit).ToArray();
            int repeats = row.GetProperty("repeats").GetInt32();
            int length = checked(pattern.Length*repeats+suffix.Length);
            if (repeats < 1 || length < 0 || length > 524288) throw new InvalidDataException();
            var chars = new char[length]; int at = 0;
            for (int i = 0; i < repeats; i++) foreach (char c in pattern) chars[at++] = c;
            suffix.CopyTo(chars, at); string text = new(chars);
            if (text.Length != row.GetProperty("utf16Units").GetInt32() || Encoding.UTF8.GetByteCount(text) != row.GetProperty("utf8Bytes").GetInt32()) throw new InvalidDataException();
            if (row.TryGetProperty("expectedUtf8Hex", out var exact) && Convert.ToHexStringLower(Encoding.UTF8.GetBytes(text)) != exact.GetString()) throw new InvalidDataException();
            rows.Add(new(row.GetProperty("name").GetString()!, text, row.GetProperty("sha256").GetString()!));
        }
        if (rows.Count != 42 || rows.Select(x => x.Name).Distinct().Count() != 42) throw new InvalidDataException();
        return [.. rows];
    }
    private static char Unit(JsonElement value)
    {
        int unit = value.GetInt32(); if (unit is < 0 or > 65535) throw new InvalidDataException(); return (char)unit;
    }
    private static Item[] ReadFixture(string path, string pin, int expected)
    {
        Verify(path, pin); if (new FileInfo(path).Length > 8388608) throw new InvalidDataException();
        using var json = JsonDocument.Parse(File.ReadAllBytes(path));
        if (json.RootElement.GetProperty("project").GetProperty("name").GetString() != "Generated PERF02 only") throw new InvalidDataException();
        var items = new List<Item>();
        foreach (var obj in json.RootElement.GetProperty("project").GetProperty("objects").EnumerateArray())
        foreach (var item in obj.GetProperty("attachments").EnumerateArray())
        {
            if (item.GetProperty("role").GetString() is not ("ai-proposal.v1" or "ai-proposal-acceptance.v1")) throw new InvalidDataException();
            string text = item.GetProperty("content").GetString()!;
            if (text is null || text.Length > 16384) throw new InvalidDataException();
            items.Add(new(item.GetProperty("id").GetString()!, text, item.GetProperty("sha256").GetString()!));
        }
        if (items.Count != expected) throw new InvalidDataException(); return [.. items];
    }
    private static void ValidatePins(Admission admission)
    {
        if (admission.Pins.Length is < 8 or > 256 || admission.Pins.Select(p => Path.GetFullPath(p.Path)).Distinct(StringComparer.Ordinal).Count() != admission.Pins.Length) throw new InvalidDataException();
        foreach (string name in RequiredSourceNames)
            if (!admission.Pins.Any(p => Path.GetFullPath(p.Path) == Path.Combine(Path.GetFullPath(admission.SourceDirectory), name))) throw new InvalidDataException();
        string assembly = Assembly.GetExecutingAssembly().Location;
        if (!admission.Pins.Any(p => Path.GetFullPath(p.Path) == Path.GetFullPath(assembly) && p.Sha256 == admission.ExecutableSha256)) throw new InvalidDataException();
        foreach (var pin in admission.Pins) Verify(pin.Path, pin.Sha256);
    }
    private static void Verify(string path, string expected)
    {
        if (expected.Length != 64 || !expected.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f')) throw new InvalidDataException();
        using var stream = File.OpenRead(path);
        if (Convert.ToHexStringLower(SHA256.HashData(stream)) != expected) throw new InvalidDataException();
    }
    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static void Deadline(Stopwatch clock) { if (clock.Elapsed.TotalSeconds >= 180) throw new TimeoutException(); }
    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()]; if (sorted.Length != 6 || sorted.Any(x => !double.IsFinite(x) || x < 0)) throw new InvalidDataException(); return (sorted[2]+sorted[3])/2;
    }
}
