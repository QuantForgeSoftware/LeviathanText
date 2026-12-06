using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;

namespace LeviathanText.Application;

/// <summary>Review possibly fused lines in a locally available, single-column capture.</summary>
public static class FusedLineReview
{
    public sealed record Item(EntityId LineId, int Position);

    public static IReadOnlyList<Item> Find(NativeProject project, EntityId surfaceId, long maxPixels = 12_000_000,
        EntityId? expectedFrame = null)
    {
        var surface = NativeImageTarget.Surface(project, surfaceId);
        if (surface.Regions.Count != 1)
            throw new ArgumentException("Fused-line review requires one single-column region.");
        var region = surface.Regions[0];
        if (expectedFrame is { } frame && frame != region.FrameRef)
            throw new ArgumentException("The active capture must match the line geometry frame.");
        if (surface.Lines.Any(line => line.RegionId != region.Id || line.FrameRef != region.FrameRef))
            throw new ArgumentException("Fused-line review requires all line boxes in the region's capture frame.");
        var capture = NativeImageTarget.CaptureForFrame(project, surface, region.FrameRef);
        if (!File.Exists(capture.ImageLocation))
            throw new FileNotFoundException("Fused-line review requires a local capture.", capture.ImageLocation);
        using var image = ImageDecoder.DecodeBounded(capture.ImageLocation, maxPixels,
            ImageResolver.LocalChecksumVerifier(capture));
        CaptureDisplayService.ValidateObservedFrameDimensions(project, region.FrameRef, image.OriginalWidth, image.OriginalHeight);
        var detected = surface.Lines.Select((line, index) =>
        {
            if (line.Polygon.Count < 3 || line.Polygon.Any(p =>
                    !double.IsFinite(p.X) || !double.IsFinite(p.Y) ||
                    p.X < 0 || p.Y < 0 || p.X > image.OriginalWidth || p.Y > image.OriginalHeight))
                throw new ArgumentException($"Line {line.Id} needs a valid polygon in the capture frame.");
            int left = (int)Math.Floor(line.Polygon.Min(p => p.X) * image.ScaleX);
            int right = Math.Min(image.Bitmap.Width, (int)Math.Ceiling(line.Polygon.Max(p => p.X) * image.ScaleX));
            int top = (int)Math.Floor(line.Polygon.Min(p => p.Y) * image.ScaleY);
            int bottom = Math.Min(image.Bitmap.Height, (int)Math.Ceiling(line.Polygon.Max(p => p.Y) * image.ScaleY));
            if (left >= right || top >= bottom)
                throw new ArgumentException($"Line {line.Id} has an empty review crop.");
            return new DetectedLine
            {
                Id = line.Id,
                Left = left,
                Top = top,
                Right = right,
                Bottom = bottom,
                OrderIndex = index,
            };
        }).ToArray();
        FusedLineSplitter.Split(image.Bitmap, new LayoutResult(detected, "saved-layout", string.Empty),
            out var reviewIndices, applyCuts: false);
        return reviewIndices.Select(index => new Item(detected[index].Id, index + 1)).ToArray();
    }
}
