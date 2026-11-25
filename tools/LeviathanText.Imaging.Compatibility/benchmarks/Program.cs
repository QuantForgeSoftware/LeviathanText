using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Imaging;
using LeviathanText.Imaging.Compatibility;
using LeviathanText.Imaging.Compatibility.AdditionalFormats;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Qoi;
using SixLabors.ImageSharp.Formats.Tga;
using SixLabors.ImageSharp.Formats.Pbm;
using SkiaSharp;

var mainUtc = DateTime.UtcNow;
if (args.Length < 2) throw new ArgumentException("generate/preflight/measure ROOT [ARM OUTPUT]");
string root = Path.GetFullPath(args[1]);
if (args[0] == "generate") { Probe.Generate(root); return; }
if (args[0] == "preflight") { Probe.Preflight(root, args[2]); return; }
if (args[0] != "measure" || args.Length != 4 || args[2] is not "baseline" and not "candidate") throw new ArgumentException("measure ROOT ARM OUTPUT");
Probe.Measure(root, args[2], args[3], mainUtc);

internal static class Probe
{
    internal sealed record Input(string File, string Format, int Width, int Height, string Sha256, string CanonicalSha256);
    internal sealed record Owned(SKBitmap Bitmap, string Sha256, IDisposable Owner) : IDisposable { public void Dispose() => Owner.Dispose(); }
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static byte[] Canonical(SKBitmap b)
    {
        var result = new byte[b.Width * b.Height * 4]; int i = 0;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
        { var p = b.GetPixel(x, y); result[i++] = p.Red; result[i++] = p.Green; result[i++] = p.Blue; result[i++] = p.Alpha; }
        return result;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Generate(string root)
    {
        if (Directory.Exists(root)) throw new IOException("Use a fresh fixture directory."); Directory.CreateDirectory(root);
        const int width = 2048, height = 1024;
        using var image = new Image<Rgba32>(width, height); var expected = new byte[width * height * 4]; int n = 0;
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
        { var p = x == 0 && y == 0 ? new Rgba32(1, 2, 3) : new Rgba32((byte)(x * 17 + y * 3), (byte)(x * 7 + y * 11), (byte)(x * 3 + y * 19)); image[x, y] = p; expected[n++] = p.R; expected[n++] = p.G; expected[n++] = p.B; expected[n++] = p.A; }
        (string Extension, string Format, SixLabors.ImageSharp.Formats.IImageEncoder Encoder)[] formats = [
            ("tif", "tiff", new TiffEncoder()), ("qoi", "qoi", new QoiEncoder { Channels = QoiChannels.Rgb }),
            ("tga", "tga", new TgaEncoder()), ("ppm", "pnm", new PbmEncoder { ColorType = PbmColorType.Rgb, ComponentType = PbmComponentType.Byte, Encoding = PbmEncoding.Binary })];
        var inputs = new List<Input>();
        foreach (var f in formats) { string file = "generated." + f.Extension; image.Save(Path.Combine(root, file), f.Encoder); inputs.Add(new(file, f.Format, width, height, Hash(File.ReadAllBytes(Path.Combine(root, file))), Hash(expected))); }
        File.WriteAllText(Path.Combine(root, "inputs.json"), JsonSerializer.Serialize(inputs, JsonOptions));
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Owned Baseline(string path)
    { var decoded = ImageDecoder.Decode(path); return new(decoded.Bitmap, decoded.SourceChecksum.Digest, decoded); }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Owned Candidate(string path, string format)
    {
        var bytes = File.ReadAllBytes(path);
        if (format == "tiff") { var d = BoundedTiffDecoder.Decode(bytes); return new(d.Bitmap, d.EncodedSha256, d); }
        if (format == "qoi") { var d = BoundedQoiDecoder.Decode(bytes); return new(d.Bitmap, d.EncodedSha256, d); }
        var other = format == "pnm" ? BoundedPnmDecoder.Decode(bytes) : BoundedTgaDecoder.Decode(bytes);
        return new(other.Bitmap, other.EncodedSha256, other);
    }
    internal static Input[] Inputs(string root)
    {
        var inputs = JsonSerializer.Deserialize<Input[]>(File.ReadAllBytes(Path.Combine(root, "inputs.json")))!;
        if (inputs.Length != 4 || inputs.Select(x => x.Format).Distinct().Count() != 4) throw new InvalidDataException("Fixed four-format manifest required.");
        foreach (var input in inputs)
        {
            if (Path.GetFileName(input.File) != input.File || input.Format is not "tiff" and not "qoi" and not "tga" and not "pnm" || new FileInfo(Path.Combine(root, input.File)).Length > 64 * 1024 * 1024 || input.Width != 2048 || input.Height != 1024 || Hash(File.ReadAllBytes(Path.Combine(root, input.File))) != input.Sha256) throw new InvalidDataException("Input identity changed.");
        }
        return inputs;
    }
    internal static void Verify(Owned d, Input input)
    {
        if (d.Sha256 != input.Sha256 || d.Bitmap.Width != input.Width || d.Bitmap.Height != input.Height || Hash(Canonical(d.Bitmap)) != input.CanonicalSha256)
            throw new InvalidDataException("Resource qualification quality gate failed.");
        if (d.Bitmap.ColorType != SKColorType.Bgra8888 || d.Bitmap.AlphaType != SKAlphaType.Premul || d.Bitmap.RowBytes != input.Width * 4) throw new InvalidDataException("Unexpected native pixel layout.");
    }
    internal static void Preflight(string root, string output)
    {
        if (File.Exists(output)) throw new IOException("Output already exists."); var inputs = Inputs(root); var rows = new List<object>();
        foreach (var input in inputs)
        {
            string path = Path.Combine(root, input.File); using var b = Baseline(path); using var c = Candidate(path, input.Format); Verify(b, input); Verify(c, input);
            rows.Add(new { input.Format, input.Sha256, input.CanonicalSha256, ExactPixels = true, ExactSource = true, ExactGeometry = true, NativePremultipliedSha256 = NativeHash(b.Bitmap) });
        }
        File.WriteAllText(output, JsonSerializer.Serialize(rows, JsonOptions));
    }
    internal static string NativeHash(SKBitmap bitmap)
    { using var p = bitmap.PeekPixels() ?? throw new InvalidDataException("Missing pixel view."); return Convert.ToHexStringLower(SHA256.HashData(p.GetPixelSpan<byte>())); }
    internal static void Measure(string root, string arm, string output, DateTime mainUtc)
    {
        if (File.Exists(output)) throw new IOException("Output already exists.");
        var process = Process.GetCurrentProcess(); double startupReadyMs = (mainUtc - process.StartTime.ToUniversalTime()).TotalMilliseconds;
        var inputs = Inputs(root); var rows = new List<object>();
        foreach (var input in inputs)
        {
            string path = Path.Combine(root, input.File); string? nativeHash = null; var values = new List<object>();
            double coldMs = 0;
            for (int i = 0; i < 11; i++)
            {
                long allocatedBefore = GC.GetTotalAllocatedBytes(precise: true); var watch = Stopwatch.StartNew();
                using var d = arm == "baseline" ? Baseline(path) : Candidate(path, input.Format);
                watch.Stop(); long managedBytes = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
                if (i == 0) { coldMs = watch.Elapsed.TotalMilliseconds; Verify(d, input); nativeHash = NativeHash(d.Bitmap); }
                else if (d.Sha256 != input.Sha256 || d.Bitmap.Width != input.Width || d.Bitmap.Height != input.Height || NativeHash(d.Bitmap) != nativeHash) throw new InvalidDataException("Repeated quality mismatch.");
                if (i >= 3) values.Add(new { DecodeMs = watch.Elapsed.TotalMilliseconds, ManagedAllocatedBytes = managedBytes });
            }
            rows.Add(new { input.Format, ColdFirstDecodeMs = coldMs, WarmupCalls = 3, MeasuredCalls = 8, Observations = values });
        }
        var gc = GC.GetGCMemoryInfo();
        File.WriteAllText(output, JsonSerializer.Serialize(new { Arm = arm, Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, StartupReadyMs = startupReadyMs, Rows = rows, ManagedLiveBytes = GC.GetTotalMemory(false), ManagedHeapBytes = gc.HeapSizeBytes, ManagedCommittedBytes = gc.TotalCommittedBytes, ProcessWorkingSetBytes = process.WorkingSet64, ProcessPeakWorkingSetBytes = process.PeakWorkingSet64, LoadedAssemblies = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetName().Name).Order().ToArray(), Limits = "Decode latency excludes validation/disposal; allocation counter is managed/process-total only. RSS is whole-process, not native-only." }, JsonOptions));
    }
}
