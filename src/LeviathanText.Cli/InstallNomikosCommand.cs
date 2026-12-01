using LeviathanText.Recognition;
using LeviathanText.Training;

namespace LeviathanText.Cli;

internal static class InstallNomikosCommand
{
    internal static int Run(string[] args)
    {
        string? root = null, source = null;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing path after {args[i]}.");
            switch (args[i])
            {
                case "--models-dir" when root is null: root = args[i + 1]; break;
                case "--from" when source is null: source = args[i + 1]; break;
                default: throw new ArgumentException($"Unknown or repeated install option {args[i]}.");
            }
        }
        root ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "models");
        var path = NomikosModelPackage.InstallAsync(root, source).GetAwaiter().GetResult();
        Console.WriteLine(NomikosCalamariRecognizer.Attribution);
        Console.WriteLine(path);
        return 0;
    }
}
