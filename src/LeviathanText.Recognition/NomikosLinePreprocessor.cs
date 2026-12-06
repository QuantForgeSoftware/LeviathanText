using SkiaSharp;

namespace LeviathanText.Recognition;

/// <summary>Byte luminance and separable bilinear resizing matching the NOMIKOS Pillow training loader.</summary>
internal static class NomikosLinePreprocessor
{
    public static LineImage Apply(SKBitmap crop)
    {
        const int height = NomikosCalamariRecognizer.LineHeight;
        int width = Math.Max(1, checked((int)Math.Round((double)crop.Width * height / crop.Height)));
        using var image = crop.Copy(SKColorType.Rgba8888) ?? throw new InvalidDataException("Cannot decode the NOMIKOS line crop.");
        var xFilter = Filter(image.Width, width);
        var yFilter = Filter(image.Height, height);
        var intermediate = new byte[checked(image.Height * width)];
        var rgba = image.GetPixelSpan();
        var gray = new byte[image.Width];
        for (int y = 0; y < image.Height; y++)
        {
            var row = rgba.Slice(y * image.RowBytes, image.Width * 4);
            for (int x = 0; x < image.Width; x++)
                gray[x] = (byte)((19595 * row[4 * x] + 38470 * row[4 * x + 1] + 7471 * row[4 * x + 2] + 32768) >> 16);
            for (int x = 0; x < width; x++)
                intermediate[y * width + x] = FilterPixel(gray, xFilter[x], 0, 1);
        }
        var pixels = new float[checked(height * width)];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                pixels[y * width + x] = FilterPixel(intermediate, yFilter[y], x, width) / 255f;
        return new LineImage(height, width, pixels, backgroundValue: 1f);
    }

    private static byte FilterPixel(byte[] data, (int Start, int[] Weights) filter, int offset, int stride)
    {
        int sum = 1 << 21;
        for (int j = 0; j < filter.Weights.Length; j++)
            sum += data[offset + (filter.Start + j) * stride] * filter.Weights[j];
        return (byte)Math.Clamp(sum >> 22, 0, 255);
    }

    private static (int Start, int[] Weights)[] Filter(int sourceSize, int targetSize)
    {
        double scale = (double)sourceSize / targetSize;
        double support = Math.Max(1, scale);
        var table = new (int Start, int[] Weights)[targetSize];
        var weights = new double[sourceSize];
        for (int i = 0; i < targetSize; i++)
        {
            double center = (i + 0.5) * scale;
            int start = Math.Max(0, (int)(center - support + 0.5));
            int end = Math.Min(sourceSize, (int)(center + support + 0.5));
            var fixedWeights = new int[end - start];
            double total = 0;
            for (int j = start; j < end; j++)
            {
                double weight = Math.Max(0, 1 - Math.Abs((j + 0.5 - center) / support));
                weights[j - start] = weight;
                total += weight;
            }
            for (int j = 0; j < fixedWeights.Length; j++)
                fixedWeights[j] = (int)(weights[j] / total * (1 << 22) + 0.5);
            table[i] = (start, fixedWeights);
        }
        return table;
    }
}
