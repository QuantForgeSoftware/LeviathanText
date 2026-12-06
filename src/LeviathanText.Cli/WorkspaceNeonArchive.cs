using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts;
using LeviathanText.Core.Unicode;
using LeviathanText.Formats;
using LeviathanText.Imaging;
using LeviathanText.Recognition;
using SkiaSharp;
using ScalarText = LeviathanText.Core.Unicode.ScalarText;

namespace LeviathanText.Cli;

internal static partial class NeonBatchPreviewCommand
{
    private const string ReviewQueueExists = "Archive review queue output already exists. Choose a new path.";

    internal static bool WorkspaceArchiveRequested(IEnumerable<string> options) => options.Any(option =>
        option == "--neon-archive" || option.StartsWith("--neon-archive=", StringComparison.Ordinal));

    internal static RecognitionPipeline.SurfaceOutcome ReplayWorkspace(IProjectStore store, NativeProject project,
        EntityId surfaceId, string[] options)
    {
        const string usage = "Use recognize surface <projectId> <surfaceId> --neon-archive <local-dir> [--review-queue <new-path>].";
        string? archiveRoot = null;
        string? reviewQueue = null;
        for (int i = 0; i < options.Length; i += 2)
        {
            if (i + 1 == options.Length || string.IsNullOrWhiteSpace(options[i + 1])
                || options[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException(usage);
            switch (options[i])
            {
                case "--neon-archive" when archiveRoot is null: archiveRoot = options[i + 1]; break;
                case "--review-queue" when reviewQueue is null: reviewQueue = options[i + 1]; break;
                default: throw new ArgumentException(usage);
            }
        }
        if (archiveRoot is null)
            throw new ArgumentException(usage);
        if (reviewQueue is not null)
        {
            reviewQueue = Path.GetFullPath(reviewQueue);
            if (ReviewQueuePathExists(reviewQueue))
                throw new IOException(ReviewQueueExists);
            if (!Directory.Exists(Path.GetDirectoryName(reviewQueue)))
                throw new DirectoryNotFoundException("The archive review queue directory does not exist.");
        }

        using var queueOutput = reviewQueue is null ? null : new ArchiveReviewQueueOutput(reviewQueue);
        var capture = project.Objects.SelectMany(item => item.Surfaces).SingleOrDefault(surface => surface.Id == surfaceId)
            ?.Captures.FirstOrDefault();
        if (capture is null || !File.Exists(capture.ImageLocation))
            throw new InvalidDataException("Archive replay requires the surface's original capture as a local file.");

        Checksum sourceChecksum;
        using (var image = File.OpenRead(capture.ImageLocation))
            sourceChecksum = ImageDecoder.ChecksumOf(image);

        using var model = new WorkspaceArchiveModel(Path.GetFullPath(archiveRoot), sourceChecksum.Digest);
        var outcome = new RecognitionPipeline(store).Run(project, surfaceId, new RecognitionPipeline.Options
        {
            Package = model,
            ModelName = model.ModelName,
            ModelVersion = model.Version(""),
            ExpectedCaptureChecksum = sourceChecksum,
            VerifiedRunId = model.RunId,
        });
        if (queueOutput is not null)
        {
            var queue = ReviewQueue.Build(outcome.Lines);
            var csv = ReviewQueue.ToCsv(queue);
            try
            {
                queueOutput.Publish(csv);
            }
            // The Unix runtime reports a file-size limit as ArgumentOutOfRangeException.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
            {
                throw new IOException($"Archive replay completed with {outcome.Lines.Count} verified lines in the workspace " +
                    $"and 0 provider requests. Could not publish review queue to '{reviewQueue}'. {ex.Message}", ex);
            }
            Console.Error.WriteLine($"review queue: {queue.Count} lines -> {reviewQueue}");
        }
        return outcome;
    }

    private static bool ReviewQueuePathExists(string path) =>
        Path.Exists(path) || new FileInfo(path).LinkTarget is not null;

    private sealed class ArchiveReviewQueueOutput : IDisposable
    {
        private readonly string _destination;
        private readonly string _stage;
        private readonly FileStream _stream;
        private bool _ownsStage = true;

        public ArchiveReviewQueueOutput(string destination)
        {
            _destination = destination;
            _stage = Path.Combine(Path.GetDirectoryName(destination)!, $".lt-review-queue-{Guid.NewGuid():N}.tmp");
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, BufferSize = 0,
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            _stream = new FileStream(_stage, options);
        }

        public void Publish(string csv)
        {
            _stream.Write(Encoding.UTF8.GetBytes(csv));
            _stream.Flush(flushToDisk: true);
            _stream.Dispose();

            if (OperatingSystem.IsWindows())
            {
                try { File.Move(_stage, _destination, overwrite: false); }
                catch (IOException ex) when (ReviewQueuePathExists(_destination))
                {
                    throw new IOException(ReviewQueueExists, ex);
                }
                _ownsStage = false;
                return;
            }

            // The Unix File.Move implementation checks existence before renaming. An exclusive
            // hard link publishes the complete file without an intervening destination check.
            if (LinkFile(_stage, _destination) == 0) return;
            const int alreadyExists = 17; // EEXIST on the supported Unix platforms.
            int error = Marshal.GetLastPInvokeError();
            throw new IOException(error == alreadyExists ? ReviewQueueExists : new Win32Exception(error).Message);
        }

        public void Dispose()
        {
            try { _stream.Dispose(); }
            finally
            {
                if (_ownsStage)
                {
                    try { File.Delete(_stage); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Console.Error.WriteLine($"Could not remove review queue staging file '{_stage}'. {ex.Message}");
                    }
                }
            }
        }

        [DllImport("libc", EntryPoint = "link", SetLastError = true)]
        private static extern int LinkFile([MarshalAs(UnmanagedType.LPUTF8Str)] string source,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);
    }

    private sealed class WorkspaceArchiveModel(string root, string imageSha256) : IOcrLineModel
    {
        private const string Provider = GeminiNeonSettings.Google;
        private readonly string _contract = GeminiNeonRecognizer.OpticalContractSha256(Provider);
        private WorkspaceArchiveBatch? _batch;

        public string ModelName => GeminiNeonSettings.ModelId;
        public string DeclaredName => ModelName;
        public string? Attribution => null;
        public string InputContractHash => _contract;
        public string TransformDescription => "original-resolution-png>verified-neon-archive";
        public LineCropper.CropParameters PolygonCrop => GeminiNeonRecognizer.OpticalPolygonCrop;
        public string Version(string legacyFallback) => $"greek-lines-v1-{Provider}";
        public void RequireStandardGeometry() { }
        public void Dispose() { }

        public IOcrLineBatch StartBatch(CancellationToken cancellation = default)
        {
            var lookup = IndexBatches(ReadArchive(root, legacySourceSha256: imageSha256).Batches.Where(batch => batch.Provider == Provider
                && batch.Contract == _contract && batch.ImageSha256 == imageSha256));
            if (lookup.ByKey.Count == 0)
                throw new InvalidDataException("No verified direct Google archive batches match this exact capture.");
            _batch = new WorkspaceArchiveBatch(_contract, lookup.ByKey, lookup.Conflicts, lookup.Reusable, cancellation);
            return _batch;
        }

        public string RunId(IReadOnlyList<EntityId> lines) => Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            imageSha256,
            opticalContractSha256 = _contract,
            rows = _batch!.VerifiedRows(lines),
        }, Json));
    }

    private sealed record VerifiedWorkspaceReading(string LineId, string CropSha256, string Text);

    private sealed class WorkspaceArchiveBatch(string contract, ILookup<string, SavedBatch> archive,
        IReadOnlySet<string> conflicts, IReadOnlySet<string> reusable, CancellationToken cancellation) : IOcrLineBatch
    {
        private readonly List<(string Sha256, int ByteCount)> _fingerprints = [];
        private string[]? _verifiedTexts;

        public IReadOnlyList<VerifiedWorkspaceReading> VerifiedRows(IReadOnlyList<EntityId> lines)
        {
            if (_verifiedTexts is not { } texts || lines.Count != texts.Length)
                throw new InvalidOperationException("The archived readings have not been verified for these lines.");
            return [.. lines.Select((line, index) => new VerifiedWorkspaceReading(line.ToString(),
                _fingerprints[index].Sha256, texts[index]))];
        }

        public void Add(SKBitmap crop)
        {
            cancellation.ThrowIfCancellationRequested();
            _fingerprints.Add(GeminiNeonRecognizer.FingerprintOpticalCrop(crop));
        }

        public IReadOnlyList<RecognitionResult> Complete()
        {
            if (_fingerprints.Count == 0)
                throw new InvalidDataException("The surface has no usable line geometry for archive replay.");
            var partition = PartitionForReuse(_fingerprints.ToArray(), contract, GeminiNeonRecognizer.MaxImagesPerRequest,
                reusable, crop => crop);
            var batches = new List<SavedBatch>(partition.Count);
            int first = 1;
            foreach (var crops in partition)
            {
                cancellation.ThrowIfCancellationRequested();
                var key = BatchKey(contract, crops.Select(crop => crop.Sha256));
                if (conflicts.Contains(key))
                    throw new InvalidDataException($"Conflicting saved Neon readings at row {first}. No readings were written.");
                var saved = archive[key].FirstOrDefault();
                if (saved is null)
                    throw new InvalidDataException($"No exact saved Neon batch at row {first}. No readings were written.");
                batches.Add(saved);
                first += crops.Count;
            }
            var texts = batches.SelectMany(batch => batch.Texts).ToArray();
            RequireAgreementAcrossCompletePartitions(texts);
            _verifiedTexts = texts;
            return [.. texts.Select(text => new RecognitionResult(text, [],
                [.. Graphemes.Enumerate(text).Select(g => new GraphemeConfidence(g.StartScalar,
                    g.StartScalar + ScalarText.ScalarLength(g.Text), Confidence.None))]))];
        }

        private void RequireAgreementAcrossCompletePartitions(string[] texts)
        {
            int count = _fingerprints.Count;
            var endingPaths = new List<(int End, SavedBatch Batch)>[count];
            // Build the batch edges that can reach the end, without enumerating partitions.
            for (int start = count - 1; start >= 0; start--)
            {
                cancellation.ThrowIfCancellationRequested();
                var hashes = new List<string>(GeminiNeonRecognizer.MaxImagesPerRequest);
                int bytes = 0;
                for (int index = start; index < count && hashes.Count < GeminiNeonRecognizer.MaxImagesPerRequest; index++)
                {
                    var crop = _fingerprints[index];
                    bytes += crop.ByteCount;
                    if (bytes > GeminiNeonRecognizer.MaxInlinePngBytes) break;
                    hashes.Add(crop.Sha256);
                    int end = index + 1;
                    if (end != count && endingPaths[end] is null) continue;
                    string key = BatchKey(contract, hashes);
                    if (conflicts.Contains(key) || archive[key].FirstOrDefault() is not { } batch) continue;
                    (endingPaths[start] ??= []).Add((end, batch));
                }
            }

            var fromStart = new bool[count + 1];
            fromStart[0] = true;
            for (int start = 0; start < count; start++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!fromStart[start] || endingPaths[start] is not { } edges) continue;
                foreach (var (end, batch) in edges)
                {
                    fromStart[end] = true;
                    for (int row = start; row < end; row++)
                        if (!StringComparer.Ordinal.Equals(batch.Texts[row - start], texts[row]))
                            throw new InvalidDataException($"Conflicting saved Neon partitions at row {row + 1}. No readings were written.");
                }
            }
        }
    }
}
