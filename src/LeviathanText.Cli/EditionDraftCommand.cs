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
    private static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static int Run(string[] args)
    {
        var options = ReadOptions(args);
        var output = Path.GetFullPath(args[1]);
        if (Path.Exists(output) || new FileInfo(output).LinkTarget is not null)
            throw new IOException("Edition draft output already exists. Choose a new path.");
        var sourceBytes = File.ReadAllBytes(args[0]);
        var document = JsonNode.Parse(sourceBytes) as JsonObject;
        if (document?["type"]?.GetValue<string>() != "ocr" || document["lines"] is not JsonArray lines)
            throw new InvalidDataException("An edition draft requires a raw image OCR JSON document.");
        if (RecoverImageLayoutCommand.ReadCaptureSha256(document) is { } imageSha256)
            document["imageSha256"] = imageSha256;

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
        var localModel = options.LocalModel is { } modelPath ? GreekWordSpacingModel.Load(modelPath) : null;
        if (localModel is not null)
        {
            foreach (var row in rows.Where(row => row.IsEligible))
                row.Apply(localModel.Render(row.Source));
            provider = "local-word-spacing";
        }
        if (options.ProposalFile is { } proposalFile)
        {
            var proposalBytes = File.ReadAllBytes(proposalFile);
            var proposals = JsonSerializer.Deserialize<string?[]>(proposalBytes);
            if (proposals is null || proposals.Length != rows.Count || proposals.Any(text => text is null))
                throw new InvalidDataException("The proposal file must contain one JSON string per source line, in source order.");
            for (var i = 0; i < rows.Count; i++) rows[i].Apply(proposals[i]!);
            provider = "external-file";
            proposalFileSha256 = Convert.ToHexStringLower(SHA256.HashData(proposalBytes));
        }
        if (options.UseProvider && rows.Any(row => row.IsEligible))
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
                catch (LeviathanException ex) when (!options.FailOnProviderError && ex.Error.Code == ErrorCode.StageContractViolation)
                {
                    foreach (var item in batch) item.row.Status = "provider-fallback";
                    receipts.Add(new(indices, "provider-fallback", timer.ElapsedMilliseconds, null, ex.Error.Message));
                }
            }
        }

        foreach (var row in rows) row.Write(options);
        document["type"] = "edition-draft";
        var metadata = JsonSerializer.SerializeToNode(new
        {
            profile = options.EditionProfile switch
            {
                WelsbyJohnEditionText.Name => WelsbyJohnEditionText.Profile,
                BezaeSigmaEditionText.Name => BezaeSigmaEditionText.Profile,
                BezaeSigmaEditionText.ContextualLatinName => BezaeSigmaEditionText.ContextualLatinProfile,
                _ when !options.Lowercase && localModel is not null => GreekWordSpacingModel.Profile,
                _ => EditionDraftText.Profile
            },
            sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes)),
            wordDivisionModel = options.UseProvider ? GeminiNeonSettings.ModelId
                : localModel is null ? null : GreekWordSpacingModel.Profile,
            wordDivisionPrompt = options.UseProvider ? EditionDraftText.WordDivisionPrompt : null,
            proposalFileSha256,
            provider,
            batches = receipts,
        }, OutputJson)!.AsObject();
        if (localModel is not null) metadata["wordDivisionModelSha256"] = localModel.Sha256;
        if (options.EditionProfile is not null || localModel is not null)
            metadata["casePolicy"] = options.Lowercase ? "lowercase" : "preserve";
        document["editionDraft"] = metadata;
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

    private sealed record Options(bool Lowercase, string? EditionProfile, bool UseProvider, bool FailOnProviderError,
        string? ProposalFile, string? LocalModel);

    private static Options ReadOptions(string[] args)
    {
        var flags = new HashSet<string>(StringComparer.Ordinal);
        string? proposalFile = null;
        string? localModel = null;
        string? profile = null;
        for (var i = 2; i < args.Length; i++)
        {
            var flag = args[i];
            if (!flags.Add(flag)) throw Usage();
            switch (flag)
            {
                case "--lowercase":
                case "--word-division":
                case "--fail-on-provider-error":
                    break;
                case "--word-division-file" when i + 1 < args.Length:
                    proposalFile = args[++i];
                    break;
                case "--local-word-division" when i + 1 < args.Length:
                    localModel = args[++i];
                    break;
                case "--edition-profile" when i + 1 < args.Length &&
                        args[i + 1] is WelsbyJohnEditionText.Name or BezaeSigmaEditionText.Name or BezaeSigmaEditionText.ContextualLatinName:
                    profile = args[++i];
                    break;
                default:
                    throw Usage();
            }
        }
        var lowercase = flags.Contains("--lowercase");
        var provider = flags.Contains("--word-division");
        var failOnProviderError = flags.Contains("--fail-on-provider-error");
        if (!lowercase && profile is not (null or WelsbyJohnEditionText.Name)
            || !lowercase && profile is null && localModel is null
            || provider && proposalFile is not null
            || localModel is not null && (provider || proposalFile is not null)
            || failOnProviderError && !provider)
            throw Usage();
        return new(lowercase, profile, provider, failOnProviderError, proposalFile, localModel);
    }

    private static ArgumentException Usage() => new(
        "Use image edition-draft <ocr.json> <draft.json> [--lowercase] [--edition-profile welsby-john|bezae-sigma|bezae-sigma-latin-c] " +
        "[--word-division [--fail-on-provider-error] | --word-division-file <proposals.json> | --local-word-division <model.json>]. " +
        "Choose --lowercase, --edition-profile welsby-john, or --local-word-division. The Bezae profiles require --lowercase.");

    private sealed record BatchReceipt(int[] LineIndices, string Status, long ElapsedMilliseconds, NeonTokenUsage? Usage, string? Detail);

    private sealed class DraftLine(JsonObject row, string source)
    {
        private string _text = source;
        private int[] _positions = [];
        private int[] _removedSpaces = [];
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

        public void Apply(GreekWordSpacingModel.Rendering rendering)
        {
            _text = rendering.Text;
            _positions = rendering.InsertedBoundaries;
            _removedSpaces = rendering.RemovedSpaces;
            Status = _positions.Length + _removedSpaces.Length > 0 ? "local-validated" : "local-unchanged";
        }

        public void Write(Options options)
        {
            row["sourceText"] = Source;
            var draft = options.Lowercase ? EditionDraftText.Lowercase(_text) : _text;
            row["text"] = options.EditionProfile switch
            {
                WelsbyJohnEditionText.Name => WelsbyJohnEditionText.Render(draft),
                BezaeSigmaEditionText.Name => BezaeSigmaEditionText.RenderLowercase(draft, includeLatinC: false),
                BezaeSigmaEditionText.ContextualLatinName => BezaeSigmaEditionText.RenderLowercase(draft, includeLatinC: true),
                _ => draft
            };
            row["insertedWordBoundaries"] = JsonSerializer.SerializeToNode(_positions);
            if (options.LocalModel is not null)
                row["removedWordSpaces"] = JsonSerializer.SerializeToNode(_removedSpaces);
            row["wordDivisionStatus"] = Status ?? (options.UseProvider || options.ProposalFile is not null || options.LocalModel is not null
                ? (string.IsNullOrWhiteSpace(Source) ? "blank-source" : "oversize-source-fallback")
                : (options.EditionProfile is not null ? "format-only" : "lowercase-only"));
        }
    }
}
