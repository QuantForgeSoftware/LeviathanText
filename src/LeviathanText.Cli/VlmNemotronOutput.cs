using System.Text.Json;
using System.Text.Json.Nodes;
using LeviathanText.AI;

namespace LeviathanText.Cli;

internal static class VlmNemotronOutput
{
    internal static NemotronRuntime Runtime(string? name) => name switch
    {
        "mlx-vlm" => NemotronRuntime.MlxVlm,
        "lm-studio" => NemotronRuntime.LmStudio,
        _ => throw new ArgumentException("Nemotron runtime must be mlx-vlm or lm-studio."),
    };

    internal static string ProviderId(NemotronRuntime runtime) =>
        runtime == NemotronRuntime.MlxVlm ? "mlx-vlm-nemotron-benchmark" : "lm-studio-nemotron-benchmark";

    internal static byte[] AddContract(byte[] bytes, string runtimeName)
    {
        var run = JsonNode.Parse(bytes)!.AsObject();
        run["responseFormat"] = NemotronParse.Format;
        run["outputContractVersion"] = NemotronParse.Format;
        run["nemotronRuntime"] = runtimeName;
        run["taskPrompt"] = NemotronParse.TaskPrompt;
        run["topK"] = NemotronParse.TopK;
        run["repetitionPenalty"] = NemotronParse.RepetitionPenalty;
        return JsonSerializer.SerializeToUtf8Bytes(run, VlmBenchmarkCommand.Json);
    }

    internal static NemotronRuntime? ValidateRun(JsonElement run)
    {
        if (run.GetProperty("promptVersion").GetString() != NemotronParse.PromptVersion)
        {
            if (run.TryGetProperty("nemotronRuntime", out _) || run.TryGetProperty("taskPrompt", out _))
                throw new InvalidDataException("Nemotron fields require the Nemotron prompt version.");
            return null;
        }
        VlmStructuredOutput.RejectDuplicateMembers(run);
        if (run.GetProperty("responseFormat").GetString() != NemotronParse.Format
            || run.GetProperty("outputContractVersion").GetString() != NemotronParse.Format
            || run.GetProperty("mode").GetString() != "image-only" || run.GetProperty("systemPrompt").GetString() != ""
            || run.GetProperty("taskPrompt").GetString() != NemotronParse.TaskPrompt
            || run.GetProperty("topK").GetInt32() != NemotronParse.TopK
            || run.GetProperty("repetitionPenalty").GetDouble() != NemotronParse.RepetitionPenalty
            || run.GetProperty("temperature").GetDouble() != 0 || run.GetProperty("topP").GetDouble() != 1
            || run.TryGetProperty("responseSchemaJson", out _) || run.TryGetProperty("responseSchemaSha256", out _))
            throw new InvalidDataException("Inconsistent Nemotron prompt or decoding contract.");
        return Runtime(run.GetProperty("nemotronRuntime").GetString());
    }
}
