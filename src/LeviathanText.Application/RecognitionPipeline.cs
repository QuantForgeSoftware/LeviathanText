using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Layout;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Application;

/// <summary>
/// Recognition pipeline use case (todo Phase 1: preparation, extraction, recognition
/// and alignment with bounded resource use). Takes a surface with captured/imported
/// line geometry and a trained model package, crops lines from the original capture,
/// recognizes L0 text with per-grapheme confidence, and records stage provenance.
/// L0 results are stored as raw-recognition revisions — never merged into L1
/// (greek-transcription.md §1).
/// </summary>
public sealed class RecognitionPipeline
{
    public sealed record Options
    {
        public string? ModelDirectory { get; init; }
        public string ModelName { get; init; } = "p01-pilot-crnn";
        public string ModelVersion { get; init; } = "pilot";
        public IOcrLineModel? Package { get; init; }
        public Func<CrnnModel>? ModelFactory { get; init; }
        public Func<LabelSet>? LabelSetFactory { get; init; }

        /// <summary>The caller owns the returned model and uses it sequentially across surfaces.</summary>
        public bool LeaveModelOpen { get; init; }

        /// <summary>Package-declared preparation; null retains legacy ink-positive grayscale.</summary>
        public LinePreprocessingProfile? PreprocessingProfile { get; init; }

        /// <summary>
        /// Stable id for this recognition run. Re-running with the same id does not append a
        /// second copy of the same L0 revisions (job retries stay idempotent); null generates
        /// a fresh id per run.
        /// </summary>
        public string? RunId { get; init; }

        /// <summary>Require the captured bytes used by the cropper to match the verified evidence.</summary>
        public Checksum? ExpectedCaptureChecksum { get; init; }

        /// <summary>Derive a stable id from verified batch evidence and the ordered native line identities.</summary>
        public Func<IReadOnlyList<EntityId>, string>? VerifiedRunId { get; init; }

        /// <summary>
        /// Compare guarded layout candidates with the loaded line model by raw grapheme
        /// confidence on a fresh single-column surface. Multi-region (column) layouts,
        /// manual layouts and surfaces with existing edits are preserved unchanged.
        /// </summary>
        public bool GuardedLayoutRecovery { get; init; }
    }

    public sealed record GuardedRecovery(
        string Method,
        string Status,
        string? Chosen,
        string Reason,
        string? PrimaryReason,
        double? ConfidenceGainThreshold,
        double? RepairConfidenceGainThreshold,
        IReadOnlyList<GuardedOcrCandidateInfo> Candidates,
        bool ReplacedLayout);

    public sealed record SurfaceOutcome(
        IReadOnlyList<LineRecognition> Lines,
        IReadOnlyList<StageRun> Stages,
        IReadOnlyList<EntityId> SkippedLines)
    {
        public GuardedRecovery? Recovery { get; init; }
    }

    public sealed record LineRecognition(
        EntityId LineId,
        string L0Text,
        IReadOnlyList<GraphemeConfidence> Confidence,
        Checksum LineCropChecksum,
        string TransformChain);

    private readonly IProjectStore _store;
    private readonly ImageResolver? _imageResolver;

    public RecognitionPipeline(IProjectStore store, ImageResolver? imageResolver = null)
    {
        _store = store;
        _imageResolver = imageResolver;
    }

    private static IReadOnlyList<PointD> CropGeometry(NativeLine line)
        => line.Polygon.Count >= 3 ? line.Polygon : line.Baseline;

    public SurfaceOutcome Run(NativeProject project, EntityId surfaceId, Options options, CancellationToken cancellation = default,
        bool persistL0 = true, Action? beforePersist = null)
    {
        var matchingSurfaces = project.Objects.SelectMany(o => o.Surfaces).Where(s => s.Id == surfaceId).Take(2).ToArray();
        if (matchingSurfaces.Length > 1)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.StageContractViolation, Scope = surfaceId.ToString(),
                Details = new Dictionary<string, string> { ["reason"] = "ambiguous-recognition-surface" },
                Message = "The surface identity is ambiguous; repair its registration before recognition. No capture or model was opened.",
            });
        var surface = matchingSurfaces.FirstOrDefault()
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = surfaceId.ToString(),
                Message = "No such surface in the project.",
            });

        var lineIds = new HashSet<EntityId>();
        foreach (var line in surface.Lines)
            if (line.Id.Kind != EntityKind.Line || !lineIds.Add(line.Id)) throw IdentityConflict(line.Id);
        var selectedIdentities = new HashSet<EntityId>();
        foreach (var candidate in project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Lines))
            if (lineIds.Contains(candidate.Id) && !selectedIdentities.Add(candidate.Id)) throw IdentityConflict(candidate.Id);

        var capture = surface.Captures.FirstOrDefault()
            ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing,
                Scope = surfaceId.ToString(),
                Message = "Surface has no capture to recognize against.",
            });

        // This stage uses one raster for the whole surface. Refuse before the
        // resolver or model when any crop would use a different pixel frame.
        var placed = surface.Lines.Where(line => CropGeometry(line).Count >= 2);
        var primaryFrame = capture.Frame?.ImageRef;
        var firstMismatch = placed.FirstOrDefault(line =>
            primaryFrame is not { Kind: EntityKind.Capture or EntityKind.Derivative }
            || line.FrameRef != primaryFrame);
        if (firstMismatch is not null)
            throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.FrameUnregistered, Scope = firstMismatch.Id.ToString(),
                Message = "Recognition uses the primary capture; this line has no geometry in its exact pixel frame.",
            });
        if (placed.Any())
            CaptureDisplayService.ResolveCapture(project, surfaceId, capture.Id);

        // Remote captures (IIIF URLs) are fetched once into the checksummed cache.
        if (File.Exists(capture.ImageLocation))
        {
            ImageResolver.VerifyLocalChecksum(capture);
        }
        else if (_imageResolver is not null)
        {
            var resolved = beforePersist is null ? _imageResolver.EnsureLocal(project, surfaceId)
                : _imageResolver.PrepareLocal(project, surfaceId, beforePersist);
            project = resolved.Project;
            surface = resolved.Surface;
            capture = resolved.Capture;
        }

        var package = options.Package;
        if (package is null && (options.LabelSetFactory is null || options.ModelFactory is null))
            throw new ArgumentException("Supply a loaded package or both recognition model factories.", nameof(options));
        var labels = package is null ? options.LabelSetFactory!() : null;
        var model = package is null ? options.ModelFactory!() : null;
        using var ownedModel = options.LeaveModelOpen ? null : model;
        if (options.GuardedLayoutRecovery && package is null)
            throw new ArgumentException("Guarded layout recovery requires a loaded recognition package.", nameof(options));
        var preprocessing = options.PreprocessingProfile;
        string transform;
        if (package is null)
        {
            preprocessing ??= LinePreprocessingProfile.LegacyInkPositive(model!.InputHeightPixels);
            preprocessing.Validate(model!.InputHeightPixels);
            preprocessing.RequireStandardGeometry();
            transform = preprocessing.Describe();
        }
        else
        {
            package.RequireStandardGeometry();
            transform = package.TransformDescription;
        }

        // Large JPEGs share bounded scanline bands across nearby crops. Keep the
        // per-line bounded extractor for other enabled formats and large snapshots.
        var extension = Path.GetExtension(capture.ImageLocation).ToLowerInvariant();
        bool useBanded = !options.GuardedLayoutRecovery && extension is (".jpg" or ".jpeg" or ".png");
        if (useBanded)
        {
            var (width, height) = ImageDecoder.Dimensions(capture.ImageLocation);
            useBanded = (long)width * height > 25_000_000;
        }

        using var grouped = useBanded && extension is (".jpg" or ".jpeg")
            ? JpegLineCropBatch.TryOpen(capture.ImageLocation, surface.Lines.Where(line => CropGeometry(line).Count >= 2)
                .Select(line => new JpegLineCropBatch.Request(CropPoints(line), PolygonOptions(line))).ToArray(),
                observed => ImageResolver.VerifyLocalChecksum(capture, observed.Digest))
            : null;
        ImageDecoder.DecodedImage? decoded = useBanded ? null : ImageDecoder.Decode(capture.ImageLocation);
        Checksum sourceChecksum;
        if (grouped is not null)
        {
            sourceChecksum = grouped.SourceChecksum;
        }
        else if (decoded is not null)
        {
            sourceChecksum = decoded.SourceChecksum;
        }
        else
        {
            using var stream = File.OpenRead(capture.ImageLocation);
            sourceChecksum = ImageDecoder.ChecksumOf(stream);
        }
        if (options.ExpectedCaptureChecksum is { } expected && sourceChecksum != expected)
        {
            decoded?.Dispose();
            throw new InvalidDataException("The capture changed before archive replay. No readings were written.");
        }
        var stages = new List<StageRun>();
        var modelRef = new ModelRef
        {
            PackageId = options.ModelName,
            Version = options.ModelVersion,
            IoContractHash = package?.InputContractHash ?? LabelSetHash(labels!),
        };

        var results = new List<LineRecognition>();
        var lineImages = new List<(EntityId Id, Checksum CropChecksum)>();
        var skippedLines = new List<EntityId>();
        IOcrLineBatch? batch = null;
        GuardedRecovery? recovery = null;
        bool geometryChanged = false;

        try
        {
            bool guardedEligible = false;
            string? guardedPreservedReason = null;
            if (options.GuardedLayoutRecovery)
            {
                if (surface.Regions.Count > 1)
                    guardedPreservedReason = "preserved-multi-region-column-route";
                else if (surface.Revisions.Count > 0 || surface.GeometryEdits.Count > 0)
                    guardedPreservedReason = "preserved-existing-edits";
                else if (surface.Regions.Count == 1 && surface.Regions[0].LayoutSource != LayoutSource.Automatic)
                    guardedPreservedReason = "preserved-manual-layout";
                else
                    guardedEligible = true;
            }

            if (guardedEligible)
            {
                cancellation.ThrowIfCancellationRequested();
                var page = decoded?.Bitmap ?? throw new InvalidDataException("Guarded layout recovery needs the decoded page image.");
                if (decoded!.SourceChecksum != sourceChecksum)
                    throw new InvalidDataException("The capture changed before guarded layout recovery. No readings were written.");
                var selection = GuardedPageOcr.Select(page, package!);
                cancellation.ThrowIfCancellationRequested();
                var beforeGeometry = surface.Lines.Select(line => (
                    line.Polygon.Count >= 3 ? line.Polygon.Min(p => p.X) : line.Baseline.Min(p => p.X),
                    line.Polygon.Count >= 3 ? line.Polygon.Min(p => p.Y) : line.Baseline.Min(p => p.Y),
                    line.Polygon.Count >= 3 ? line.Polygon.Max(p => p.X) : line.Baseline.Max(p => p.X),
                    line.Polygon.Count >= 3 ? line.Polygon.Max(p => p.Y) : line.Baseline.Max(p => p.Y))).ToArray();
                var afterGeometry = selection.Lines.Select(line => ((double)line.Left, (double)line.Top, (double)line.Right, (double)line.Bottom)).ToArray();
                geometryChanged = !beforeGeometry.SequenceEqual(afterGeometry);

                var fullPage = new PointD[]
                {
                    new(0, 0), new(page.Width, 0), new(page.Width, page.Height), new(0, page.Height),
                };
                var frameRef = surface.Regions.Count == 1 ? surface.Regions[0].FrameRef : capture.Frame.ImageRef;
                var region = surface.Regions.Count == 1
                    ? surface.Regions[0] with
                    {
                        Polygon = fullPage, LayoutSource = LayoutSource.Automatic, ReadingOrderIndex = 0,
                    }
                    : new NativeRegion
                    {
                        Id = new EntityId(EntityKind.Region, Guid.NewGuid().ToString("N")[..12]),
                        FrameRef = frameRef,
                        Polygon = fullPage,
                        LayoutSource = LayoutSource.Automatic,
                        ReadingOrderIndex = 0,
                    };
                var oldIds = surface.Lines.Select(line => line.Id).ToArray();
                bool reuseIds = oldIds.Length == selection.Lines.Count && oldIds.Distinct().Count() == oldIds.Length;
                var newLines = new NativeLine[selection.Lines.Count];
                for (int i = 0; i < selection.Lines.Count; i++)
                {
                    var chosenLine = selection.Lines[i];
                    newLines[i] = new NativeLine
                    {
                        Id = reuseIds ? oldIds[i] : new EntityId(EntityKind.Line, Guid.NewGuid().ToString("N")[..12]),
                        RegionId = region.Id,
                        FrameRef = region.FrameRef,
                        Polygon =
                        [
                            new PointD(chosenLine.Left, chosenLine.Top), new PointD(chosenLine.Right, chosenLine.Top),
                            new PointD(chosenLine.Right, chosenLine.Bottom), new PointD(chosenLine.Left, chosenLine.Bottom),
                        ],
                        Baseline = [new PointD(chosenLine.Left, chosenLine.Bottom), new PointD(chosenLine.Right, chosenLine.Bottom)],
                    };
                }
                surface = surface with { Regions = [region], Lines = newLines };
                for (int i = 0; i < selection.Lines.Count; i++)
                {
                    var chosenLine = selection.Lines[i];
                    var checksum = new Checksum { Algorithm = "sha256", Digest = chosenLine.CropSha256 };
                    lineImages.Add((newLines[i].Id, checksum));
                    results.Add(new LineRecognition(newLines[i].Id, chosenLine.Text, chosenLine.Confidence,
                        checksum, $"crop>{transform}"));
                }
                recovery = new GuardedRecovery(GuardedLayoutChoice.Method, "selected", selection.Chosen,
                    selection.Reason, selection.PrimaryReason, selection.ConfidenceGainThreshold,
                    selection.RepairConfidenceGainThreshold, selection.Candidates, geometryChanged);
            }
            else
            {
                if (options.GuardedLayoutRecovery)
                    recovery = new GuardedRecovery(GuardedLayoutChoice.Method, "preserved", null,
                        guardedPreservedReason!, null, null, null, [], false);
                batch = package is not null
                    ? package.StartBatch(cancellation)
                    : new CtcLineBatch(new TorchLineRecognizer(model!, labels!), preprocessing!, cancellation);
                foreach (var line in surface.Lines)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var geometry = CropGeometry(line);
                    if (geometry.Count < 2)
                    {
                        skippedLines.Add(line.Id); // absent geometry: explicit skip, never silent
                        continue;
                    }

                    var extracted = grouped is not null ? grouped.Extract(lineImages.Count) : ExtractLine(line);
                    try
                    {
                        batch.Add(extracted.Bitmap);
                        lineImages.Add((line.Id, extracted.DerivativeChecksum));
                    }
                    finally
                    {
                        extracted.Bitmap.Dispose();
                    }
                }
            }
        }
        finally
        {
            decoded?.Dispose();
            grouped?.Dispose();
        }

        if (useBanded && options.ExpectedCaptureChecksum is { } expectedBanded)
        {
            using var stream = File.OpenRead(capture.ImageLocation);
            if (ImageDecoder.ChecksumOf(stream) != expectedBanded)
                throw new InvalidDataException("The capture changed during archive replay. No readings were written.");
        }

        if (recovery?.Status != "selected")
        {
            var recognition = batch!.Complete();
            cancellation.ThrowIfCancellationRequested();
            if (recognition.Count != lineImages.Count)
                throw new InvalidDataException("Recognizer returned a different number of readings than supplied crops.");
            for (int i = 0; i < lineImages.Count; i++)
            {
                var (lineId, cropChecksum) = lineImages[i];
                results.Add(new LineRecognition(lineId, recognition[i].Text, recognition[i].Graphemes, cropChecksum, $"crop>{transform}"));
            }
        }

        if (persistL0)
        {
            // Raw recognition is kept as L0 revisions with model provenance — never merged
            // into L1 (greek-transcription.md §1; project-plan §2 revision separation).
            var modelAuthor = new AgentRef
            {
                Id = $"model:{options.ModelName}",
                IsModel = true,
                ModelIdentity = $"{options.ModelName}@{options.ModelVersion}",
            };
            var runId = options.VerifiedRunId?.Invoke(lineImages.Select(line => line.Id).ToArray())
                ?? options.RunId ?? Guid.NewGuid().ToString("N")[..10];
            var revisions = AllocateRawRevisionIds(project, surface, results, runId);
            var l0Revisions = new List<TextRevision>();
            foreach (var line in results)
            {
                var (revisionId, prior) = revisions[line.LineId];
                if (prior is not null)
                {
                    if (options.VerifiedRunId is not null && (prior.Author != modelAuthor || prior.Text != line.L0Text))
                        throw IdentityConflict(revisionId);
                    continue;
                }

                var values = line.Confidence
                    .Where(c => !c.Confidence.IsNone)
                    .Select(c => c.Confidence.Value)
                    .ToList();
                var confidence = values.Count == 0
                    ? Confidence.None
                    : Confidence.Of(values.Average(), ConfidenceScale.RawModelProbability);

                l0Revisions.Add(new TextRevision
                {
                    Id = revisionId,
                    ScopeId = line.LineId,
                    Layer = TextLayer.L0RawRecognition,
                    Author = modelAuthor,
                    CreatedAt = DateTimeOffset.UtcNow,
                    Text = line.L0Text,
                    Confidence = confidence,
                    GraphemeConfidences =
                    [
                        .. line.Confidence.Select(g => new GraphemeConfidenceSpan
                        {
                            Range = new ScalarRange(g.StartScalar, g.EndScalar),
                            Confidence = g.Confidence,
                        }),
                    ],
                });
            }

            if (l0Revisions.Count > 0 || geometryChanged)
            {
                var updatedSurface = surface with { Revisions = [.. surface.Revisions, .. l0Revisions] };
                var updatedProject = project with
                {
                    Objects = [.. project.Objects.Select(o => o.Surfaces.Any(s => s.Id == surfaceId)
                        ? o with { Surfaces = [.. o.Surfaces.Select(s => s.Id == surfaceId ? updatedSurface : s)] }
                        : o)],
                };
                beforePersist?.Invoke();
                cancellation.ThrowIfCancellationRequested();
                updatedProject = updatedProject with { Version = _store.SaveProject(updatedProject) };
            }
        }

        stages.Add(new StageRun
        {
            Id = new EntityId(EntityKind.Job, Guid.NewGuid().ToString("N")[..12]),
            Stage = StageName.Recognition,
            ContractVersion = ContractVersion.Current,
            Inputs = [new StageArtifact(capture.Id, sourceChecksum)],
            Outputs = [.. lineImages.Select(li => new StageArtifact(li.Id, li.CropChecksum))],
            Model = modelRef,
            ConfigHash = options.ModelName,
            Status = StageStatus.Succeeded,
            LayoutSourceUsed = recovery?.Status == "selected" ? LayoutSource.Automatic : LayoutSource.Imported,
        });

        return new SurfaceOutcome(results, stages, skippedLines) { Recovery = recovery };

        static SKPoint[] CropPoints(NativeLine line) => CropGeometry(line)
            .Select(point => new SKPoint((float)point.X, (float)point.Y)).ToArray();

        LineCropper.CropParameters? PolygonOptions(NativeLine line) => line.Polygon.Count >= 3 ? package?.PolygonCrop : null;

        LineCropper.ExtractedLine ExtractLine(NativeLine line)
        {
            var points = CropPoints(line);
            var cropOptions = PolygonOptions(line);
            return useBanded
                ? LineCropper.ExtractBanded(capture.ImageLocation, points, cropOptions)
                : LineCropper.Extract(decoded!.Bitmap, points, cropOptions);
        }
    }

    private static IReadOnlyDictionary<EntityId, (EntityId Id, TextRevision? Prior)> AllocateRawRevisionIds(
        NativeProject project, NativeSurface surface, IReadOnlyList<LineRecognition> lines, string runId)
    {
        var global = project.Objects.SelectMany(obj => obj.Surfaces).SelectMany(page => page.Revisions).ToLookup(revision => revision.Id);
        var local = surface.Revisions.ToLookup(revision => revision.Id);
        var assigned = new Dictionary<EntityId, (EntityId, TextRevision?)>();
        var batch = new HashSet<EntityId>();
        foreach (var line in lines)
        {
            var suffix = line.LineId.Suffix;
            var legacySuffix = suffix.Length > 24 ? suffix[..24] : suffix;
            bool validLegacy = EntityId.TryParse($"rev-l0-{runId}-{legacySuffix}", EntityKind.TranscriptionRevision, out var legacy);
            var historical = validLegacy ? global[legacy].ToArray() : [];
            bool sameSource(TextRevision revision) => revision.ScopeId == line.LineId && revision.Layer == TextLayer.L0RawRecognition;
            // Preserve already persisted, unambiguous legacy long-line identities on retry.
            // Never silently reinterpret an old duplicate ID or another layer as this output.
            if (historical.Length > 1 || historical.Any(revision => revision.ScopeId == line.LineId && !sameSource(revision)))
                throw IdentityConflict(validLegacy ? legacy : line.LineId);
            bool reuseLegacy = historical.Length == 1 && sameSource(historical[0]) && local[legacy].Count() == 1;
            EntityId id;
            if (validLegacy && (suffix.Length <= 24 || reuseLegacy)) id = legacy;
            else
            {
                // Hash the complete pair, with unambiguous JSON boundaries. Base64url
                // retains all 256 bits while fitting the native 63-character suffix limit.
                var pair = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new[] { runId, line.LineId.ToString() });
                var digest = System.Security.Cryptography.SHA256.HashData(pair);
                var token = Convert.ToBase64String(digest).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                id = new(EntityKind.TranscriptionRevision, "l0h-" + token);
            }
            var occupied = global[id].ToArray();
            if (line.LineId.Kind != EntityKind.Line || occupied.Length > 1
                || occupied.Length == 1 && (!sameSource(occupied[0]) || local[id].Count() != 1)
                || !batch.Add(id) || !assigned.TryAdd(line.LineId, (id, occupied.SingleOrDefault())))
                throw IdentityConflict(id);
        }
        return assigned;
    }

    private static LeviathanException IdentityConflict(EntityId id) => new(new LeviathanError
    {
        Code = ErrorCode.StageContractViolation, Scope = id.ToString(),
        Details = new Dictionary<string, string> { ["reason"] = "ambiguous-recognition-revision" },
        Message = "Raw recognition revision identity conflicts with native history; repair the registration before retrying.",
    });

    /// <summary>Stable label-set identity for model provenance (same convention as CheckpointStore).</summary>
    private static string LabelSetHash(LabelSet labels)
    {
        var joined = string.Join('\u001f', labels.Labels);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(joined))).ToLowerInvariant();
    }

    /// <summary>Resize/pad a page or line crop to the recognizer's fixed-height input.</summary>
    public static LineImage ToLineImage(SKBitmap crop)
        => ToLineImage(crop, LinePreprocessingProfile.LegacyInkPositive(CrnnModel.InputHeight));

    /// <summary>Apply the shared versioned line transform selected by a model package.</summary>
    public static LineImage ToLineImage(SKBitmap crop, LinePreprocessingProfile preprocessing)
        => LinePreprocessor.Apply(crop, preprocessing);
}
