using Xunit;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using LeviathanText.Imaging;
using LeviathanText.Contracts;
using SkiaSharp;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Formats.Tiff;

namespace LeviathanText.Imaging.Tests;

internal static class MetadataHandoffCaseLogic
{
    static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    static string PixelHash(SKBitmap bitmap)
    {
        var pixels = new List<byte>();
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y); pixels.AddRange([p.Red, p.Green, p.Blue, p.Alpha]);
            }
        return Hash(pixels.ToArray());
    }
    static object View(SKBitmap bitmap) => new { bitmap.Width, bitmap.Height, colorType = bitmap.ColorType.ToString(),
        alphaType = bitmap.AlphaType.ToString(), pixels = PixelHash(bitmap), live = bitmap.Handle != IntPtr.Zero };
    internal static void Generate(string dir)
    {
        Directory.CreateDirectory(dir);
        using var bitmap = new SKBitmap(12, 8, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var tiff = new Image<Rgba32>(12, 8);
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 12; x++)
            {
                var color = new SKColor((byte)(x * 19), (byte)(y * 31), (byte)((x + y) * 11), 255);
                bitmap.SetPixel(x, y, color); tiff[x,y] = new Rgba32(color.Red,color.Green,color.Blue,color.Alpha);
            }
        using var image = SKImage.FromBitmap(bitmap);
        foreach (var (name, format) in new[] {("pattern.png", SKEncodedImageFormat.Png), ("pattern.jpg", SKEncodedImageFormat.Jpeg)})
        { using var data = image.Encode(format, 92); File.WriteAllBytes(Path.Combine(dir, name), data.ToArray()); }
        tiff.Save(Path.Combine(dir,"pattern.tiff"), new TiffEncoder());
    }
    internal static object Public(string dir)
    {
        var results = new SortedDictionary<string,object>();
        foreach (var name in new[] {"pattern.png","pattern.jpg","pattern.tiff"})
        {
            var path = Path.Combine(dir,name); var bytes = File.ReadAllBytes(path);
            using var stream = new MemoryStream(bytes); using var codec = SKCodec.Create(stream);
            results[name+"/fixture"] = new { encodedSha256=Hash(bytes), skiaCodecAvailable=codec is not null };
            using (var decoded = ImageDecoder.Decode(path)) results[name+"/decode"] = new { bitmap=View(decoded.Bitmap), decoded.SourceChecksum, decoded.EncodedBytes };
            foreach (var budget in new long[] {1,12,96})
            {
                using var decoded = ImageDecoder.DecodeBounded(bytes,"generated",budget);
                results[name+"/bounded/"+budget] = new { bitmap=View(decoded.Bitmap),decoded.OriginalWidth,decoded.OriginalHeight,decoded.ScaleX,decoded.ScaleY,decoded.SourceChecksum };
            }
        }
        return results;
    }
    static Delegate Probe(Type type, Action<string,SKBitmap> callback)
    {
        var args=type.GetMethod("Invoke")!.GetParameters().Select(p=>Expression.Parameter(p.ParameterType)).ToArray();
        return Expression.Lambda(type, Expression.Invoke(Expression.Constant(callback),Expression.Call(Expression.Convert(args[0],typeof(object)),typeof(object).GetMethod("ToString")!),args[1]),args).Compile();
    }
    internal static object Fault(string dir,string route,string stage,int occurrence)
    {
        bool full=route.StartsWith("full-"); var name=route.EndsWith("tiff")?"pattern.tiff":"pattern.png";
        long budget=route=="resize-tiff"?12:96;
        var method=typeof(ImageDecoder).GetMethod(full?"DecodeCore":"DecodeBoundedCore",BindingFlags.NonPublic|BindingFlags.Static)
            ?? throw new InvalidOperationException("Matched extraction required, not an untouched baseline fault result.");
        var captures=new List<SKBitmap>(); var visits=new List<string>(); int seen=0; bool fired=false;
        var fault=new GeneratedMetadataFault();
        var probe=Probe(method.GetParameters()[^1].ParameterType,(s,b)=>{
            if(!captures.Contains(b))captures.Add(b);visits.Add(s);
            if(s==stage&&++seen==occurrence){fired=true;throw fault;}
        });
        object? result=null;Exception? error=null;
        try {result=method.Invoke(null,full?[Path.Combine(dir,name),probe]:[File.ReadAllBytes(Path.Combine(dir,name)),"generated",budget,probe]);}
        catch(TargetInvocationException ex){error=ex.InnerException;}
        var disposed=captures.Select(b=>b.Handle==IntPtr.Zero).ToArray();
        var returned=result switch {ImageDecoder.DecodedImage d=>d.Bitmap,ImageDecoder.ScaledImage s=>s.Bitmap,_=>null};
        bool success=error is null&&returned is not null&&returned.Handle!=IntPtr.Zero&&captures.All(b=>ReferenceEquals(b,returned)||b.Handle==IntPtr.Zero);
        bool expectedError=full?ReferenceEquals(error,fault):error is LeviathanException le&&le.Error.Code==ErrorCode.RejectedArchive&&le.Error.Details?["exception"]==nameof(GeneratedMetadataFault);
        var observation=new {route,stage,occurrence,fired,expectedError,disposed,success,visits,error=error?.GetType().Name,
            promptCleanup=stage=="none"?success:fired&&expectedError&&disposed.Length>0&&disposed.All(x=>x)};
        // Observe handles before test-owned final cleanup. Retained old wrappers never rely on finalizers.
        (result as IDisposable)?.Dispose();foreach(var bitmap in captures)if(bitmap.Handle!=IntPtr.Zero)bitmap.Dispose();
        return observation;
    }
    sealed class GeneratedMetadataFault:Exception;
}

public sealed class BitmapMetadataHandoffOwnershipTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "leviathan-metadata-handoff-" + Guid.NewGuid().ToString("N"));
    public BitmapMetadataHandoffOwnershipTests() => MetadataHandoffCaseLogic.Generate(directory);
    public void Dispose() { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }

    [Theory]
    [InlineData("bounded-png", "DestinationAllocated", 1)]
    [InlineData("bounded-png", "NativeInitialized", 1)]
    [InlineData("bounded-png", "BeforePublish", 1)]
    [InlineData("bounded-png", "none", 1)]
    [InlineData("bounded-tiff", "DestinationAllocated", 1)]
    [InlineData("bounded-tiff", "NativeInitialized", 1)]
    [InlineData("bounded-tiff", "BeforePublish", 1)]
    [InlineData("bounded-tiff", "none", 1)]
    [InlineData("resize-tiff", "DestinationAllocated", 1)]
    [InlineData("resize-tiff", "DestinationAllocated", 2)]
    [InlineData("resize-tiff", "NativeInitialized", 1)]
    [InlineData("resize-tiff", "NativeInitialized", 2)]
    [InlineData("resize-tiff", "BeforePublish", 1)]
    [InlineData("resize-tiff", "none", 1)]
    [InlineData("full-png", "DestinationAllocated", 1)]
    [InlineData("full-png", "NativeInitialized", 1)]
    [InlineData("full-png", "BeforePublish", 1)]
    [InlineData("full-png", "none", 1)]
    [InlineData("full-tiff", "DestinationAllocated", 1)]
    [InlineData("full-tiff", "NativeInitialized", 1)]
    [InlineData("full-tiff", "BeforePublish", 1)]
    [InlineData("full-tiff", "none", 1)]
    public void Owned_decode_and_resize_destinations_release_before_failed_metadata_handoff(string route, string stage, int occurrence)
    {
        var result = JsonSerializer.SerializeToElement(MetadataHandoffCaseLogic.Fault(directory, route, stage, occurrence));
        Assert.True(result.GetProperty("promptCleanup").GetBoolean(), $"{route}/{stage}/{occurrence}: {result}");
    }

    [Fact]
    public void Ordinary_full_decode_preserves_pixels_checksum_dimensions_and_owned_return()
    {
        foreach (var name in new[] { "pattern.png", "pattern.tiff" })
        {
            var path = Path.Combine(directory, name);
            var bytes = File.ReadAllBytes(path);
            using var decoded = ImageDecoder.Decode(path);
            Assert.NotEqual(IntPtr.Zero, decoded.Bitmap.Handle);
            Assert.Equal(12, decoded.Bitmap.Width);
            Assert.Equal(8, decoded.Bitmap.Height);
            Assert.Equal(bytes.Length, decoded.EncodedBytes);
            Assert.Equal(ImageDecoder.ChecksumOf(bytes), decoded.SourceChecksum);
            for (var y = 0; y < 8; y++)
                for (var x = 0; x < 12; x++)
                    Assert.Equal(new SKColor((byte)(x * 19), (byte)(y * 31), (byte)((x + y) * 11), 255), decoded.Bitmap.GetPixel(x,y));
        }
    }
}
