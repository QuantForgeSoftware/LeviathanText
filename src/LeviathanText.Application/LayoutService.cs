using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using SkiaSharp;

namespace LeviathanText.Application;

/// <summary>
/// Automatic layout stage (todo Phase 1: layout inference; "manual line/region
/// annotation whenever automatic layout fails"). Runs the measured projection detector
/// on a surface's capture and creates one page region with detected lines
/// (LayoutSource = Automatic, confidence none — a heuristic has no probability claim).
///
/// Refuses to overwrite existing layout: detection appends only to a surface without
/// regions, so manual work is never silently replaced.
/// </summary>
public sealed class LayoutService(IProjectStore store, ImageResolver? imageResolver = null)
{
    public sealed record Outcome(NativeProject Project, NativeSurface Surface, int LineCount, string Method)
    {
        public IReadOnlyList<EntityId> LinesForReview { get; init; } = [];
        public SingleColumnLayoutSelection.Decision? AlternateModelDecision { get; init; }
    }

    public Outcome Detect(NativeProject project, EntityId surfaceId, long maxPixels = 12_000_000,
        PatchLayoutModel? model = null, bool detectColumns = false, bool rtlColumns = false,
        bool recoverFusedBands = false, bool splitFusedLines = false, bool recoverEdgeLines = false,
        bool recoverPeriodicLines = false, bool recoverFirstLine = false, PatchLayoutModel? alternateModel = null,
        bool recoverBodyLines = false, bool trimHorizontalMargins = false, bool isolateWritingArea = false,
        EntityId? expectedFrame = null, bool alternateOnFusedSlope = false)
    {
        if (trimHorizontalMargins && (detectColumns || rtlColumns))
            throw new ArgumentException("Horizontal margin trimming requires single-column detection.");
        if (isolateWritingArea && (detectColumns || rtlColumns))
            throw new ArgumentException("Writing-area isolation requires single-column detection.");
        if (alternateModel is not null && (model is null || detectColumns || rtlColumns))
            throw new ArgumentException("An alternate layout model requires a primary learned model and single-column detection.");
        if (alternateOnFusedSlope && alternateModel is null)
            throw new ArgumentException("Fused-slope selection requires an alternate layout model.");
        if ((recoverFusedBands || splitFusedLines) && (model is null || detectColumns || rtlColumns))
            throw new ArgumentException("Fused-band recovery requires a learned layout model and single-column detection.");
        if (recoverFusedBands && splitFusedLines)
            throw new ArgumentException("Choose one fused-line recovery method per detection.");
        if (recoverEdgeLines && !splitFusedLines)
            throw new ArgumentException("Local edge recovery requires local fused-line splitting.");
        if (recoverPeriodicLines && !recoverEdgeLines)
            throw new ArgumentException("Periodic line recovery requires local fused-line splitting and edge recovery.");
        if (recoverFirstLine && !recoverPeriodicLines)
            throw new ArgumentException("First-line recovery requires periodic line recovery.");
        if (recoverBodyLines && !recoverFirstLine)
            throw new ArgumentException("Body line recovery requires first-line recovery and its local layout passes.");

        var surface = NativeImageTarget.Surface(project, surfaceId);

        if (surface.Regions.Count > 0)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation,
                Scope = surfaceId.ToString(),
                Details = new Dictionary<string, string> { ["regions"] = surface.Regions.Count.ToString() },
                Message = "Surface already has layout; automatic detection never overwrites manual work.",
            });

        var capture = NativeImageTarget.Capture(project, surface, "Surface has no capture to detect layout against.");
        if (expectedFrame is { } frame && capture.Frame.ImageRef != frame)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.FrameUnregistered,
                Scope = surfaceId.ToString(),
                Message = "Select the primary capture before detecting layout with line recovery.",
            });

        // Remote captures (e.g. IIIF imports) are fetched once into the checksummed cache.
        if (!File.Exists(capture.ImageLocation) && imageResolver is not null)
        {
            var resolved = imageResolver.EnsureLocal(project, surfaceId);
            project = resolved.Project;
            surface = resolved.Surface;
            capture = resolved.Capture;
        }

        if (!File.Exists(capture.ImageLocation))
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = capture.ImageLocation,
                Message = "Capture image is not readable on this host.",
            });

        // Bound memory: very large captures are detected on a scaled preview and all
        // coordinates are mapped back to the original frame. Recognition still requires
        // full-resolution pixels for crops (tiled region decode is a known open item).
        using var decoded = ImageDecoder.DecodeBounded(capture.ImageLocation, maxPixels,
            ImageResolver.LocalChecksumVerifier(capture));
        CaptureDisplayService.ValidateObservedFrameDimensions(project, capture.Frame.ImageRef,
            decoded.OriginalWidth, decoded.OriginalHeight);
        var writingArea = isolateWritingArea ? BodyProfileLineRecovery.HorizontalWritingArea(decoded.Bitmap) : null;
        using var isolated = writingArea.HasValue ? new SKBitmap() : null;
        if (isolated is not null && writingArea is { } cropArea && !decoded.Bitmap.ExtractSubset(isolated, cropArea))
            throw new InvalidDataException("Could not read the writing area in the decoded capture.");

        (LayoutResult Layout, HashSet<EntityId> Review) DetectAndRecover(SKBitmap bitmap, PatchLayoutModel? detector)
        {
            var layout = detector is null
                ? ProjectionProfileLayout.Detect(bitmap,
                    new ProjectionProfileLayout.Options
                    {
                        DetectColumns = detectColumns,
                        RightToLeftColumns = rtlColumns,
                    })
                : detector.Detect(bitmap);
            return Recover(bitmap, layout, recoverFusedBands, splitFusedLines, recoverEdgeLines,
                recoverPeriodicLines, recoverFirstLine);
        }

        (LayoutResult Layout, HashSet<EntityId> Review) DetectInWritingArea(PatchLayoutModel? detector)
        {
            var primary = DetectAndRecover(decoded.Bitmap, detector);
            if (isolated is null || writingArea is not { } area)
                return primary;

            var (candidate, review) = DetectAndRecover(isolated, detector);
            if (KeepFullWidth(primary.Layout.Lines.Count, candidate.Lines.Count))
                return primary;
            string method = BodyProfileLineRecovery.WritingAreaIsolationMethod;
            return (candidate with
            {
                Lines = candidate.Lines.Select(line => line with
                {
                    Left = line.Left + area.Left,
                    Right = line.Right + area.Left,
                }).ToArray(),
                Method = $"{candidate.Method}+{method}",
                ParametersHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{candidate.ParametersHash}:{method}:{area.Left}:{area.Right}"))),
            }, review);
        }

        (LayoutResult Layout, HashSet<EntityId> Review) CompleteBodyRecovery(LayoutResult layout, HashSet<EntityId> review)
        {
            if (!recoverBodyLines)
                return (layout, review);
            var recovered = BodyProfileLineRecovery.Recover(decoded.Bitmap, layout);
            if (!ReferenceEquals(recovered, layout))
                review.Clear();
            return (recovered, review);
        }

        var (result, unresolved) = DetectInWritingArea(model);
        SingleColumnLayoutSelection.Decision? decision = null;
        if (alternateOnFusedSlope)
        {
            (result, unresolved) = CompleteBodyRecovery(result, unresolved);
            bool tilt = BodyProfileLineRecovery.HasFusedSlopedLines(decoded.Bitmap, result.Lines,
                decoded.OriginalWidth, decoded.OriginalHeight);
            decision = new(tilt, tilt ? "fused-slope" : "no-fused-slope");
            if (tilt)
            {
                var (alternate, alternateReview) = DetectInWritingArea(alternateModel);
                var completed = CompleteBodyRecovery(alternate, alternateReview);
                if (BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(result.Lines, completed.Layout.Lines,
                    decoded.Bitmap.Width, decoded.Bitmap.Height))
                    (result, unresolved) = completed;
                else
                    decision = new(false, completed.Layout.Lines.Count == 0 ? "empty-alternate" : "alternate-crop-coverage");
            }
        }
        else
        {
            if (alternateModel is not null)
            {
                var (alternate, alternateReview) = DetectInWritingArea(alternateModel);
                decision = SingleColumnLayoutSelection.Select(result.Lines, alternate.Lines,
                    decoded.Bitmap.Width, decoded.Bitmap.Height);
                if (decision.UseAlternate)
                    (result, unresolved) = (alternate, alternateReview);
            }
            (result, unresolved) = CompleteBodyRecovery(result, unresolved);
        }
        if (trimHorizontalMargins)
            result = BodyProfileLineRecovery.TrimHorizontalMargins(decoded.Bitmap, result);

        if ((recoverPeriodicLines || alternateOnFusedSlope) && result.Lines.Count == 0)
            return new Outcome(project, surface, 0, result.Method) { AlternateModelDecision = decision };

        double scaleX = decoded.ScaleX, scaleY = decoded.ScaleY;
        int originalWidth = decoded.OriginalWidth, originalHeight = decoded.OriginalHeight;

        var region = new NativeRegion
        {
            Id = new EntityId(EntityKind.Region, Guid.NewGuid().ToString("N")[..12]),
            FrameRef = capture.Frame.ImageRef,
            Polygon =
            [
                new PointD(0, 0),
                new PointD(originalWidth, 0),
                new PointD(originalWidth, originalHeight),
                new PointD(0, originalHeight),
            ],
            LayoutSource = LayoutSource.Automatic,
            ReadingOrderIndex = 0,
        };

        var lines = result.Lines.Select((detected, index) => new NativeLine
        {
            Id = new EntityId(EntityKind.Line, Guid.NewGuid().ToString("N")[..12]),
            RegionId = region.Id,
            FrameRef = capture.Frame.ImageRef,
            Polygon =
            [
                new PointD(detected.Left / scaleX, detected.Top / scaleY),
                new PointD(detected.Right / scaleX, detected.Top / scaleY),
                new PointD(detected.Right / scaleX, detected.Bottom / scaleY),
                new PointD(detected.Left / scaleX, detected.Bottom / scaleY),
            ],
            Baseline =
            [
                new PointD(detected.Left / scaleX, detected.Bottom / scaleY),
                new PointD(detected.Right / scaleX, detected.Bottom / scaleY),
            ],
        }).ToList();

        var linesForReview = result.Lines.Zip(lines)
            .Where(pair => unresolved.Contains(pair.First.Id)).Select(pair => pair.Second.Id).ToArray();
        var updated = surface with { Regions = [region], Lines = lines };
        var withUpdated = project with
        {
            Objects = [.. project.Objects.Select(o => o.Surfaces.Any(s => s.Id == surfaceId)
                ? o with { Surfaces = [.. o.Surfaces.Select(s => s.Id == surfaceId ? updated : s)] }
                : o)],
        };
        withUpdated = withUpdated with { Version = store.SaveProject(withUpdated) };
        return new Outcome(withUpdated, updated, lines.Count, result.Method)
        {
            LinesForReview = linesForReview,
            AlternateModelDecision = decision,
        };
    }

    internal static bool KeepFullWidth(int fullRows, int isolatedRows) =>
        isolatedRows == 0 || (fullRows - isolatedRows >= 4 && isolatedRows < 0.85 * fullRows);

    private static (LayoutResult Layout, HashSet<EntityId> Review) Recover(SKBitmap bitmap,
        LayoutResult result, bool recoverFusedBands, bool splitFusedLines, bool recoverEdgeLines,
        bool recoverPeriodicLines, bool recoverFirstLine)
    {
        if (recoverFusedBands)
        {
            var projection = ProjectionProfileLayout.Detect(bitmap);
            static PatchProjectionRecovery.Band Band(DetectedLine line) => new(line.Top, line.Bottom);
            var selection = PatchProjectionRecovery.Select(
                result.Lines.Select(Band).ToArray(), projection.Lines.Select(Band).ToArray());
            if (selection.Recovered)
                result = result with
                {
                    Lines = selection.Apply(result.Lines, projection.Lines),
                    Method = $"{result.Method}+{PatchProjectionRecovery.Method}",
                    ParametersHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                        $"{result.ParametersHash}:{projection.ParametersHash}:{PatchProjectionRecovery.Method}"))),
                };
        }
        var unresolved = new HashSet<EntityId>();
        if (splitFusedLines)
        {
            result = FusedLineSplitter.Split(bitmap, result, out var reviewIndices);
            unresolved.UnionWith(reviewIndices.Select(index => result.Lines[index].Id));
        }
        if (recoverEdgeLines)
            result = LocalLineEdgeRecovery.Recover(bitmap, result);
        if (recoverPeriodicLines)
        {
            result = PeriodicLineRecovery.Recover(bitmap, result, out var remnantIndices);
            unresolved.UnionWith(remnantIndices.Select(index => result.Lines[index].Id));
        }
        if (recoverFirstLine)
            result = LocalLineEdgeRecovery.RecoverFirstLine(bitmap, result);
        return (result, unresolved);
    }
}
