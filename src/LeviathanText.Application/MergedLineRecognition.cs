using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Application;

/// <summary>Re-recognizes only supported splits of existing guarded body crops.</summary>
internal static class MergedLineRecognition
{
    private const string Method = "merged-body-split-v1";

    internal static GuardedPageOcrResult Apply(SKBitmap page, IOcrLineModel model, GuardedPageOcrResult result)
    {
        var layout = result.ChosenLayout;
        var seams = MergedBodyLines.Find(page, layout);
        var triples = MergedBodyLines.FindTriples(page, layout);
        var lengths = result.Lines.Select(l => LetterCount(l.Text)).Where(n => n > 0).Order().ToArray();
        int minimumLetters = lengths.Length == 0 ? 5 : Math.Max(5, lengths[lengths.Length / 2] / 3);
        bool dropCatchword = result.Lines.Count >= 5
            && LetterCount(result.Lines[^1].Text) < minimumLetters
            && MergedBodyLines.IsRightCatchword(page, layout);
        if (seams.Count == 0 && triples.Count == 0 && !dropCatchword)
            return result;

        var lines = new List<GuardedOcrLine>();
        var boxes = new List<DetectedLine>();
        var accepted = new List<string>();
        var expanded = new List<int>();
        var heights = layout.Lines.Select(b => b.Height).Order().ToArray();
        int bodyHeight = heights[heights.Length / 2];
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            if (dropCatchword && i == layout.Lines.Count - 1)
            {
                Console.Error.WriteLine($"layout recovery: {Method} excluded right catchword box={i}");
                continue;
            }
            var box = layout.Lines[i];
            var original = result.Lines[i];
            // Keep an established two-row split. Try a three-way split on taller
            // boxes where a single seam could not safely separate the writing.
            MergedBodyLines.Seam[]? cuts = seams.TryGetValue(i, out var seam)
                ? [seam]
                : triples.GetValueOrDefault(i);

            // After excluding the footer, the adjacent body rows are safe to
            // inspect for edge ink. When the last box is fused, inspect it too.
            // In both cases the source bottom stays fixed above the catchword.
            bool tail = (dropCatchword && i >= layout.Lines.Count - 3)
                || (cuts is not null && i == layout.Lines.Count - 1 && box.Bottom > page.Height * .85);
            var cropBox = tail && i > 0 ? ExtendTail(page, box, layout.Lines[i - 1].Bottom, bodyHeight) : box;
            if (cuts is not null)
            {
                var cropCuts = cuts.Select(c => c with
                    { RightY = c.RowAt(cropBox.Right - box.Left - 1, box.Right - box.Left - 1) }).ToArray();
                if (cropCuts[^1].RightY >= cropBox.Bottom || cropCuts[0].RightY <= cropBox.Top
                    || cropCuts.Zip(cropCuts.Skip(1), (first, second) => first.RightY >= second.RightY).Any(crosses => crosses))
                {
                    cropBox = box;
                    cropCuts = cuts;
                }
                var batch = model.StartBatch();
                var hashes = new string[cropCuts.Length + 1];
                var rightEdge = cropBox.Right > box.Right ? PaperEdge(page, box.Right, cropBox) : null;
                for (int part = 0; part < hashes.Length; part++)
                {
                    using var crop = Extract(page, cropBox,
                        part == 0 ? null : cropCuts[part - 1],
                        part == cropCuts.Length ? null : cropCuts[part], rightEdge);
                    batch.Add(crop);
                    hashes[part] = LineCropper.ChecksumOfBitmap(crop).Digest;
                }
                var readings = batch.Complete();
                var recoveredLengths = readings.Select(reading => LetterCount(reading.Text)).ToArray();
                if (recoveredLengths.All(length => length >= minimumLetters)
                    && recoveredLengths.Sum() > LetterCount(original.Text) + minimumLetters / 2)
                {
                    for (int part = 0; part < hashes.Length; part++)
                    {
                        var partBox = cropBox with
                        {
                            Id = new EntityId(EntityKind.Line, $"merged{box.Top:x}-{i:x}-{part}"),
                            Top = part == 0 ? cropBox.Top : Math.Min(cropCuts[part - 1].LeftY, cropCuts[part - 1].RightY),
                            Bottom = part == cropCuts.Length ? cropBox.Bottom : Math.Max(cropCuts[part].LeftY, cropCuts[part].RightY),
                        };
                        boxes.Add(partBox);
                        var reading = readings[part];
                        lines.Add(new GuardedOcrLine(partBox.Left, partBox.Top, partBox.Right, partBox.Bottom,
                            reading.Text, reading.Graphemes, hashes[part]));
                    }
                    string geometry = string.Join("/", cropCuts.Select(c => $"{c.LeftY},{c.RightY}"));
                    accepted.Add($"{i}:{geometry}");
                    if (cropBox != box)
                        expanded.Add(i);
                    Console.Error.WriteLine(
                        $"layout recovery: {Method} box={i} seam={geometry} support={cropCuts.Min(c => c.SupportingStrips)}");
                    continue;
                }
                Console.Error.WriteLine(
                    $"layout recovery: {Method} kept box={i}; split readings lack body-length rows or text gain");
            }
            else if (cropBox != box)
            {
                SKPoint[] points = [new(cropBox.Left, cropBox.Top), new(cropBox.Right, cropBox.Top),
                    new(cropBox.Right, cropBox.Bottom), new(cropBox.Left, cropBox.Bottom)];
                var extracted = LineCropper.Extract(page, points, new LineCropper.CropParameters
                    { MaxVerticalPaddingPx = 0, HorizontalMarginPx = 0 });
                using var crop = extracted.Bitmap;
                var batch = model.StartBatch();
                batch.Add(crop);
                var reading = batch.Complete()[0];
                if (LetterCount(reading.Text) >= minimumLetters && LetterCount(reading.Text) >= LetterCount(original.Text) - 2)
                {
                    expanded.Add(i);
                    boxes.Add(cropBox);
                    lines.Add(new GuardedOcrLine(cropBox.Left, cropBox.Top, cropBox.Right, cropBox.Bottom,
                        reading.Text, reading.Graphemes, extracted.DerivativeChecksum.Digest));
                    continue;
                }
            }
            boxes.Add(box);
            lines.Add(original);
        }

        if (accepted.Count == 0 && expanded.Count == 0 && !dropCatchword)
            return result;
        string summary = (accepted.Count > 0 ? $";{Method}={string.Join("|", accepted)}" : "")
            + (expanded.Count > 0 ? $";body-edge-extension={string.Join(",", expanded)}" : "")
            + (dropCatchword ? ";right-catchword-excluded" : "");
        string parameters = $"{layout.ParametersHash}:{summary}";
        return result with
        {
            Lines = lines,
            ChosenLayout = layout with
            {
                Lines = boxes.Select((box, index) => box with { OrderIndex = index }).ToArray(),
                Method = $"{layout.Method}+{Method}",
                ParametersHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(parameters))),
            },
            Reason = $"{result.Reason}{summary}",
        };
    }

    private static int LetterCount(string text) => text.EnumerateRunes().Count(Rune.IsLetter);

    private static DetectedLine ExtendTail(SKBitmap page, DetectedLine box, int previousBottom, int bodyHeight)
    {
        int top = box.Top, right = box.Right;
        int topLimit = Math.Max(previousBottom + 1, box.Top - bodyHeight / 3);
        if (topLimit < top && top >= 4)
        {
            int crossing = 0;
            for (int x = box.Left; x < box.Right; x += 3)
            {
                if (Darkest(page, x, top - 4, top) < 142 && Darkest(page, x, top, top + 4) < 142
                    && Brightest(page, x, topLimit, Math.Min(box.Bottom, top + 16)) > 153)
                    crossing++;
            }
            if (crossing >= 4)
                top = topLimit;
        }

        // Only grow right from existing ink. Reject columns that are mostly
        // off the parchment, and stop at the first clear space after the ink.
        int rightLimit = Math.Min(page.Width, right + bodyHeight);
        if (rightLimit > right && EdgeInk(page, right - 1, top, box.Bottom))
        {
            for (int x = right; x < rightLimit; x++)
            {
                if (!EdgeInk(page, x, top, box.Bottom))
                {
                    if (x - right > 4)
                        break;
                    continue;
                }
                right = x + 1;
            }
        }
        return box with { Top = top, Right = right };
    }

    private static bool EdgeInk(SKBitmap page, int x, int top, int bottom)
    {
        int pale = 0, ink = 0;
        for (int y = top; y < bottom; y++)
        {
            int luma = Lightness(page, x, y);
            if (luma > 150) pale++;
            if (luma is > 30 and < 145) ink++;
        }
        return pale * 10 >= bottom - top && ink >= 2;
    }

    private static int[] PaperEdge(SKBitmap page, int originalRight, DetectedLine box)
    {
        var edge = new int[box.Height];
        for (int y = box.Top; y < box.Bottom; y++)
        {
            int right = Math.Min(page.Width - 1, box.Right + 5);
            int pale = 0;
            for (; right >= originalRight; right--)
            {
                pale = Lightness(page, right, y) >= 145 ? pale + 1 : 0;
                if (pale == 3)
                    break;
            }
            // Preserve everything inside the original box, and include a small
            // margin past the pale run for ink touching the parchment edge.
            edge[y - box.Top] = Math.Clamp(right + 5, originalRight, box.Right);
        }
        return edge;
    }

    private static int Darkest(SKBitmap page, int x, int top, int bottom)
    {
        int value = 255;
        for (int y = top; y < bottom; y++)
            value = Math.Min(value, Lightness(page, x, y));
        return value;
    }

    private static int Brightest(SKBitmap page, int x, int top, int bottom)
    {
        int value = 0;
        for (int y = top; y < bottom; y++)
            value = Math.Max(value, Lightness(page, x, y));
        return value;
    }

    private static int Lightness(SKBitmap page, int x, int y)
    {
        var c = page.GetPixel(x, y);
        return (54 * c.Red + 183 * c.Green + 19 * c.Blue) >> 8;
    }

    private static SKBitmap Extract(SKBitmap page, DetectedLine box,
        MergedBodyLines.Seam? before, MergedBodyLines.Seam? after, int[]? rightEdge)
    {
        int width = box.Right - box.Left;
        int Start(int x) => before?.RowAt(x, width - 1) ?? box.Top;
        int Stop(int x) => after?.RowAt(x, width - 1) ?? box.Bottom;
        int height = Math.Max(Stop(0) - Start(0), Stop(width - 1) - Start(width - 1));
        var crop = new SKBitmap(page.Info.WithSize(width, height));
        try
        {
            crop.Erase(SKColors.White);
            using var sourcePixels = page.PeekPixels() ?? throw new InvalidOperationException("Source pixels are unavailable.");
            using var targetPixels = crop.PeekPixels() ?? throw new InvalidOperationException("Crop pixels are unavailable.");
            var source = sourcePixels.GetPixelSpan<byte>();
            var target = targetPixels.GetPixelSpan<byte>();
            int pixelSize = page.Info.BytesPerPixel;
            for (int x = 0; x < width;)
            {
                int startY = Start(x), stopY = Stop(x);
                int end = x + 1;
                while (end < width && Start(end) == startY && Stop(end) == stopY)
                    end++;
                int offset = before is null ? height - (stopY - startY) : 0;
                for (int row = startY; row < stopY; row++)
                {
                    int rowEnd = rightEdge is null ? end : Math.Min(end, rightEdge[row - box.Top] - box.Left);
                    if (rowEnd <= x)
                        continue;
                    int count = (rowEnd - x) * pixelSize;
                    int from = row * sourcePixels.RowBytes + (box.Left + x) * pixelSize;
                    int to = (offset + row - startY) * targetPixels.RowBytes + x * pixelSize;
                    source.Slice(from, count).CopyTo(target.Slice(to, count));
                }
                x = end;
            }
            return crop;
        }
        catch
        {
            crop.Dispose();
            throw;
        }
    }
}
