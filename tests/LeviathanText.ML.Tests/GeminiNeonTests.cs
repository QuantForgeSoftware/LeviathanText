using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.Contracts;
using LeviathanText.Imaging;
using LeviathanText.Recognition;
using SkiaSharp;
using Xunit;

namespace LeviathanText.ML.Tests;

public class GeminiNeonTests
{
    private const string Key = "unit-test-credential-never-send-elsewhere";

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) =>
            send(request, cancellation);
    }

    private static HttpResponseMessage Events(params object[] frames) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(string.Concat(frames.Select(f => $"data: {JsonSerializer.Serialize(f)}\n\n")),
            Encoding.UTF8, "text/event-stream"),
    };

    private static object Chunk(string text, string? finish = null, bool thought = false)
    {
        var candidate = new Dictionary<string, object> { ["content"] = new { parts = new[] { new { text, thought } } } };
        if (finish is not null) candidate.Add("finishReason", finish);
        return new { modelVersion = "gemini-4-neon", candidates = new[] { candidate } };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Offline_crop_fingerprint_matches_the_hosted_png(bool ink)
    {
        using var crop = new SKBitmap(21, 9);
        crop.Erase(SKColors.Transparent);
        if (ink)
            crop.SetPixel(4, 3, SKColors.DarkBlue.WithAlpha(127));

        using var image = SKImage.FromBitmap(crop);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        byte[] expected = png.ToArray();

        Assert.Equal(expected, GeminiNeonRecognizer.EncodeOpticalCrop(crop));
        Assert.Equal((Convert.ToHexStringLower(SHA256.HashData(expected)), expected.Length),
            GeminiNeonRecognizer.FingerprintOpticalCrop(crop));
    }

    [Fact]
    public async Task Word_division_sends_only_text_and_records_response_usage()
    {
        using var model = new GeminiNeonRecognizer(new("opencode"), new Handler(async (req, cancel) =>
        {
            using var body = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(cancel));
            var parts = body.RootElement.GetProperty("contents")[0].GetProperty("parts");
            Assert.Equal(2, parts.GetArrayLength());
            Assert.Contains("spaces only", parts[0].GetProperty("text").GetString());
            Assert.Equal(["ΕΦΕΑΥΤΟΝ", "ΚΑΙΟ"], JsonSerializer.Deserialize<string[]>(parts[1].GetProperty("text").GetString()!));
            return Events(Chunk(JsonSerializer.Serialize(new[] { "ΕΦ ΕΑΥΤΟΝ", "ΚΑΙ Ο" }), "STOP"),
                new { usageMetadata = new { promptTokenCount = 30, candidatesTokenCount = 10, thoughtsTokenCount = 4, totalTokenCount = 44 } });
        }), () => Key);

        var batch = await model.ProposeWordDivisionsAsync(["ΕΦΕΑΥΤΟΝ", "ΚΑΙΟ"], "Insert spaces only.");
        Assert.Equal(["ΕΦ ΕΑΥΤΟΝ", "ΚΑΙ Ο"], batch.Lines);
        Assert.Equal(new NeonTokenUsage(30, 10, 4, null, 44), batch.Usage);
    }

    [Theory]
    [InlineData("google", "generativelanguage.googleapis.com")]
    [InlineData("opencode", "opencode.ai")]
    public void Multi_batch_requests_preserve_images_order_and_diplomatic_text(string provider, string host)
    {
        var widths = new List<int>();
        var counts = new List<int>();
        var handler = new Handler(async (req, cancel) =>
        {
            Assert.Equal(host, req.RequestUri!.Host);
            Assert.EndsWith("gemini-4-neon:streamGenerateContent?alt=sse", req.RequestUri.PathAndQuery);
            Assert.Equal(Key, Assert.Single(req.Headers.GetValues("x-goog-api-key")));
            using var body = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(cancel));
            var parts = body.RootElement.GetProperty("contents")[0].GetProperty("parts").EnumerateArray().ToArray();
            Assert.Equal("LOW", body.RootElement.GetProperty("generationConfig").GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString());
            foreach (var part in parts[..^1])
            {
                var png = part.GetProperty("inlineData");
                Assert.Equal("image/png", png.GetProperty("mimeType").GetString());
                using var image = SKBitmap.Decode(png.GetProperty("data").GetBytesFromBase64());
                Assert.Equal(81, image.Height);
                widths.Add(image.Width);
            }
            counts.Add(parts.Length - 1);
            Assert.Contains($"exactly {parts.Length - 1} strings", parts[^1].GetProperty("text").GetString());
            var strings = Enumerable.Range(0, parts.Length - 1).Select(i => i == 0 ? "  α\u0313· " : "").ToArray();
            var json = JsonSerializer.Serialize(strings);
            return Events(Chunk("internal", thought: true), Chunk(json[..2]), Chunk(json[2..], "STOP"));
        });
        using var model = new GeminiNeonRecognizer(new(provider), handler, () => Key);
        var batch = model.StartBatch();
        for (int i = 0; i < 10; i++)
        {
            using var image = new SKBitmap(100 + i, 81);
            image.Erase(SKColors.White);
            batch.Add(image);
        }
        var results = batch.Complete();
        Assert.Equal(Enumerable.Range(100, 10), widths);
        Assert.Equal([9, 1], counts);
        Assert.Equal(10, results.Count);
        Assert.Equal("  α\u0313· ", results[0].Text);
        Assert.Equal("", results[1].Text);
        Assert.Equal(results[0].Text, results[9].Text);
        Assert.All(results[0].Graphemes, g => Assert.True(g.Confidence.IsNone));
        Assert.Empty(results[0].RawIndices);
    }

    [Fact]
    public void Offline_optical_key_matches_the_route_and_body_used_for_every_live_batch_size()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int requests = 0;
        var handler = new Handler(async (request, cancellation) =>
        {
            requests++;
            var input = JsonNode.Parse(await request.Content!.ReadAsByteArrayAsync(cancellation))!;
            var parts = input["contents"]![0]!["parts"]!.AsArray();
            int count = parts.Count - 1;
            Assert.Equal(requests, count);
            foreach (var part in parts.Take(count))
                part!["inlineData"]!["data"] = "";
            hash.AppendData(Encoding.UTF8.GetBytes($"google\n{GeminiNeonSettings.ModelId}\n{request.RequestUri}\n{input.ToJsonString()}\n"));
            return Events(Chunk(JsonSerializer.Serialize(Enumerable.Repeat("", count)), "STOP"));
        });
        var planned = GeminiNeonRecognizer.OpticalContractSha256(GeminiNeonSettings.Google);
        Assert.Equal(0, requests);
        using var model = new GeminiNeonRecognizer(new("google"), handler, () => Key);
        using var crop = new SKBitmap(20, 12);
        for (int count = 1; count <= GeminiNeonRecognizer.MaxImagesPerRequest; count++)
        {
            var batch = model.StartBatch();
            for (int i = 0; i < count; i++)
                batch.Add(crop);
            Assert.Equal(count, batch.Complete().Count);
        }
        Assert.Equal(planned, Convert.ToHexStringLower(hash.GetHashAndReset()));
        Assert.NotEqual(planned, GeminiNeonRecognizer.OpticalContractSha256(GeminiNeonSettings.OpenCode));
    }

    [Theory]
    [InlineData("[\"α\"]", "MAX_TOKENS")]
    [InlineData("[\"α\"]", "SAFETY")]
    [InlineData("[\"α\"]", null)]
    [InlineData("[]", "STOP")]
    [InlineData("[null]", "STOP")]
    [InlineData("not-json", "STOP")]
    [InlineData("[\"unit-test-credential-never-send-elsewhere\"]", "STOP")]
    public void Failed_or_incomplete_output_never_becomes_an_ocr_reading(string text, string? finish)
    {
        using var model = new GeminiNeonRecognizer(new("google"),
            new Handler((_, _) => Task.FromResult(Events(Chunk(text, finish)))), () => Key);
        using var im = new SKBitmap(48, 16);
        var batch = model.StartBatch();
        batch.Add(im);
        var failure = Assert.Throws<LeviathanException>(() => batch.Complete());
        Assert.DoesNotContain(Key, failure.Message);
    }

    [Fact]
    public void Billing_error_does_not_expose_provider_body_or_treat_it_as_a_blank()
    {
        using var model = new GeminiNeonRecognizer(new("google"), new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.PaymentRequired) { Content = new StringContent(Key) })), () => Key);
        using var im = new SKBitmap(48, 16);
        var batch = model.StartBatch();
        batch.Add(im);
        var error = Assert.Throws<LeviathanException>(() => batch.Complete());
        Assert.Contains("402", error.Message);
        Assert.DoesNotContain(Key, error.Message);
    }

    [Fact]
    public void Hosted_polygon_crops_keep_original_resolution_and_remove_neighboring_ink()
    {
        using var page = new SKBitmap(80, 48);
        page.Erase(SKColors.Black);
        SKPoint[] polygon = [new(5, 3), new(60, 3), new(5, 30)];
        var line = LineCropper.Extract(page, polygon, new() { WhiteOutsidePolygon = true });
        using var crop = line.Bitmap;
        Assert.Equal((56, 28), (crop.Width, crop.Height));
        Assert.Equal(SKColors.Black, crop.GetPixel(3, 3));
        Assert.Equal(SKColors.White, crop.GetPixel(53, 24));
    }
}
