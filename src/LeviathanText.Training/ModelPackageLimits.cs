namespace LeviathanText.Training;

/// <summary>Bounded package inputs. These are resource guards, not a claim that weight
/// deserialization is sandboxed; packages must still come from an authorized source.</summary>
public static class ModelPackageLimits
{
    public const long MaxModelBytes = 1L * 1024 * 1024 * 1024;
    public const long MaxMetadataBytes = 1L * 1024 * 1024;
    public const long MaxManifestBytes = 1L * 1024 * 1024;
    public const long MaxRunDetailsBytes = 64L * 1024 * 1024;
    public const long MaxOptimizerBytes = 2L * 1024 * 1024 * 1024;

    private static readonly string[] ExecutableExtensions =
        [".dll", ".exe", ".so", ".dylib", ".bat", ".cmd", ".ps1", ".sh", ".py"];

    /// <summary>Packages are data-only; reject executable payloads before any loader runs.</summary>
    public static void EnsureNoExecutablePayloads(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
            if (ExecutableExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"Model package contains an executable payload: {Path.GetFileName(file)}.");
    }

    internal static bool IsPackageLocalName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name is not ("." or "..")
        && !name.EndsWith('.') && !name.EndsWith(' ')
        && name.All(character => !char.IsControl(character) && character is not
            ('/' or '\\' or ':' or '"' or '<' or '>' or '|' or '?' or '*'));

    internal static void EnsurePackageDirectory(string directory)
    {
        var info = new DirectoryInfo(Path.TrimEndingDirectorySeparator(directory));
        if (info.LinkTarget is not null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
            throw new InvalidDataException("Model package directory cannot be a symbolic link.");
    }

    internal static void EnsurePackageFile(string path, long limit, string label)
    {
        EnsureNotSymbolicLink(path, label);
        EnsureFileSize(path, limit, label);
    }

    public static void EnsureFileSize(string path, long limit, string label)
    {
        if (!File.Exists(path)) return;
        var length = new FileInfo(path).Length;
        if (length > limit)
            throw new InvalidDataException($"{label} is {length} bytes, exceeding the {limit}-byte package limit.");
    }

    internal static void EnsureNotSymbolicLink(string path, string label)
    {
        // LinkTarget also detects dangling links, for which File.Exists is false.
        var info = new FileInfo(path);
        if (info.LinkTarget is not null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
            throw new InvalidDataException($"{label} cannot be a symbolic link.");
    }

    /// <summary>Expected file outputs must not alias links or existing directories.</summary>
    internal static void EnsureFileOutput(string path, string label)
    {
        EnsureNotSymbolicLink(path, label);
        if (Directory.Exists(path))
            throw new InvalidDataException($"{label} cannot be an existing directory.");
    }
}
