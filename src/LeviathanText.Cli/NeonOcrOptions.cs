using LeviathanText.Contracts;
using LeviathanText.Recognition;
using LeviathanText.Training;

namespace LeviathanText.Cli;

internal static class NeonOcrOptions
{
    internal static int Configure(string[] args)
    {
        var provider = GeminiNeonSettings.Google;
        var preferred = false;
        var fromStdin = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--provider" when i + 1 < args.Length: provider = args[++i]; break;
                case "--default": preferred = true; break;
                case "--key-stdin": fromStdin = true; break;
                default: throw new ArgumentException($"Unexpected configure-neon option: {args[i]}.");
            }
        }
        if (fromStdin && !Console.IsInputRedirected)
            throw new ArgumentException("Pipe a key to --key-stdin, or set the provider key in the environment.");
        var key = fromStdin ? Console.In.ReadToEnd().TrimEnd('\r', '\n') : null;
        var settings = new GeminiNeonSettings(provider, preferred);
        settings.Save(key);
        Console.WriteLine($"{settings.DisplayName} configured{(preferred ? " as the preferred OCR model" : "")}.");
        return 0;
    }

    internal static IOcrLineModel Open(string[] args, string? legacyDefault = null) => Open(args, legacyDefault, out _);

    internal static IOcrLineModel Open(string[] args, string? legacyDefault, out string? localDirectory)
    {
        localDirectory = null;
        string? Value(string flag)
        {
            var i = Array.IndexOf(args, flag, Math.Min(3, args.Length));
            if (i < 0) return null;
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal)
                || Array.LastIndexOf(args, flag) != i)
                throw new ArgumentException($"Supply one value for {flag}.");
            return args[i + 1];
        }
        var package = Value("--package");
        var explicitLocalPackage = package is not null;
        var model = Value("--model");
        if (model is not null && package is not null)
            throw new ArgumentException("Choose one of --model and --package.");
        if (model is not null && model != GeminiNeonSettings.ModelId)
            throw new ArgumentException("The supported hosted --model is gemini-4-neon.");
        if (package is null)
        {
            var settings = model is null ? GeminiNeonSettings.Read() : GeminiNeonSettings.Require();
            if (settings is not null && (model is not null || settings.DefaultForRecognition))
            {
                Console.Error.WriteLine(settings.DisplayName);
                return new GeminiNeonRecognizer(settings);
            }
            package = legacyDefault ?? throw new LeviathanException(new LeviathanError
            {
                Code = ErrorCode.InputMissing, Scope = "--package", Message = "Choose --package <model-directory> or configure --model gemini-4-neon.",
            });
        }
        localDirectory = package;
        var loaded = OcrModelLoader.Load(package, allowPrivateAdaptation: explicitLocalPackage);
        if (loaded.Attribution is { } credit) Console.Error.WriteLine(credit);
        return loaded;
    }
}
