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
/// annotation whenever automatic layout fails"). Runs layout detection on a surface's capture
/// and creates page or column regions with detected lines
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
        EntityId? expectedFrame = null, bool alternateOnFusedSlope = false, bool preservePrimaryRows = false,
        bool requireColumnSplit = false, bool recoverTiltedGutter = false, int? columnGutterX = null,
        IReadOnlyList<int>? columnGutters = null, bool checkFourColumns = false)
    {
        if (requireColumnSplit && !detectColumns)
            throw new ArgumentException("A required column split needs column detection.");
        if (recoverTiltedGutter && (!detectColumns || model is null))
            throw new ArgumentException("Tilted-gutter recovery requires column detection and a learned layout model.");
        bool suppliedGutters = columnGutterX is not null || columnGutters is not null;
        if (checkFourColumns && (!detectColumns || model is null || suppliedGutters))
            throw new ArgumentException("Four-column search requires a learned column layout with automatic gutters.");
        if (suppliedGutters && (!detectColumns || model is null || recoverTiltedGutter))
            throw new ArgumentException("Supplied gutters require a learned column layout without automatic tilted-gutter recovery.");
        if (columnGutters is not null && (columnGutterX is not null || columnGutters.Count is < 2 or > 3))
            throw new ArgumentOutOfRangeException(nameof(columnGutters), "Supply either one gutter or a list of two or three gutters.");
        if (preservePrimaryRows && !alternateOnFusedSlope)
            throw new ArgumentException("Primary row preservation requires fused-slope alternate selection.");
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
                Message = requireColumnSplit || suppliedGutters ? "Select the primary capture before detecting columns."
                    : "Select the primary capture before detecting layout with line recovery.",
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
        int[] MapGutters(IReadOnlyList<int> sourceGutters, string parameter)
        {
            int minimumWidth = (int)Math.Ceiling(decoded.OriginalWidth * .05);
            int previousSource = 0, previousPreview = 0;
            var mapped = new int[sourceGutters.Count];
            for (int i = 0; i < sourceGutters.Count; i++)
            {
                int sourceX = sourceGutters[i];
                if (sourceX - (long)previousSource < minimumWidth || sourceX > decoded.OriginalWidth - minimumWidth)
                    throw new ArgumentOutOfRangeException(parameter,
                        "Place gutters from left to right and leave at least 5% of the image width in each column.");
                int previewX = (int)Math.Round(sourceX * decoded.ScaleX, MidpointRounding.AwayFromZero);
                if (previewX <= previousPreview || previewX >= decoded.Bitmap.Width)
                    throw new ArgumentOutOfRangeException(parameter, "Increase the preview resolution to separate the supplied gutters.");
                mapped[i] = previousPreview = previewX;
                previousSource = sourceX;
            }
            return mapped;
        }
        int? previewGutter = columnGutterX is int sourceX ? MapGutters([sourceX], nameof(columnGutterX))[0] : null;
        var previewGutters = columnGutters is null ? null : MapGutters(columnGutters, nameof(columnGutters));
        var writingArea = isolateWritingArea ? BodyProfileLineRecovery.HorizontalWritingArea(decoded.Bitmap) : null;
        using var isolated = writingArea.HasValue ? new SKBitmap() : null;
        if (isolated is not null && writingArea is { } cropArea && !decoded.Bitmap.ExtractSubset(isolated, cropArea))
            throw new InvalidDataException("Could not read the writing area in the decoded capture.");

        (LayoutResult Layout, HashSet<EntityId> Review) DetectAndRecover(SKBitmap bitmap, PatchLayoutModel? detector)
        {
            if (detector is not null && previewGutter is int suppliedBoundary)
                return (detector.DetectColumnsAt(bitmap, suppliedBoundary, rtlColumns), []);
            if (detector is not null && previewGutters is not null)
                return (detector.DetectColumnsAt(bitmap, previewGutters, rtlColumns), []);
            var layout = detector is null
                ? ProjectionProfileLayout.Detect(bitmap,
                    new ProjectionProfileLayout.Options
                    {
                        DetectColumns = detectColumns,
                        RightToLeftColumns = rtlColumns,
                    })
                : detectColumns ? detector.DetectColumns(bitmap, rtlColumns, recoverTiltedGutter, checkFourColumns) : detector.Detect(bitmap);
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
                    (result, unresolved) = preservePrimaryRows
                        ? PreservePrimaryRows((result, unresolved), completed, decoded.Bitmap.Width, decoded.Bitmap.Height)
                        : completed;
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

        if (((requireColumnSplit || suppliedGutters) && result.ColumnBoundary is null && result.TiltedSplit is null &&
                result.VerticalColumns.Count == 0) ||
            ((recoverPeriodicLines || alternateOnFusedSlope) && result.Lines.Count == 0))
            return new Outcome(project, surface, 0, result.Method) { AlternateModelDecision = decision };

        double scaleX = decoded.ScaleX, scaleY = decoded.ScaleY;
        int originalWidth = decoded.OriginalWidth, originalHeight = decoded.OriginalHeight;

        NativeRegion Region(double topLeft, double bottomLeft, double topRight, double bottomRight, int order) => new()
        {
            Id = new EntityId(EntityKind.Region, Guid.NewGuid().ToString("N")[..12]),
            FrameRef = capture.Frame.ImageRef,
            Polygon =
            [
                new PointD(topLeft, 0),
                new PointD(topRight, 0),
                new PointD(bottomRight, originalHeight),
                new PointD(bottomLeft, originalHeight),
            ],
            LayoutSource = LayoutSource.Automatic,
            ReadingOrderIndex = order,
        };

        TiltedColumnSplit? split = result.TiltedSplit;
        if (split is null && result.ColumnBoundary is { } boundary)
        {
            int leftCount = result.Lines.Count(line => line.Right <= boundary);
            split = new TiltedColumnSplit(boundary, boundary, rtlColumns ? result.Lines.Count - leftCount : leftCount);
        }
        (NativeRegion Region, int LineCount)[] columnsWithLines;
        if (result.VerticalColumns.Count > 0)
        {
            int[]? sourceEdges = columnGutters is null ? null : [0, .. columnGutters, originalWidth];
            columnsWithLines = new (NativeRegion, int)[result.VerticalColumns.Count];
            for (int index = 0; index < columnsWithLines.Length; index++)
            {
                int column = rtlColumns ? columnsWithLines.Length - 1 - index : index;
                var vertical = result.VerticalColumns[index];
                double left = sourceEdges is null ? vertical.Left / scaleX : sourceEdges[column];
                double right = sourceEdges is null ? vertical.Right / scaleX : sourceEdges[column + 1];
                columnsWithLines[index] = (Region(left, left, right, right, index), vertical.LineCount);
            }
        }
        else if (split is { } columns)
        {
            double top = columns.TopX / scaleX, bottom = columns.BottomX / scaleX;
            var left = Region(0, 0, top, bottom, rtlColumns ? 1 : 0);
            var right = Region(top, bottom, originalWidth, originalWidth, rtlColumns ? 0 : 1);
            columnsWithLines =
            [
                (rtlColumns ? right : left, columns.FirstRegionLineCount),
                (rtlColumns ? left : right, result.Lines.Count - columns.FirstRegionLineCount),
            ];
        }
        else
        {
            columnsWithLines = [(Region(0, 0, originalWidth, originalWidth, 0), result.Lines.Count)];
        }

        var regions = columnsWithLines.Select(column => column.Region).ToArray();
        NativeLine Line(DetectedLine detected, NativeRegion region, double minimumX, double maximumX)
        {
            double left = Math.Max(detected.Left / scaleX, minimumX);
            double right = Math.Min(detected.Right / scaleX, maximumX);
            double top = detected.Top / scaleY, bottom = detected.Bottom / scaleY;
            return new NativeLine
            {
                Id = new EntityId(EntityKind.Line, Guid.NewGuid().ToString("N")[..12]),
                RegionId = region.Id,
                FrameRef = capture.Frame.ImageRef,
                Polygon = [new PointD(left, top), new PointD(right, top), new PointD(right, bottom), new PointD(left, bottom)],
                Baseline = [new PointD(left, bottom), new PointD(right, bottom)],
            };
        }
        var lines = new List<NativeLine>(result.Lines.Count);
        foreach (var (region, lineCount) in columnsWithLines)
        {
            double minimumX = columnGutters is null ? double.NegativeInfinity : region.Polygon[0].X;
            double maximumX = columnGutters is null ? double.PositiveInfinity : region.Polygon[1].X;
            int end = lines.Count + lineCount;
            for (int index = lines.Count; index < end; index++)
                lines.Add(Line(result.Lines[index], region, minimumX, maximumX));
        }

        var linesForReview = result.Lines.Zip(lines)
            .Where(pair => unresolved.Contains(pair.First.Id)).Select(pair => pair.Second.Id).ToArray();
        var updated = surface with { Regions = regions, Lines = lines };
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

    private static (LayoutResult Layout, HashSet<EntityId> Review) PreservePrimaryRows(
        (LayoutResult Layout, HashSet<EntityId> Review) primary,
        (LayoutResult Layout, HashSet<EntityId> Review) alternate, int width, int height)
    {
        var matches = SingleColumnLayoutSelection.MatchRetainablePrimaryRows(primary.Layout.Lines, alternate.Layout.Lines);
        if (matches.Count == 0)
            return alternate;

        var lines = alternate.Layout.Lines.ToArray();
        var review = new HashSet<EntityId>(alternate.Review);
        foreach (var match in matches)
        {
            var retained = primary.Layout.Lines[match.PrimaryIndex];
            var replaced = lines[match.AlternateIndex];
            // Keep the alternate sequence's IDs unique, but carry the chosen crop's review state.
            lines[match.AlternateIndex] = retained with { Id = replaced.Id, OrderIndex = replaced.OrderIndex };
            if (primary.Review.Contains(retained.Id))
                review.Add(replaced.Id);
            else
                review.Remove(replaced.Id);
        }
        if (!BodyProfileLineRecovery.ShortensTallestCropWithoutLosingRows(primary.Layout.Lines, lines, width, height))
            return alternate;

        const string method = "preserved-primary-rows";
        return (alternate.Layout with
        {
            Lines = lines,
            Method = $"{alternate.Layout.Method}+{method}",
            ParametersHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{primary.Layout.ParametersHash}:{alternate.Layout.ParametersHash}:{method}"))),
        }, review);
    }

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
