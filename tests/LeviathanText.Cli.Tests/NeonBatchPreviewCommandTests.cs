using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Recognition;
using SkiaSharp;

namespace LeviathanText.Cli.Tests;

public sealed class NeonBatchPreviewCommandTests
{
    [Fact]
    public void Archive_partition_preserves_order_and_all_hit_replay_does_not_open_local_model()
    {
        var root = Directory.CreateTempSubdirectory("neon-preview-");
        try
        {
            string imagePath = Path.Combine(root.FullName, "page.png");
            using var bitmap = new SKBitmap(32, 60);
            bitmap.Erase(SKColors.White);
            bitmap.SetPixel(5, 28, SKColors.Black);
            bitmap.SetPixel(9, 46, SKColors.Black);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            using (var stream = File.Create(imagePath))
                png.SaveTo(stream);

            int[][] boxes = [[3, 4, 29, 16], [3, 24, 29, 36], [3, 44, 29, 56]];
            string page = WritePage(root.FullName, "page.xml", boxes);
            string layout = WritePage(root.FullName, "chunk-001.xml", boxes[1..]);
            string[] expected = ["ἀρχή", "λόγος"];
            using var emptyPreview = Preview(page, imagePath, root.FullName);
            AssertCoverage(emptyPreview, captureBatches: 0, exactUncached: 0, absentUncached: 3);
            var current = emptyPreview.RootElement.GetProperty("batches")[0].GetProperty("crops");
            string plan = Path.Combine(root.FullName, "cached-plan.json");
            string raw = Path.Combine(root.FullName, "chunk-001-raw.json");
            string receipt = Path.Combine(root.FullName, "chunk-001-image-neon-receipt.json");
            var tokens = new { inputTokens = 80, outputTokens = 12, thinkingTokens = 10, totalTokens = 102 };
            File.WriteAllBytes(plan, JsonSerializer.SerializeToUtf8Bytes(new
            {
                releaseModel = "gemini-4-neon",
                pureGoogleSettings = new { Provider = "google" },
                cliPins = new Dictionary<string, string>
                {
                    ["cli/LeviathanText.Recognition.dll"] = "180b4a834093c5d9d3004fa0e71929a31cf71f6feac51097d76b5ea2380aebc8",
                },
                rows = new[]
                {
                    new
                    {
                        imageSha256 = Digest(imagePath),
                        chunks = new[]
                        {
                            new
                            {
                                layout = Path.GetFileName(layout), layoutSha256 = Digest(layout),
                                nativePngAudit = current.EnumerateArray().Skip(1).ToArray(), boxes = boxes[1..],
                            },
                        },
                    },
                },
            }));
            File.WriteAllBytes(raw, JsonSerializer.SerializeToUtf8Bytes(new
            {
                type = "ocr",
                lines = boxes[1..].Zip(expected).Select(pair => new { bbox = pair.First, text = pair.Second }),
                neonUsage = new[] { tokens },
            }));
            File.WriteAllBytes(receipt, JsonSerializer.SerializeToUtf8Bytes(new
            {
                stage = "image", reader = "neon", planSha256 = Digest(plan), batchLayoutSha256 = Digest(layout),
                inputSha256 = Digest(layout), imageSha256 = Digest(imagePath), outputSha256 = Digest(raw), batchRows = 2, tokens,
            }));
            File.WriteAllText(Path.Combine(root.FullName, "bad-plan.json"), "{");

            using var fixedPreview = Preview(page, imagePath, root.FullName);
            using var regrouped = Preview(page, imagePath, root.FullName, "--reuse-batches");
            Assert.Equal(3, fixedPreview.RootElement.GetProperty("uncachedCrops").GetInt32());
            Assert.Equal(1, regrouped.RootElement.GetProperty("uncachedCrops").GetInt32());
            AssertCoverage(fixedPreview, captureBatches: 1, exactUncached: 2, absentUncached: 1);
            AssertCoverage(regrouped, captureBatches: 1, exactUncached: 0, absentUncached: 1);
            Assert.Equal(Digest(imagePath), regrouped.RootElement.GetProperty("imageSha256").GetString());
            Assert.Equal(Digest(page), regrouped.RootElement.GetProperty("layoutSha256").GetString());
            var archived = regrouped.RootElement.GetProperty("batches")[1].GetProperty("archive")[0];
            Assert.Equal(Digest(imagePath), archived.GetProperty("imageSha256").GetString());
            Assert.Equal(Digest(layout), archived.GetProperty("layoutSha256").GetString());
            Assert.Equal(1, regrouped.RootElement.GetProperty("unsupportedArchivePlans").GetInt32());
            Assert.Equal(0, regrouped.RootElement.GetProperty("requestsMade").GetInt32());
            Assert.Equal(["row0", "row1", "row2"], regrouped.RootElement.GetProperty("batches").EnumerateArray()
                .SelectMany(batch => batch.GetProperty("crops").EnumerateArray()).Select(crop => crop.GetProperty("id").GetString()));

            string output = Path.Combine(root.FullName, "replayed.json");
            Assert.Equal(0, Program.Main(["image", "neon-replay", layout, output, "--image", imagePath,
                "--archive", root.FullName, "--package", Path.Combine(root.FullName, "must-not-open")]));
            using var replay = JsonDocument.Parse(File.ReadAllBytes(output));
            Assert.Equal(expected, replay.RootElement.GetProperty("lines").EnumerateArray()
                .Select(row => row.GetProperty("text").GetString()));
            var provenance = replay.RootElement.GetProperty("neonReplay");
            Assert.Equal(0, provenance.GetProperty("requestsMade").GetInt32());
            Assert.Equal(2, provenance.GetProperty("savedNeonRows").GetInt32());
            Assert.Equal(JsonValueKind.Null, provenance.GetProperty("localModel").ValueKind);

            var noCapture = JsonNode.Parse(File.ReadAllBytes(plan))!;
            noCapture["rows"]![0]!["imageSha256"] = null;
            File.WriteAllText(plan, noCapture.ToJsonString());
            var noCaptureReceipt = JsonNode.Parse(File.ReadAllBytes(receipt))!;
            noCaptureReceipt["imageSha256"] = null;
            noCaptureReceipt["planSha256"] = Digest(plan);
            File.WriteAllText(receipt, noCaptureReceipt.ToJsonString());
            using var unknownCapture = Preview(page, imagePath, root.FullName, "--reuse-batches");
            Assert.Equal(1, unknownCapture.RootElement.GetProperty("reusableBatches").GetInt32());
            AssertCoverage(unknownCapture, captureBatches: 0, exactUncached: 0, absentUncached: 1);
            Assert.Equal(JsonValueKind.Null, unknownCapture.RootElement.GetProperty("batches")[1].GetProperty("archive")[0]
                .GetProperty("imageSha256").ValueKind);

            File.AppendAllText(raw, "\n");
            using var damaged = Preview(page, imagePath, root.FullName, "--reuse-batches");
            Assert.Equal(0, damaged.RootElement.GetProperty("reusableBatches").GetInt32());
            Assert.Equal(1, damaged.RootElement.GetProperty("unavailableArchiveBatches").GetInt32());
            AssertCoverage(damaged, captureBatches: 0, exactUncached: 0, absentUncached: 3);

        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void Captured_optical_ocr_is_immutable_and_replays_only_the_observed_request_context()
    {
        var root = Directory.CreateTempSubdirectory("neon-capture-");
        try
        {
            const int height = 220;
            const string mockCredential = "test-mock-token-must-never-enter-output";
            string imagePath = Path.Combine(root.FullName, "page.png");
            using var bitmap = new SKBitmap(32, height);
            bitmap.Erase(SKColors.White);
            for (int i = 0; i < 10; i++) bitmap.SetPixel(6 + i, 8 + i * 20, SKColors.Black);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            using (var stream = File.Create(imagePath)) png.SaveTo(stream);
            int[][] boxes = Enumerable.Range(0, 10).Select(i => new[] { 3, 4 + i * 20, 29, 16 + i * 20 }).ToArray();
            string page = WritePage(root.FullName, "page.xml", boxes, height);
            string captured = Path.Combine(root.FullName, "scan" + NeonOpticalArchive.Suffix);
            string replayed = Path.Combine(root.FullName, "replay.json");
            var sent = new List<string[]>();
            int opens = 0;
            var settings = new GeminiNeonSettings(GeminiNeonSettings.Google);
            IOcrLineModel Open(string[] _)
            {
                opens++;
                return new GeminiNeonRecognizer(settings, new MockTransport(CaptureResponse), () => mockCredential);
            }
            async Task<HttpResponseMessage> CaptureResponse(HttpRequestMessage request, CancellationToken cancellation)
            {
                Assert.Equal(mockCredential, Assert.Single(request.Headers.GetValues("x-goog-api-key")));
                using var body = JsonDocument.Parse(await request.Content!.ReadAsByteArrayAsync(cancellation));
                var parts = body.RootElement.GetProperty("contents")[0].GetProperty("parts").EnumerateArray().ToArray();
                var hashes = parts[..^1].Select(part => Convert.ToHexStringLower(SHA256.HashData(
                    part.GetProperty("inlineData").GetProperty("data").GetBytesFromBase64()))).ToArray();
                var response = Enumerable.Range(sent.Sum(x => x.Length), hashes.Length).Select(i => $"λόγος {i}").ToArray();
                sent.Add(hashes);
                var frame = new
                {
                    modelVersion = GeminiNeonSettings.ModelId,
                    candidates = new[]
                    {
                        new { finishReason = "STOP", content = new { parts = new[] { new { text = JsonSerializer.Serialize(response) } } } },
                    },
                    usageMetadata = new { promptTokenCount = 120, candidatesTokenCount = 23, thoughtsTokenCount = 7, totalTokenCount = 150 },
                };
                return new(HttpStatusCode.OK)
                {
                    Content = new StringContent($"data: {JsonSerializer.Serialize(frame)}\n\n", Encoding.UTF8, "text/event-stream"),
                };
            }
            string[] CaptureArgs(string destination) =>
                ["image", "ocr", page, destination, "--image", imagePath, "--model", GeminiNeonSettings.ModelId,
                    "--format", "json", "--neon-capture"];
            Assert.Throws<ArgumentException>(() => Program.ImageOcrXml(CaptureArgs(Path.ChangeExtension(captured, ".txt")), Open));
            Assert.ThrowsAny<IOException>(() =>
                Program.ImageOcrXml(CaptureArgs(Path.Combine(imagePath, "invalid-parent" + NeonOpticalArchive.Suffix)), Open));
            Assert.Equal(0, opens);
            Assert.Empty(sent);

            Assert.Equal(0, Program.ImageOcrXml(CaptureArgs(captured), Open));
            Assert.Equal(1, opens);
            Assert.Equal([9, 1], sent.Select(group => group.Length));
            var verified = NeonOpticalArchive.Read(captured);
            Assert.Equal(Digest(page), verified.Receipt.LayoutSha256);
            Assert.Equal(Digest(imagePath), verified.Receipt.ImageSha256);
            Assert.Equal([0, 9], verified.Receipt.Batches.Select(batch => batch.FirstRowZeroBased));
            Assert.Equal(sent.SelectMany(group => group), verified.Receipt.Batches.SelectMany(batch => batch.OrderedCropSha256));
            Assert.All(verified.Receipt.Batches, b => Assert.Equal(new NeonTokenUsage(120, 23, 7, null, 150), b.Usage));
            Assert.DoesNotContain(mockCredential, File.ReadAllText(captured), StringComparison.Ordinal);

            string conflictingSourceDirectory = Directory.CreateDirectory(Path.Combine(root.FullName, "conflicting-source")).FullName;
            string conflictingSourcePath = Path.Combine(conflictingSourceDirectory, "scan" + NeonOpticalArchive.Suffix);
            var conflictingSource = JsonNode.Parse(File.ReadAllText(captured))!.AsObject();
            conflictingSource["imageSha256"] = new string('0', 64);
            File.WriteAllText(conflictingSourcePath, conflictingSource.ToJsonString());
            Assert.Throws<InvalidDataException>(() => NeonOpticalArchive.Read(conflictingSourcePath));
            using var invalidSourcePreview = Preview(page, imagePath, conflictingSourceDirectory);
            Assert.Equal(0, invalidSourcePreview.RootElement.GetProperty("verifiedCaptureFiles").GetInt32());
            Assert.Equal(0, invalidSourcePreview.RootElement.GetProperty("reusableBatches").GetInt32());

            Assert.Throws<IOException>(() => Program.ImageOcrXml(CaptureArgs(captured), Open));
            Assert.Equal(1, opens);
            Assert.Equal(2, sent.Count);
            Assert.Equal(verified.OutputSha256, Digest(captured));
            using var preview = Preview(page, imagePath, root.FullName);
            Assert.Equal(1, preview.RootElement.GetProperty("verifiedCaptureFiles").GetInt32());
            Assert.Equal(2, preview.RootElement.GetProperty("reusableBatches").GetInt32());
            AssertCoverage(preview, captureBatches: 2, exactUncached: 0, absentUncached: 0);
            var origin = preview.RootElement.GetProperty("batches")[0].GetProperty("archive")[0];
            Assert.Equal(verified.Receipt.ImageSha256, origin.GetProperty("imageSha256").GetString());
            Assert.Equal(verified.Receipt.LayoutSha256, origin.GetProperty("layoutSha256").GetString());
            using var changedProvider = Preview(page, imagePath, root.FullName, "--provider", GeminiNeonSettings.OpenCode);
            Assert.Equal(0, changedProvider.RootElement.GetProperty("reusableBatches").GetInt32());
            AssertCoverage(changedProvider, captureBatches: 0, exactUncached: 0, absentUncached: 10);
            Assert.Equal(0, Program.Main(["image", "neon-replay", page, replayed, "--image", imagePath,
                "--archive", root.FullName, "--package", Path.Combine(root.FullName, "must-not-open")]));
            using var copy = JsonDocument.Parse(File.ReadAllBytes(replayed));
            Assert.Equal(verified.Rows.Select(row => row.Text),
                copy.RootElement.GetProperty("lines").EnumerateArray().Select(row => row.GetProperty("text").GetString()));
            var proof = copy.RootElement.GetProperty("neonReplay");
            Assert.Equal(0, proof.GetProperty("requestsMade").GetInt32());
            Assert.Equal(10, proof.GetProperty("savedNeonRows").GetInt32());
            Assert.Equal([0, 9], proof.GetProperty("batches").EnumerateArray()
                .Select(batch => batch.GetProperty("archiveFirstRowZeroBased").GetInt32()));

            string otherRun = Directory.CreateDirectory(Path.Combine(root.FullName, "different-contract")).FullName;
            var other = JsonNode.Parse(File.ReadAllBytes(captured))!;
            var otherReceipt = other["neonArchive"]!;
            string otherContract = new('f', 64);
            otherReceipt["opticalContractSha256"] = otherContract;
            foreach (var batch in otherReceipt["batches"]!.AsArray())
            {
                var crops = batch!["orderedCropSha256"]!.Deserialize<string[]>()!;
                batch["batchSha256"] = GeminiNeonRecognizer.OpticalBatchSha256(otherContract, crops);
            }
            File.WriteAllText(Path.Combine(otherRun, Path.GetFileName(captured)), other.ToJsonString());
            using var changedContract = Preview(page, imagePath, otherRun);
            Assert.Equal(1, changedContract.RootElement.GetProperty("verifiedCaptureFiles").GetInt32());
            Assert.Equal(0, changedContract.RootElement.GetProperty("reusableBatches").GetInt32());
            AssertCoverage(changedContract, captureBatches: 0, exactUncached: 0, absentUncached: 10);

            string ordinary = Path.Combine(root.FullName, "ordinary.json");
            Assert.Equal(0, Program.ImageOcrXml(CaptureArgs(ordinary)[..^1], Open));
            using var normal = JsonDocument.Parse(File.ReadAllBytes(ordinary));
            Assert.False(normal.RootElement.TryGetProperty("neonArchive", out _));
            Assert.Single(Directory.EnumerateFiles(root.FullName, "*" + NeonOpticalArchive.Suffix));

            string conflicting = Path.Combine(root.FullName, "conflict" + NeonOpticalArchive.Suffix);
            Assert.Equal(0, Program.ImageOcrXml(CaptureArgs(conflicting), Open));
            using var conflicts = Preview(page, imagePath, root.FullName);
            Assert.Equal(0, conflicts.RootElement.GetProperty("reusableBatches").GetInt32());
            Assert.Equal(2, conflicts.RootElement.GetProperty("ambiguousBatches").GetInt32());
            AssertCoverage(conflicts, captureBatches: 4, exactUncached: 10, absentUncached: 0);

            var altered = JsonNode.Parse(File.ReadAllBytes(captured))!;
            altered["lines"]![0]!["text"] = "changed";
            // This is a test-only external edit, bypassing the command's immutable output rule.
            File.WriteAllText(captured, altered.ToJsonString());
            Assert.Throws<InvalidDataException>(() => NeonOpticalArchive.Read(captured));
            Assert.Equal(6, sent.Count);
        }
        finally { root.Delete(recursive: true); }
    }

    private sealed class MockTransport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    [Fact]
    public void Failed_final_capture_keeps_only_verified_prior_batches_and_blocks_same_destination_retry()
    {
        var root = Directory.CreateTempSubdirectory("neon-partial-capture-");
        try
        {
            const int height = 220;
            string imagePath = Path.Combine(root.FullName, "page.png");
            using var bitmap = new SKBitmap(32, height);
            bitmap.Erase(SKColors.White);
            for (int i = 0; i < 10; i++) bitmap.SetPixel(6 + i, 8 + i * 20, SKColors.Black);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            using (var stream = File.Create(imagePath)) png.SaveTo(stream);
            int[][] boxes = Enumerable.Range(0, 10).Select(i => new[] { 3, 4 + i * 20, 29, 16 + i * 20 }).ToArray();
            string page = WritePage(root.FullName, "page.xml", boxes, height);
            string captured = Path.Combine(root.FullName, "scan" + NeonOpticalArchive.Suffix);
            string partial = Path.Combine(root.FullName, "scan" + NeonOpticalArchive.PartialSuffix);
            var expected = Enumerable.Range(0, 9).Select(i => $"λόγος {i}").ToArray();
            int calls = 0;
            int modelOpens = 0;
            int failAt = 1;
            IOcrLineModel Open(string[] _)
            {
                modelOpens++;
                var handler = new MockTransport((request, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    if (++calls == failAt)
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
                    var frame = new
                    {
                        modelVersion = GeminiNeonSettings.ModelId,
                        candidates = new[]
                        {
                            new { finishReason = "STOP", content = new { parts = new[] { new { text = JsonSerializer.Serialize(expected) } } } },
                        },
                    };
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent($"data: {JsonSerializer.Serialize(frame)}\n\n", Encoding.UTF8, "text/event-stream"),
                    });
                });
                return new GeminiNeonRecognizer(new(GeminiNeonSettings.Google), handler, () => "only-the-mock-sees-this-token");
            }
            string[] command = ["image", "ocr", page, captured, "--image", imagePath,
                "--model", GeminiNeonSettings.ModelId, "--format", "json", "--neon-capture"];
            var first = Assert.Throws<LeviathanException>(() => Program.ImageOcrXml(command, Open));
            Assert.Contains("HTTP 429", first.Error.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(captured));
            Assert.False(File.Exists(partial));
            Assert.Equal(1, calls);
            Assert.Equal(1, modelOpens);
            calls = 0;
            modelOpens = 0;
            failAt = 2;
            var original = Assert.Throws<LeviathanException>(() => Program.ImageOcrXml(command, Open));
            Assert.Contains("HTTP 429", original.Error.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(captured));
            var archived = NeonOpticalArchive.Read(partial);
            Assert.True(archived.Receipt.PartialPage);
            Assert.Single(archived.Receipt.Batches);
            Assert.Equal(expected, archived.Rows.Select(row => row.Text));
            Assert.Equal(boxes[..9], archived.Rows.Select(row => row.Bbox));
            Assert.Throws<IOException>(() => Program.ImageOcrXml(command, Open));
            Assert.Equal(archived.OutputSha256, Digest(partial));
            Assert.Equal(1, modelOpens);
            Assert.Equal(2, calls);

            using var preview = Preview(page, imagePath, root.FullName);
            Assert.Equal(1, preview.RootElement.GetProperty("reusableBatches").GetInt32());
            Assert.Equal(1, preview.RootElement.GetProperty("unmatchedBatches").GetInt32());
            Assert.True(preview.RootElement.GetProperty("batches")[0].GetProperty("archive")[0].GetProperty("partialPage").GetBoolean());
            string prefix = WritePage(root.FullName, "prefix.xml", boxes[..9], height);
            string output = Path.Combine(root.FullName, "replayed.json");
            Assert.Equal(0, Program.Main(["image", "neon-replay", prefix, output, "--image", imagePath,
                "--archive", root.FullName, "--package", Path.Combine(root.FullName, "must-not-open")]));
            using var replay = JsonDocument.Parse(File.ReadAllBytes(output));
            var provenance = replay.RootElement.GetProperty("neonReplay");
            Assert.Equal(9, provenance.GetProperty("savedNeonRows").GetInt32());
            Assert.True(provenance.GetProperty("batches")[0].GetProperty("archivePartialPage").GetBoolean());
            Assert.Equal(expected, replay.RootElement.GetProperty("lines").EnumerateArray()
                .Select(row => row.GetProperty("text").GetString()));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task Captured_batches_are_replayable_before_the_next_response_and_destination_has_one_owner()
    {
        var root = Directory.CreateTempSubdirectory("neon-checkpoint-");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var waitingForLastResponse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLastResponse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>? capture = null;
        try
        {
            const int height = 400;
            string imagePath = Path.Combine(root.FullName, "page.png");
            using var bitmap = new SKBitmap(32, height);
            bitmap.Erase(SKColors.White);
            for (int i = 0; i < 19; i++) bitmap.SetPixel(6 + i, 8 + i * 20, SKColors.Black);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            using (var stream = File.Create(imagePath)) png.SaveTo(stream);
            int[][] boxes = Enumerable.Range(0, 19).Select(i => new[] { 3, 4 + i * 20, 29, 16 + i * 20 }).ToArray();
            string page = WritePage(root.FullName, "page.xml", boxes, height);
            string captured = Path.Combine(root.FullName, "scan" + NeonOpticalArchive.Suffix);
            string[] command = ["image", "ocr", page, captured, "--image", imagePath,
                "--model", GeminiNeonSettings.ModelId, "--format", "json", "--neon-capture"];
            int calls = 0;
            var handler = new MockTransport(async (_, _) =>
            {
                int index = Interlocked.Increment(ref calls) - 1;
                if (index == 2)
                {
                    waitingForLastResponse.SetResult();
                    await releaseLastResponse.Task.WaitAsync(timeout.Token);
                }
                var response = Enumerable.Range(index * 9, index == 2 ? 1 : 9).Select(i => $"λόγος {i}").ToArray();
                var data = new
                {
                    candidates = new[]
                    {
                        new { finishReason = "STOP", content = new { parts = new[] { new { text = JsonSerializer.Serialize(response) } } } },
                    },
                };
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"data: {JsonSerializer.Serialize(data)}\n\n", Encoding.UTF8, "text/event-stream"),
                };
            });
            capture = Task.Run(() => Program.ImageOcrXml(command, _ =>
                new GeminiNeonRecognizer(new(GeminiNeonSettings.Google), handler, () => "only-the-mock-sees-this-token")));
            await waitingForLastResponse.Task.WaitAsync(timeout.Token);
            Assert.False(File.Exists(captured));
            Assert.Throws<IOException>(() => Program.ImageOcrXml(command, _ =>
                throw new InvalidOperationException("The competing capture must not open a model.")));
            Assert.Equal(3, Volatile.Read(ref calls));

            var checkpointFiles = NeonOpticalArchive.EnumerateFiles(root.FullName).Order(StringComparer.Ordinal).ToArray();
            var checkpoints = checkpointFiles.Select(NeonOpticalArchive.Read).ToArray();
            Assert.Equal(2, checkpoints.Length);
            Assert.All(checkpoints, checkpoint =>
            {
                Assert.True(checkpoint.Receipt.PartialPage);
                Assert.Equal(Digest(page), checkpoint.Receipt.LayoutSha256);
                Assert.Equal(Digest(imagePath), checkpoint.Receipt.ImageSha256);
                Assert.Equal(0, Assert.Single(checkpoint.Receipt.Batches).FirstRowZeroBased);
            });
            Assert.Equal(boxes[..18], checkpoints.SelectMany(checkpoint => checkpoint.Rows.Select(row => row.Bbox)));
            using var preview = Preview(page, imagePath, root.FullName);
            Assert.Equal(2, preview.RootElement.GetProperty("reusableBatches").GetInt32());
            Assert.Equal(1, preview.RootElement.GetProperty("unmatchedBatches").GetInt32());
            string unrelated = Path.Combine(Path.GetDirectoryName(checkpointFiles[0])!, "reader-notes.txt");
            File.WriteAllText(unrelated, "unrelated notes");

            releaseLastResponse.SetResult();
            Assert.Equal(0, await capture.WaitAsync(timeout.Token));
            Assert.Equal(captured, Assert.Single(NeonOpticalArchive.EnumerateFiles(root.FullName)));
            Assert.Equal("unrelated notes", File.ReadAllText(unrelated));
            var final = NeonOpticalArchive.Read(captured);
            Assert.False(final.Receipt.PartialPage);
            Assert.Equal([0, 9, 18], final.Receipt.Batches.Select(batch => batch.FirstRowZeroBased));
        }
        finally
        {
            releaseLastResponse.TrySetResult();
            if (capture is not null)
                await capture;
            root.Delete(recursive: true);
        }
    }

    private static JsonDocument Preview(string target, string imagePath, string archive, params string[] flags)
    {
        using var writer = new StringWriter();
        var previous = Console.Out;
        try
        {
            Console.SetOut(writer);
            Assert.Equal(0, Program.Main(["image", "neon-preview", target, "--image", imagePath,
                "--archive", archive, .. flags]));
            return JsonDocument.Parse(writer.ToString());
        }
        finally { Console.SetOut(previous); }
    }

    private static void AssertCoverage(JsonDocument preview, int captureBatches, int exactUncached, int absentUncached)
    {
        var coverage = preview.RootElement.GetProperty("archiveCoverage");
        Assert.Equal(captureBatches, coverage.GetProperty("compatibleBatchesForCapture").GetInt32());
        Assert.Equal(exactUncached, coverage.GetProperty("uncachedCropsWithExactArchivedPng").GetInt32());
        Assert.Equal(absentUncached, coverage.GetProperty("uncachedCropsWithoutExactArchivedPng").GetInt32());
        Assert.Equal(exactUncached + absentUncached, preview.RootElement.GetProperty("uncachedCrops").GetInt32());
        Assert.Equal(0, preview.RootElement.GetProperty("requestsMade").GetInt32());
    }

    private static string WritePage(string root, string filename, int[][] boxes, int height = 60)
    {
        string lines = string.Join('\n', boxes.Select((box, i) =>
            $"""<TextLine id="row{i}"><Coords points="{box[0]},{box[1]} {box[2]},{box[1]} {box[2]},{box[3]} {box[0]},{box[3]}"/></TextLine>"""));
        string path = Path.Combine(root, filename);
        File.WriteAllText(path, $"""
            <PcGts xmlns="http://schema.primaresearch.org/PAGE/gts/pagecontent/2019-07-15">
              <Page imageFilename="page.png" imageWidth="32" imageHeight="{height}">
                <TextRegion id="body"><Coords points="0,0 32,0 32,{height} 0,{height}"/>{lines}</TextRegion>
              </Page>
            </PcGts>
            """);
        return path;
    }

    private static string Digest(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
}
