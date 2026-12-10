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
        var reference = ReadReference(args);
        args = WithoutReferenceOptions(args);
        if (args is ["assist" or "apply", ..])
            return NewTestamentAssistanceCommand.Run(args, reference);
        if (args is not ["identify", var path])
            throw new ArgumentException("Use new-testament identify <text-file>, assist <ocr.json> <review.json>, or apply <ocr.json> <review.json> <assisted.json>.");

        using var input = new StreamReader(path, new UTF8Encoding(false, true));
        var buffer = new char[NewTestamentPassageFinder.MaximumSourceLength + 1];
        int length = input.ReadBlock(buffer);
        var text = new string(buffer, 0, length);
        var identification = NewTestamentPassageFinder.Identify(text, "supplied", reference: reference);
        Console.WriteLine(ContractJson.ToJson(new { text, newTestament = identification }));
        return 0;
    }

    public static (string Format, bool IdentifyPassage) ReadOcrOptions(string[] args, string? format)
    {
        bool enabled = args.Skip(4).Contains(OcrOption);
        if (!enabled && args.Skip(4).Any(a => a is "--reference" or "--reference-name"))
            throw new ArgumentException("GNT reference options require --new-testament.");
        if (enabled && format is not (null or "json"))
            throw new ArgumentException($"{OcrOption} requires --format json.");
        return (format ?? (enabled ? "json" : "text"), enabled);
    }

    public static JsonElement AnnotateOcr(IEnumerable<string> lines, NewTestamentReference? reference = null)
    {
        reference ??= NewTestamentReference.Default;
        var text = string.Join('\n', lines);
        var identification = text.Length <= NewTestamentPassageFinder.MaximumSourceLength
            ? NewTestamentPassageFinder.Identify(text, "raw", reference: reference)
            : new NewTestamentIdentification(reference.Name, "raw", true, null)
            { ReferenceSha256 = reference.Sha256, ReferenceVerses = reference.VerseCount };
        return JsonSerializer.SerializeToElement(identification, ContractJson.Options);
    }

    internal static NewTestamentReference ReadReference(string[] args)
    {
        string? path = null, name = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is not ("--reference" or "--reference-name")) continue;
            string option = args[i];
            if (++i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Supply a value for {option}.");
            if (option == "--reference")
            {
                if (path is not null) throw new ArgumentException("Supply --reference only once.");
                path = args[i];
            }
            else
            {
                if (name is not null) throw new ArgumentException("Supply --reference-name only once.");
                name = args[i];
            }
        }
        if (path is null && name is null) return NewTestamentReference.Default;
        if (path is null || name is null)
            throw new ArgumentException("Supply both --reference <verses.tsv> and --reference-name <edition>.");
        return NewTestamentReference.FromFile(name, path);
    }

    private static string[] WithoutReferenceOptions(string[] args)
    {
        var remaining = new List<string>();
        for (int i = 0; i < args.Length; i++)
            if (args[i] is "--reference" or "--reference-name") i++;
            else remaining.Add(args[i]);
        return remaining.ToArray();
    }
}
