using System.Text.Json;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;

namespace LeviathanText.Cli;

/// <summary>Explicit source-only body recovery with machine geometry provenance.</summary>
internal static class DenseBodyRecovery
{
    internal static int Write(string[] args, bool isolate = false, bool paper = false)
    {
        string command = paper ? "recover-paper-body" : isolate ? "recover-isolated-body" : "recover-dense-body";
        string method = paper ? BodyProfileLineRecovery.PaperGeometryMethod : isolate ? BodyProfileLineRecovery.IsolatedMethod : BodyProfileLineRecovery.DenseMethod;
        if (args is not [var input, var output, "--image", var image])
            throw new ArgumentException($"Use image {command} <layout.page.xml> <new-directory> --image <photo>.");
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        if (Path.Exists(directory) || new FileInfo(directory).LinkTarget is not null)
            throw new IOException("The recovered layout directory already exists. Choose a new path.");
        var (content, inputHash) = NeonOpticalArchive.ReadLayout(input);
        if (LegacyFormats.Detect(content) != LegacyFormat.Page)
            throw new ArgumentException("Dense body recovery requires PAGE XML.");
        using var decoded = ImageDecoder.Decode(image);
        var captureId = new EntityId(EntityKind.Capture, "dense-body");
        var page = PageXml.Import(content, captureId, decoded.SourceChecksum);
        int width = decoded.Bitmap.Width, height = decoded.Bitmap.Height;
        if (page.WidthPx != width || page.HeightPx != height)
            throw new InvalidDataException("The PAGE layout must match the image frame.");
        if (page.Revisions.Count > 0 || page.Unsupported.Any(issue => issue.Severity == PageXml.IssueSeverity.Loss))
            throw new InvalidDataException("Dense body recovery requires untranscribed PAGE without unsupported elements.");
        var proposal = page.Regions.Count != 1 ||
            page.Regions.Any(r => r.Direction is TextDirection.VerticalTopToBottom or TextDirection.VerticalBottomToTop) ||
            page.Lines.Any(l => l.Direction is TextDirection.VerticalTopToBottom or TextDirection.VerticalBottomToTop)
            ? new BodyProfileLineRecovery.DenseBody("not-single-horizontal-writing-region", 0, [])
            : isolate || paper
                ? Propose(page.Lines.Select(line =>
                    new SkiaSharp.SKRectI((int)Math.Floor(line.Polygon.Min(p => p.X)),
                        (int)Math.Floor(line.Polygon.Min(p => p.Y)),
                        (int)Math.Ceiling(line.Polygon.Max(p => p.X)),
                        (int)Math.Ceiling(line.Polygon.Max(p => p.Y)))).ToArray())
                : BodyProfileLineRecovery.ProposeDenseBody(decoded.Bitmap, page.Lines.Count);
        BodyProfileLineRecovery.DenseBody Propose(SkiaSharp.SKRectI[] rectangles) => paper
            ? BodyProfileLineRecovery.ProposePaperSourceGeometry(decoded.Bitmap, rectangles)
            : BodyProfileLineRecovery.ProposeIsolatedBody(decoded.Bitmap, rectangles);
        bool adopted = proposal.Lines.Count > 0;
        string staging = directory + $".{Guid.NewGuid():N}.tmp";
        Directory.CreateDirectory(staging);
        try
        {
            if (adopted)
            {
                var capture = new NativeCapture
                {
                    Id = captureId, ImageLocation = Path.GetFileName(image),
                    Frame = new CoordinateFrame { ImageRef = captureId, ImageChecksum = decoded.SourceChecksum },
                    WidthPx = width, HeightPx = height,
                };
                var points = proposal.Lines.SelectMany(line => line.Polygon).ToArray();
                int left = points.Min(p => p.X), right = points.Max(p => p.X);
                int top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
                var region = page.Regions[0] with
                {
                    FrameRef = captureId,
                    Polygon = [new(left, top), new(right, top), new(right, bottom), new(left, bottom)],
                    LayoutSource = LayoutSource.Automatic,
                };
                var lines = proposal.Lines.Select((line, index) => new NativeLine
                {
                    Id = new EntityId(EntityKind.Line, $"dense-line-{index + 1:D3}"), RegionId = region.Id, FrameRef = captureId,
                    Polygon = line.Polygon.Select(p => new PointD(p.X, p.Y)).ToArray(),
                    Baseline = line.Baseline.Select(p => new PointD(p.X, p.Y)).ToArray(),
                }).ToArray();
                var surface = new NativeSurface
                {
                    Id = new EntityId(EntityKind.Surface, "dense-body"), Kind = "codex-page",
                    Captures = [capture], Regions = [region], Lines = lines,
                };
                string layout = Path.Combine(staging, "layout.page.xml");
                File.WriteAllText(layout, PageXml.Export(surface, capture, []));
                SuppliedBaselineManifest.WriteFromPage([layout, Path.Combine(staging, "baselines.json"),
                    "--generated-by", method, "--all-lines", "--image", Path.GetFullPath(image)]);
            }
            var decision = new
            {
                status = adopted ? "adopted" : "abstained", reason = proposal.Reason,
                method,
                inputLines = page.Lines.Count, outputLines = adopted ? proposal.Lines.Count : page.Lines.Count,
                sourceImageSha256 = decoded.SourceChecksum.Digest, sourcePageSha256 = inputHash,
                pitch = proposal.Pitch,
            };
            File.WriteAllText(Path.Combine(staging, "decision.json"), JsonSerializer.Serialize(decision,
                new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Directory.Move(staging, directory);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
        Console.WriteLine(adopted ? $"Recovered {proposal.Lines.Count} body lines." : $"Body recovery abstained: {proposal.Reason}.");
        return 0;
    }
}
