using System.Text;
using System.Text.Json;
using LeviathanText.Application;
using LeviathanText.Contracts.Serialization;

namespace LeviathanText.Cli;

internal static class NewTestamentCommand
{
    public const string OcrOption = "--new-testament";

    public static int Run(string[] args)
    {
        if (args is not ["identify", var path])
            throw new ArgumentException("Use new-testament identify <text-file>.");

        using var input = new StreamReader(path, new UTF8Encoding(false, true));
        var buffer = new char[NewTestamentPassageFinder.MaximumSourceLength + 1];
        int length = input.ReadBlock(buffer);
        var text = new string(buffer, 0, length);
        var identification = NewTestamentPassageFinder.Identify(text, "supplied");
        Console.WriteLine(ContractJson.ToJson(new { text, newTestament = identification }));
        return 0;
    }

    public static (string Format, bool IdentifyPassage) ReadOcrOptions(string[] args, string? format)
    {
        bool enabled = args.Skip(4).Contains(OcrOption);
        if (enabled && format is not (null or "json"))
            throw new ArgumentException($"{OcrOption} requires --format json.");
        return (format ?? (enabled ? "json" : "text"), enabled);
    }

    public static JsonElement AnnotateOcr(IEnumerable<string> lines)
    {
        var text = string.Join('\n', lines);
        var identification = text.Length <= NewTestamentPassageFinder.MaximumSourceLength
            ? NewTestamentPassageFinder.Identify(text, "raw")
            : new NewTestamentIdentification(NewTestamentPassageFinder.ReferenceName, "raw", true, null);
        return JsonSerializer.SerializeToElement(identification, ContractJson.Options);
    }
}
