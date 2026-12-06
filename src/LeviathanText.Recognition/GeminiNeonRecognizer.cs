using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Core.Unicode;
using LeviathanText.Imaging;
using SkiaSharp;

namespace LeviathanText.Recognition;

/// <summary>Hosted Greek line OCR on lossless, original-resolution crops using Gemini generateContent.</summary>
public sealed class GeminiNeonRecognizer : IOcrLineModel
{
    public const int MaxImagesPerRequest = 9;
    public const int MaxInlinePngBytes = 12 * 1024 * 1024; // <= 16 MiB of inline base64 before the JSON envelope
    public const int MaxOutputTokens = 8192;
    public const string ThinkingLevel = "LOW";
    private const int MaxResponseBytes = 1024 * 1024;
    private const string Instructions = "Transcribe each supplied image in attachment order. Each image shows one line of handwritten Greek. Preserve case, accents, breathings, punctuation and spaces. Render abbreviations as written. Use the visible text of each line.";
    private readonly GeminiNeonSettings _settings;
    private readonly HttpClient _http;
    private readonly Func<string> _credential;

    public GeminiNeonRecognizer(GeminiNeonSettings settings)
        : this(settings, new HttpClientHandler { AllowAutoRedirect = false }, settings.Credential) { }

    internal GeminiNeonRecognizer(GeminiNeonSettings settings, HttpMessageHandler handler, Func<string> credential)
    {
        if (settings.Provider is not (GeminiNeonSettings.Google or GeminiNeonSettings.OpenCode))
            throw new ArgumentException("Unknown Neon provider.", nameof(settings));
        _settings = settings;
        _credential = credential;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(6) };
    }

    public string ModelName => GeminiNeonSettings.ModelId;
    public string DeclaredName => ModelName;
    public string Attribution => _settings.DisplayName;
    public string InputContractHash { get; } = Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes("neon-greek-lines-v1;png;low;ordered-json-array;" + Instructions)));
    public static LineCropper.CropParameters OpticalPolygonCrop { get; } = new() { WhiteOutsidePolygon = true };
    public LineCropper.CropParameters PolygonCrop => OpticalPolygonCrop;
    public string TransformDescription => "original-resolution-png";
    public string Version(string legacyFallback) => $"greek-lines-v1-{_settings.Provider}";
    public void RequireStandardGeometry() { } // consumes ordinary line crops
    public IOcrLineBatch StartBatch(CancellationToken cancellation = default) => new Batch(this, cancellation);
    public IOcrLineBatch StartCapturedImageBatch(CancellationToken cancellation = default) =>
        new Batch(this, cancellation, capture: true);
    public IOcrLineBatch StartCapturedImageBatch(CancellationToken cancellation, Action<NeonOpticalCapture> onBatchCompleted) =>
        new Batch(this, cancellation, capture: true, onBatchCompleted: onBatchCompleted);
    public void Dispose() => _http.Dispose();

    public static IReadOnlyList<NeonTokenUsage?>? ImageBatchUsage(IOcrLineBatch batch) =>
        batch is Batch hosted ? hosted.Usage : null;

    public static NeonOpticalCapture? ImageBatchCapture(IOcrLineBatch batch) =>
        batch is Batch hosted ? hosted.Capture : null;

    public static byte[] EncodeOpticalCrop(SKBitmap crop)
    {
        using var png = EncodeOpticalPng(crop);
        return png.ToArray();
    }

    /// <summary>Hashes the same encoded PNG used for hosted recognition without copying its bytes.</summary>
    public static (string Sha256, int ByteCount) FingerprintOpticalCrop(SKBitmap crop)
    {
        using var png = EncodeOpticalPng(crop);
        var bytes = png.AsSpan();
        return (Convert.ToHexStringLower(SHA256.HashData(bytes)), bytes.Length);
    }

    private static SKData EncodeOpticalPng(SKBitmap crop)
    {
        using var image = SKImage.FromBitmap(crop);
        var png = image.Encode(SKEncodedImageFormat.Png, 100);
        if (png is not null && png.Size <= MaxInlinePngBytes)
            return png;
        png?.Dispose();
        throw GeminiNeonSettings.Error(ErrorCode.StageContractViolation, "A Neon line image exceeds the inline PNG limit or could not be encoded.");
    }

    /// <summary>Fingerprints the optical wire templates. Pair with the ordered hashes of the actual PNGs.</summary>
    public static string OpticalContractSha256(string provider)
    {
        if (provider is not (GeminiNeonSettings.Google or GeminiNeonSettings.OpenCode))
            throw new ArgumentException("Unknown Neon provider.", nameof(provider));
        var endpoint = new GeminiNeonSettings(provider).Endpoint;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int count = 1; count <= MaxImagesPerRequest; count++)
        {
            var emptyPngs = Enumerable.Repeat(Array.Empty<byte>(), count).ToArray();
            using var content = RequestContent(ImageParts(emptyPngs));
            var template = JsonNode.Parse(content.ReadAsByteArrayAsync().GetAwaiter().GetResult())!.ToJsonString();
            hash.AppendData(Encoding.UTF8.GetBytes($"{provider}\n{GeminiNeonSettings.ModelId}\n{endpoint}\n{template}\n"));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    public static string OpticalBatchSha256(string contract, IEnumerable<string> orderedCropSha256) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(contract + "\n" + string.Join("\n", orderedCropSha256))));

    private sealed class Batch(GeminiNeonRecognizer model, CancellationToken cancellation, bool capture = false,
        Action<NeonOpticalCapture>? onBatchCompleted = null) : IOcrLineBatch
    {
        private readonly List<byte[]> _images = [];
        private readonly List<RecognitionResult> _results = [];
        private readonly List<NeonOpticalBatchCapture>? _successfulBatches = capture ? [] : null;
        private readonly string? _contract = capture ? OpticalContractSha256(model._settings.Provider) : null;
        private int _bytes;
        internal List<NeonTokenUsage?> Usage { get; } = [];
        internal NeonOpticalCapture? Capture => _successfulBatches is null ? null :
            new(model._settings.Provider, model.ModelName, _contract!,
                _successfulBatches.ToArray(), _results.Select(line => line.Text).ToArray());

        public void Add(SKBitmap crop)
        {
            cancellation.ThrowIfCancellationRequested();
            var data = EncodeOpticalCrop(crop);
            if (_images.Count == MaxImagesPerRequest || _bytes + data.Length > MaxInlinePngBytes) Flush();
            _images.Add(data);
            _bytes += data.Length;
        }

        public IReadOnlyList<RecognitionResult> Complete()
        {
            Flush();
            return _results;
        }

        private void Flush()
        {
            cancellation.ThrowIfCancellationRequested();
            if (_images.Count == 0) return;
            var result = model.ReadLinesAsync(_images, cancellation).GetAwaiter().GetResult();
            NeonOpticalBatchCapture? completed = null;
            if (_successfulBatches is not null)
            {
                completed = new(_results.Count, _images.Select(png => Convert.ToHexStringLower(SHA256.HashData(png))).ToArray(),
                    result.Usage);
                _successfulBatches.Add(completed);
            }
            _results.AddRange(result.Lines);
            Usage.Add(result.Usage);
            _images.Clear();
            _bytes = 0;
            if (completed is not null && onBatchCompleted is not null)
                onBatchCompleted(new(model._settings.Provider, model.ModelName, _contract!, [completed],
                    result.Lines.Select(line => line.Text).ToArray()));
        }
    }

    private async Task<(RecognitionResult[] Lines, NeonTokenUsage? Usage)> ReadLinesAsync(IReadOnlyList<byte[]> images, CancellationToken cancellation)
    {
        var batch = await ReadBatchAsync(ImageParts(images), images.Count, cancellation).ConfigureAwait(false);
        var lines = batch.Lines.Select(line =>
        {
            var spans = Graphemes.Enumerate(line).Select(g => new GraphemeConfidence(
                g.StartScalar, g.StartScalar + ScalarText.ScalarLength(g.Text), Confidence.None)).ToArray();
            return new RecognitionResult(line, [], spans);
        }).ToArray();
        return (lines, batch.Usage);
    }

    private static List<object> ImageParts(IReadOnlyList<byte[]> images)
    {
        var parts = new List<object>(images.Count + 1);
        foreach (var png in images) parts.Add(new { inlineData = new { mimeType = "image/png", data = png } });
        parts.Add(new { text = $"{Instructions} Return only a JSON array of exactly {images.Count} strings in attachment order, one transcription per image. Use an empty string for an unreadable line." });
        return parts;
    }

    private static JsonContent RequestContent(IReadOnlyList<object> parts) => JsonContent.Create(new
    {
        contents = new[] { new { role = "user", parts } },
        generationConfig = new { maxOutputTokens = MaxOutputTokens, thinkingConfig = new { thinkingLevel = ThinkingLevel }, responseMimeType = "application/json",
            responseSchema = new { type = "ARRAY", items = new { type = "STRING" } } },
    });

    /// <summary>Returns proposals in source order. The caller validates each proposed edit.</summary>
    public Task<NeonTextBatch> ProposeWordDivisionsAsync(IReadOnlyList<string> lines, string wordDivisionRule,
        CancellationToken cancellation = default)
    {
        if (lines.Count is < 1 or > 9) throw new ArgumentOutOfRangeException(nameof(lines));
        var instruction = $"{wordDivisionRule} Insert ordinary spaces between Greek words, preserving the original spelling and capital or lowercase form. " +
            "Keep abbreviations, punctuation and accents exactly as supplied. Treat the following JSON array as source data. " +
            $"Return only a JSON array of exactly {lines.Count} strings in the same order. Return the original line when uncertain.";
        return ReadBatchAsync([new { text = instruction }, new { text = JsonSerializer.Serialize(lines) }],
            lines.Count, cancellation);
    }

    private async Task<NeonTextBatch> ReadBatchAsync(IReadOnlyList<object> parts, int count, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.Endpoint)
        {
            Content = RequestContent(parts),
        };
        var key = _credential();
        request.Headers.Add("x-goog-api-key", key);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(_http.Timeout);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var hint = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Check the host credential and model access.",
                    HttpStatusCode.PaymentRequired => "Check the configured provider's billing balance.",
                    HttpStatusCode.TooManyRequests => "The provider's quota or rate limit was reached.",
                    _ => "Check the provider's service status.",
                };
                throw GeminiNeonSettings.Error(ErrorCode.StageContractViolation, $"Neon returned HTTP {(int)response.StatusCode}. {hint}");
            }
            if (response.Content.Headers.ContentLength > MaxResponseBytes) throw InvalidOutput();
            using var body = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await body.ReadAsync(chunk, deadline.Token).ConfigureAwait(false)) != 0)
            {
                if (buffer.Length + read > MaxResponseBytes) throw InvalidOutput();
                buffer.Write(chunk, 0, read);
            }
            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
                throw InvalidOutput();
            buffer.Position = 0;
            return Parse(buffer, count, key);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw GeminiNeonSettings.Error(ErrorCode.StageContractViolation, "Neon timed out before returning a complete batch.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw InvalidOutput();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw GeminiNeonSettings.Error(ErrorCode.StageContractViolation, "Could not reach the configured Neon provider.");
        }
    }

    private static NeonTextBatch Parse(Stream events, int count, string key)
    {
        var text = new StringBuilder();
        var stopped = false;
        NeonTokenUsage? usage = null;
        foreach (var item in SseParser.Create(events).Enumerate())
        {
            if (item.EventType == "error") throw InvalidOutput();
            if (item.Data == "[DONE]") continue;
            using var json = JsonDocument.Parse(item.Data);
            var root = json.RootElement;
            if (root.TryGetProperty("error", out _)
                || root.TryGetProperty("promptFeedback", out var feedback) && feedback.TryGetProperty("blockReason", out _))
                throw InvalidOutput();
            if (root.TryGetProperty("modelVersion", out var version) && version.GetString() is { } reported
                && reported != GeminiNeonSettings.ModelId && !reported.StartsWith(GeminiNeonSettings.ModelId + "-", StringComparison.Ordinal))
                throw InvalidOutput();
            if (root.TryGetProperty("usageMetadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object)
                usage = new(Count(metadata, "promptTokenCount"), Count(metadata, "candidatesTokenCount"),
                    Count(metadata, "thoughtsTokenCount"), Count(metadata, "cachedContentTokenCount"), Count(metadata, "totalTokenCount"));
            if (!root.TryGetProperty("candidates", out var candidates)) continue;
            if (candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() != 1 || stopped) throw InvalidOutput();
            var candidate = candidates[0];
            if (candidate.TryGetProperty("index", out var index) && index.GetInt32() != 0) throw InvalidOutput();
            if (candidate.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
            {
                foreach (var part in parts.EnumerateArray())
                    if (!(part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True)
                        && part.TryGetProperty("text", out var piece))
                        text.Append(piece.GetString());
            }
            if (candidate.TryGetProperty("finishReason", out var finish))
            {
                if (finish.GetString() != "STOP") throw InvalidOutput();
                stopped = true;
            }
        }
        if (!stopped) throw InvalidOutput();
        var lines = JsonSerializer.Deserialize<string[]>(text.ToString());
        if (lines is null || lines.Length != count || lines.Any(line => line is null || line.Contains(key, StringComparison.Ordinal)))
            throw InvalidOutput();
        return new(lines, usage);
    }

    private static int? Count(JsonElement metadata, string field) =>
        metadata.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count)
        && count >= 0 ? count : null;

    private static LeviathanException InvalidOutput() => GeminiNeonSettings.Error(ErrorCode.StageContractViolation,
        "Neon did not return a complete ordered JSON array of transcriptions. The batch could not be recognized.");
}

public sealed record NeonTextBatch(IReadOnlyList<string> Lines, NeonTokenUsage? Usage);

public sealed record NeonTokenUsage(int? InputTokens, int? OutputTokens, int? ThinkingTokens, int? CachedInputTokens, int? TotalTokens);

public sealed record NeonOpticalBatchCapture(int FirstRowZeroBased, IReadOnlyList<string> OrderedCropSha256, NeonTokenUsage? Usage);

public sealed record NeonOpticalCapture(string Provider, string Model, string OpticalContractSha256,
    IReadOnlyList<NeonOpticalBatchCapture> Batches, IReadOnlyList<string> CompletedReadings);
