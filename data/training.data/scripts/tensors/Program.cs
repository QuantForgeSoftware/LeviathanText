using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Imaging;
using LeviathanText.Recognition;
using SkiaSharp;

using var decoded = ImageDecoder.Decode(args[0]);
var layout = XDocument.Load(args[1]);
if (layout.Descendants().Any(e => e.Name.LocalName is "TextEquiv" or "Unicode"))
    throw new InvalidDataException("OCR input contains text labels.");
var output = args[2];
Directory.CreateDirectory(output);
var records = new List<object>();
foreach (var row in layout.Descendants().Where(e => e.Name.LocalName == "TextLine"))
{
    var points = row.Elements().Single(e => e.Name.LocalName == "Coords").Attribute("points")!.Value
        .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p =>
        {
            var xy = p.Split(',');
            return new SKPoint(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
        }).ToArray();
    using var crop = LineCropper.Extract(decoded.Bitmap, points).Bitmap;
    var line = LinePreprocessor.Apply(crop, LinePreprocessingProfile.NomikosCalamari());
    var data = new byte[checked(line.Height * line.Width)];
    for (int x = 0; x < line.Width; x++)
        for (int y = 0; y < line.Height; y++) data[x * line.Height + y] = checked((byte)MathF.Round(line[y, x] * 255f));
    var filename = $"{records.Count+1:000}.bin";
    File.WriteAllBytes(Path.Combine(output, filename), data);
    records.Add(new { id = row.Attribute("id")!.Value, box = new[] { (int)Math.Floor(points.Min(p=>p.X)), (int)Math.Floor(points.Min(p=>p.Y)), (int)Math.Ceiling(points.Max(p=>p.X)), (int)Math.Ceiling(points.Max(p=>p.Y)) }, filename, height = line.Height, width = line.Width });
}
File.WriteAllText(Path.Combine(output,"tensors.json"), JsonSerializer.Serialize(records));
