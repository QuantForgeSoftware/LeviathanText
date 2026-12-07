using System.Buffers;
using SkiaSharp;
using Row = LeviathanText.Layout.ColumnLineRecovery.Row;

namespace LeviathanText.Layout;

/// <summary>Contrast-normalized layout proposals and source-frame ink checks.</summary>
internal sealed class ColumnLineInk
{
    private readonly byte[] _binary;
    public int Width { get; }
    public int Height { get; }
    public int SourceLeft { get; }

    public ColumnLineInk(SKBitmap bitmap, int sourceLeft)
    {
        Width = bitmap.Width;
        Height = bitmap.Height;
        SourceLeft = sourceLeft;
        _binary = new byte[checked(Width * Height)];
        using var gray = bitmap.ColorType == SKColorType.Gray8 ? null : bitmap.Copy(SKColorType.Gray8);
        SKBitmap pixels = gray ?? bitmap;
        var span = pixels.GetPixelSpan();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                _binary[y * Width + x] = (byte)(span[y * pixels.RowBytes + x] <= 208 ? 1 : 0);
        }
        GC.KeepAlive(pixels);
    }

    private IntegerBox ToRaster(Row band, int horizontal, bool padded)
    {
        var y = padded ? band.PaddedY : ((int)Math.Floor(band.Top), (int)Math.Ceiling(band.Bottom));
        return new IntegerBox(
            Math.Max(0, (int)Math.Floor(band.Left - SourceLeft) - horizontal),
            Math.Max(0, y.Item1),
            Math.Min(Width, (int)Math.Ceiling(band.Right - SourceLeft) + horizontal),
            Math.Min(Height, y.Item2));
    }

    public IntegerBox Padded(Row band) => ToRaster(band, horizontal: 8, padded: true);

    public int DarkCount(IntegerBox box)
    {
        if (box.Width <= 0 || box.Height <= 0)
            return 0;
        int count = 0;
        for (int y = box.Top; y < box.Bottom; y++)
        {
            var row = _binary.AsSpan(y * Width + box.Left, box.Width);
            foreach (byte pixel in row)
                count += pixel;
        }
        return count;
    }

    public Row? NarrowLeadingRow(Row band, double pitch)
    {
        IntegerBox raster = ToRaster(band, horizontal: 0, padded: false);
        List<Component> components = FindComponents(raster, pitch);
        if (components.Count == 0)
            return null;
        int first = int.MaxValue, last = int.MinValue;
        foreach (var item in components)
        {
            first = Math.Min(first, item.Left);
            last = Math.Max(last, item.Right);
        }

        return band with
        {
            Left = Math.Max(band.Left, SourceLeft + raster.Left + first - 0.25 * pitch),
            Right = Math.Min(band.Right, SourceLeft + raster.Left + last + 0.25 * pitch),
        };
    }

    public bool HasWriting(Row band, double pitch)
    {
        IntegerBox raster = ToRaster(band, horizontal: 0, padded: false);
        List<Component> components = FindComponents(raster, pitch);
        if (components.Count < 8)
            return false;
        Span<int> stripes = stackalloc int[5];
        foreach (var component in components)
        {
            int stripe = Math.Min(4, (int)(5 * component.CenterX / raster.Width));
            stripes[stripe]++;
        }

        int supported = 0;
        foreach (int count in stripes)
            if (count >= 2)
                supported++;
        return supported >= 3;
    }

    private List<Component> FindComponents(IntegerBox box, double pitch)
    {
        var components = new List<Component>();
        if (box.Width <= 0 || box.Height <= 0)
            return components;

        int width = box.Width, height = box.Height, count = checked(width * height);
        byte[] pixels = ArrayPool<byte>.Shared.Rent(count);
        int[] queue = ArrayPool<int>.Shared.Rent(count);
        try
        {
            for (int y = 0; y < height; y++)
                _binary.AsSpan((box.Top + y) * Width + box.Left, width).CopyTo(pixels.AsSpan(y * width, width));
            for (int index = 0; index < count; index++)
            {
                if (pixels[index] == 0)
                    continue;

                int head = 0, tail = 1;
                queue[0] = index;
                pixels[index] = 0;
                int left = width, right = 0, top = height, bottom = 0;
                long sumX = 0;
                while (head < tail)
                {
                    int item = queue[head++];
                    int x = item % width, y = item / width;
                    sumX += x;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x + 1);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y + 1);
                    for (int adjacentY = Math.Max(0, y - 1); adjacentY <= Math.Min(height - 1, y + 1); adjacentY++)
                    {
                        int rowOffset = adjacentY * width;
                        for (int adjacentX = Math.Max(0, x - 1); adjacentX <= Math.Min(width - 1, x + 1); adjacentX++)
                        {
                            int next = rowOffset + adjacentX;
                            if (pixels[next] == 0)
                                continue;
                            pixels[next] = 0;
                            queue[tail++] = next;
                        }
                    }
                }

                int componentHeight = bottom - top;
                if (componentHeight >= 0.10 * pitch && componentHeight <= 1.05 * pitch && right - left <= 1.35 * pitch)
                    components.Add(new Component(left, right, sumX / (double)tail));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
            ArrayPool<int>.Shared.Return(queue);
        }
        return components;
    }

    private readonly record struct Component(int Left, int Right, double CenterX);

    internal static SKBitmap NormalizeColumn(SKBitmap image, int left, int right)
    {
        using var source = new SKBitmap();
        if (!image.ExtractSubset(source, new SKRectI(left, 0, right, image.Height)))
            throw new InvalidDataException("Could not extract the registered writing column.");
        return Normalize(source);
    }

    internal static Row[] DetectRows(SKBitmap column, int left, int photoWidth, long pageBudget, PatchLayoutModel model)
    {
        long budget = Math.Max(1, (long)Math.Round(pageBudget * ((double)column.Width / photoWidth)));
        using var scaled = ScaleWhenNeeded(column, budget);
        var preview = scaled ?? column;
        double scaleX = (double)preview.Width / column.Width;
        double scaleY = (double)preview.Height / column.Height;
        return model.Detect(preview).Lines.Select(line => new Row(left + line.Left / scaleX, line.Top / scaleY,
            left + line.Right / scaleX, line.Bottom / scaleY)).ToArray();
    }

    internal readonly record struct IntegerBox(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;

        public IntegerBox Intersect(IntegerBox other) => new(Math.Max(Left, other.Left),
            Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
    }
    private static SKBitmap Normalize(SKBitmap input) =>
        LayoutContrast.Normalize(input, 18, paperLevel: 248, noiseFloor: 0, originalMix: 0);

    private static SKBitmap? ScaleWhenNeeded(SKBitmap column, long budget)
    {
        long sourcePixels = (long)column.Width * column.Height;
        if (sourcePixels <= budget)
            return null;
        double scale = Math.Sqrt((double)budget / sourcePixels);
        double roundedScale = (float)scale;
        int width = Math.Max(1, (int)Math.Round(column.Width * roundedScale));
        int height = Math.Max(1, (int)Math.Round(column.Height * roundedScale));
        if ((long)width * height > budget)
        {
            width = Math.Max(1, (int)Math.Floor(column.Width * scale));
            height = Math.Max(1, (int)Math.Floor(column.Height * scale));
            if ((long)width * height > budget)
            {
                if (width >= height)
                    width = (int)Math.Max(1, budget / height);
                else
                    height = (int)Math.Max(1, budget / width);
            }
        }

        var resized = new SKBitmap(width, height, column.ColorType, column.AlphaType);
        try
        {
            using var canvas = new SKCanvas(resized);
            canvas.DrawBitmap(column, new SKRect(0, 0, column.Width, column.Height),
                new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear));
            return resized;
        }
        catch
        {
            resized.Dispose();
            throw;
        }
    }
}
