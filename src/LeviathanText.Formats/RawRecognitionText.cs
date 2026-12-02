using LeviathanText.Contracts;

namespace LeviathanText.Formats;

/// <summary>Machine line readings with a single model identity, for interchange without binding them to diplomatic revisions.</summary>
public sealed record RawRecognitionText(IReadOnlyDictionary<EntityId, string> Lines, string ModelIdentity, string Credit)
{
    internal const string MetadataId = "leviathan-raw-recognition";

    internal static AgentRef? ModelAuthor(string? identity) => string.IsNullOrWhiteSpace(identity) ? null
        : new AgentRef { Id = $"model:{identity}", IsModel = true, ModelIdentity = identity };
}
