using LeviathanText.Contracts;
using SkiaSharp;

namespace LeviathanText.Imaging;

/// <summary>Extracts ordered source crops from bounded groups of adjacent JPEG scanlines.</summary>
public sealed class JpegLineCropBatch : IDisposable
{
    private const int MaxSnapshotBytes = 32 * 1024 * 1024;
    private const int BandPixels = 4_000_000;

    public sealed record Request(IReadOnlyList<SKPoint> Points, LineCropper.CropParameters? Parameters = null);

    private readonly string _path;
    private readonly byte[] _bytes;
    private readonly IReadOnlyList<Request> _requests;
    private readonly LineCropper.CropPlan[] _plans;
    private readonly int _bandHeight;
    private SKBitmap? _band;
    private ImageDecoder.DecodedImage? _fallback;
    private int _first, _end, _top;
    private bool _disposed;

    public Checksum SourceChecksum { get; }

    private JpegLineCropBatch(string path, byte[] bytes, Checksum checksum, IReadOnlyList<Request> requests,
        LineCropper.CropPlan[] plans, int width)
    {
        _path = path;
        _bytes = bytes;
        SourceChecksum = checksum;
        _requests = requests;
        _plans = plans;
        _bandHeight = Math.Max(1, BandPixels / width);
    }

    public static JpegLineCropBatch? TryOpen(string path, IReadOnlyList<Request> requests, Action<Checksum> verifySource)
    {
        if (requests.Count < 2 ||
            ImageDecoder.TryReadVerifiedCapture(path, MaxSnapshotBytes, verifySource) is not { } source)
            return null;

        using var codec = ImageDecoder.OpenSnapshotJpeg(source.Bytes);
        if (codec is null || codec.ScanlineOrder != SKCodecScanlineOrder.TopDown)
            return null;
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width is <= 0 or > ImageDecoder.MaxDimension || height is <= 0 or > ImageDecoder.MaxDimension)
            return null;
        var plans = new LineCropper.CropPlan[requests.Count];
        for (int i = 0; i < plans.Length; i++)
        {
            var request = requests[i];
            var plan = LineCropper.PlanCrop(width, height, request.Points, request.Parameters);
            if (plan.Top > height - plan.Height || plan.Left > width - plan.Width)
                return null; // Use the existing extractor for legacy out-of-frame plans.
            plans[i] = plan;
        }
        return new JpegLineCropBatch(path, source.Bytes, source.Checksum, requests, plans, width);
    }

    public LineCropper.ExtractedLine Extract(int index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var plan = _plans[index];
        var request = _requests[index];
        if (_fallback is null && (_band is null || index < _first || index >= _end))
            ReadBand(index);
        return _fallback is { } full
            ? LineCropper.Extract(full.Bitmap, request.Points, request.Parameters)
            : LineCropper.ExtractFromBand(_band!, _top, plan, request.Points, request.Parameters);
    }

    private void ReadBand(int index)
    {
        _band?.Dispose();
        _band = null;
        var first = _plans[index];
        _top = first.Top;
        int bottom = first.Top + first.Height;
        _first = index;
        _end = index + 1;
        // A long group is split by its source pixel budget. A single larger crop
        // retains its original size and its own band. Reading order never changes.
        while (_end < _plans.Length)
        {
            var next = _plans[_end];
            int top = Math.Min(_top, next.Top);
            int end = Math.Max(bottom, next.Top + next.Height);
            if (end - top > _bandHeight) break;
            _top = top;
            bottom = end;
            _end++;
        }
        using var codec = ImageDecoder.OpenSnapshotJpeg(_bytes);
        if (codec is not null)
            _band = ImageDecoder.TryDecodeBgraBand(codec, _top, bottom - _top);
        if (_band is null)
            _fallback = ImageDecoder.DecodeSnapshot(_bytes, _path, SourceChecksum);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _band?.Dispose();
        _fallback?.Dispose();
    }
}
