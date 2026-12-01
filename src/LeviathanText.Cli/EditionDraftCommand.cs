using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.AI;
using LeviathanText.Contracts;
using LeviathanText.Recognition;

namespace LeviathanText.Cli;

internal static class EditionDraftCommand
{
    private const int LinesPerRequest = 9;
    private const int MaximumLineLength = 4096;
    private const string Profile = "greek-lowercase-edition-v1";
    private static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static int Run(string[] args)
    {
        if (args is not ([_, _, "--lowercase"] or [_, _, "--lowercase", "--word-division"]
            or [_, _, "--lowercase", "--word-division", "--fail-on-provider-error"]
            or [_, _, "--lowercase", "--word-division-file", _]))
            throw new ArgumentException("Use image edition-draft <ocr.json> <draft.json> --lowercase [--word-division [--fail-on-provider-error] | --word-division-file <proposals.json>].");

        var useProvider = args.Length >= 4 && args[3] == "--word-division";
        var useFile = args.Length == 5 && args[3] == "--word-division-file";
        var failOnProviderError = useProvider && args.Length == 5;
        var output = Path.GetFullPath(args[1]);
        if (Path.Exists(output) || new FileInfo(output).LinkTarget is not null)
            throw new IOException("Edition draft output already exists. Choose a new path.");
        var sourceBytes = File.ReadAllBytes(args[0]);
        var document = JsonNode.Parse(sourceBytes) as JsonObject;
        if (document?["type"]?.GetValue<string>() != "ocr" || document["lines"] is not JsonArray lines)
            throw new InvalidDataException("An edition draft requires a raw image OCR JSON document.");

        var rows = new List<DraftLine>(lines.Count);
        foreach (var line in lines)
        {
            if (line is not JsonObject row || row["text"] is not JsonValue value || !value.TryGetValue<string>(out var text))
                throw new InvalidDataException("Each OCR line must contain text.");
            rows.Add(new(row, text));
        }

        var receipts = new List<BatchReceipt>();
        string? provider = null;
        string? proposalFileSha256 = null;
        if (useFile)
        {
            var proposalBytes = File.ReadAllBytes(args[4]);
            var proposals = JsonSerializer.Deserialize<string?[]>(proposalBytes);
            if (proposals is null || proposals.Length != rows.Count || proposals.Any(text => text is null))
                throw new InvalidDataException("The proposal file must contain one JSON string per source line, in source order.");
            for (var i = 0; i < rows.Count; i++) rows[i].Apply(proposals[i]!);
            provider = "external-file";
            proposalFileSha256 = Convert.ToHexStringLower(SHA256.HashData(proposalBytes));
        }
        if (useProvider && rows.Any(row => row.IsEligible))
        {
            var settings = GeminiNeonSettings.Require();
            provider = settings.Provider;
            using var neon = new GeminiNeonRecognizer(settings);
            var selected = rows.Select((row, index) => (row, index)).Where(item => item.row.IsEligible);
            foreach (var batch in selected.Chunk(LinesPerRequest))
            {
                var timer = Stopwatch.StartNew();
                var indices = batch.Select(item => item.index).ToArray();
                try
                {
                    var response = neon.ProposeWordDivisionsAsync(batch.Select(item => item.row.Source).ToArray(),
                        AiPromptBuilder.WordDivisionRule).GetAwaiter().GetResult();
                    for (var i = 0; i < batch.Length; i++) batch[i].row.Apply(response.Lines[i]);
                    receipts.Add(new(indices, "complete", timer.ElapsedMilliseconds, response.Usage, null));
                }
                catch (LeviathanException ex) when (!failOnProviderError && ex.Error.Code == ErrorCode.StageContractViolation)
                {
                    foreach (var item in batch) item.row.Status = "provider-fallback";
                    receipts.Add(new(indices, "provider-fallback", timer.ElapsedMilliseconds, null, ex.Error.Message));
                }
            }
        }

        foreach (var row in rows) row.Write(useFile || useProvider);
        document["type"] = "edition-draft";
        document["editionDraft"] = JsonSerializer.SerializeToNode(new
        {
            profile = Profile,
            sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes)),
            wordDivisionModel = useProvider ? GeminiNeonSettings.ModelId : null,
            wordDivisionPrompt = useProvider ? "greek-word-division-v1" : null,
            proposalFileSha256,
            provider,
            batches = receipts,
        }, OutputJson);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, document.ToJsonString(OutputJson) + "\n");
            File.Move(temporary, output);
        }
        finally { File.Delete(temporary); }
        Console.WriteLine($"edition draft: {output} ({rows.Count} line(s), {receipts.Count} word-division batch(es))");
        return 0;
    }

    private sealed record BatchReceipt(int[] LineIndices, string Status, long ElapsedMilliseconds, NeonTokenUsage? Usage, string? Detail);

    private sealed class DraftLine(JsonObject row, string source)
    {
        private string _text = source;
        private int[] _positions = [];
        public string Source { get; } = source;
        public bool IsEligible => !string.IsNullOrWhiteSpace(Source) && Source.Length <= MaximumLineLength;
        public string? Status { get; set; }

        public void Apply(string proposal)
        {
            if (EditionDraftText.TryInsertedSpaces(Source, proposal, out _positions))
            {
                _text = proposal;
                Status = "validated";
            }
            else Status = "invalid-edit-fallback";
        }

        public void Write(bool divide)
        {
            row["sourceText"] = Source;
            row["text"] = EditionDraftText.Lowercase(_text);
            row["insertedWordBoundaries"] = JsonSerializer.SerializeToNode(_positions);
            row["wordDivisionStatus"] = Status ?? (divide
                ? (string.IsNullOrWhiteSpace(Source) ? "blank-source" : "oversize-source-fallback")
                : "lowercase-only");
        }
    }
}
