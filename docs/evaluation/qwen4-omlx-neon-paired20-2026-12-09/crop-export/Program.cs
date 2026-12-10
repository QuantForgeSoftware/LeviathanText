using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using LeviathanText.Imaging;
using SkiaSharp;

using var decoded = ImageDecoder.Decode(args[0]);
var doc = XDocument.Load(args[1]);
if (doc.Descendants().Any(e => e.Name.LocalName is "Unicode" or "TextEquiv"))
    throw new InvalidDataException("No text annotations may enter optical jobs.");
Directory.CreateDirectory(args[2]);
var receipts = new List<object>();
foreach (var row in doc.Descendants().Where(e => e.Name.LocalName == "TextLine"))
{
    var coordinates = row.Elements().Single(e => e.Name.LocalName == "Coords").Attribute("points")!.Value;
    var points = coordinates.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(point =>
    {
        var xy = point.Split(',');
        return new SKPoint(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
    }).ToArray();
    using var crop = LineCropper.Extract(decoded.Bitmap, points,
        new LineCropper.CropParameters { WhiteOutsidePolygon = true }).Bitmap;
    using var image = SKImage.FromBitmap(crop);
    using var png = image.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidDataException("Cannot encode native crop.");
    File.WriteAllBytes(Path.Combine(args[2], $"crop-{receipts.Count + 1:000}.png"), png.ToArray());
    receipts.Add(new { id = row.Attribute("id")!.Value, byteCount = png.Size,
        sha256 = Convert.ToHexStringLower(SHA256.HashData(png.ToArray())), width = crop.Width, height = crop.Height });
}
Console.WriteLine(JsonSerializer.Serialize(receipts));
