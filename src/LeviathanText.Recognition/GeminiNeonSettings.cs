using System.Text.Json;
using System.Text.Json.Serialization;
using LeviathanText.Contracts;

namespace LeviathanText.Recognition;

/// <summary>Operator configuration. A recognition request can select a model, never its host or credential.</summary>
public sealed record GeminiNeonSettings(string Provider, bool DefaultForRecognition = false)
{
    public const string ModelId = "gemini-4-neon";
    public const string Google = "google";
    public const string OpenCode = "opencode";

    private static string SettingsDirectory => Environment.GetEnvironmentVariable("LEVIATHAN_NEON_CONFIG_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".leviathantext", "neon");

    [JsonIgnore]
    public string DisplayName => Provider == Google ? "Gemini 4 Neon (Google cloud)" : "Gemini 4 Neon (Google via OpenCode Console)";
    private string KeyVariable => Provider == Google ? "GEMINI_API_KEY" : "OPENCODE_API_KEY";
    internal Uri Endpoint => new(Provider == Google
        ? "https://generativelanguage.googleapis.com/v1beta/models/gemini-4-neon:streamGenerateContent?alt=sse"
        : "https://opencode.ai/inference/google/v1beta/models/gemini-4-neon:streamGenerateContent?alt=sse");

    public static GeminiNeonSettings? Read()
    {
        var path = Path.Combine(SettingsDirectory, "settings.json");
        if (!File.Exists(path)) return null;
        var settings = JsonSerializer.Deserialize<GeminiNeonSettings>(File.ReadAllText(path));
        if (settings?.Provider is not (Google or OpenCode))
            throw new InvalidDataException("Invalid Neon provider configuration. Choose google or opencode.");
        return settings;
    }

    public static GeminiNeonSettings Require() => Read() ?? throw Error(ErrorCode.InputMissing,
        "Gemini 4 Neon is not configured. Run leviathan models configure-neon on the recognition host.");

    public void Save(string? key)
    {
        if (Provider is not (Google or OpenCode)) throw new ArgumentException("Choose --provider google or opencode.");
        if (key is not null && (string.IsNullOrWhiteSpace(key) || key.Any(c => c <= ' ' || c > '~')))
            throw new ArgumentException("The Neon credential must be a nonempty, single-line key.");
        var directory = SettingsDirectory;
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (key is not null) WritePrivate(Path.Combine(directory, Provider + ".key"), key);
        WritePrivate(Path.Combine(directory, "settings.json"), JsonSerializer.Serialize(this));
    }

    internal string Credential()
    {
        var key = Environment.GetEnvironmentVariable(KeyVariable);
        if (string.IsNullOrWhiteSpace(key) && Provider == Google)
            key = Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
        if (string.IsNullOrWhiteSpace(key))
        {
            var path = Path.Combine(SettingsDirectory, Provider + ".key");
            if (File.Exists(path))
            {
                if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) &
                    (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.OtherRead | UnixFileMode.OtherWrite)) != 0)
                    throw Error(ErrorCode.InputMissing, "Restrict the Neon credential file to its owner (chmod 600).");
                key = File.ReadAllText(path).TrimEnd('\r', '\n');
            }
        }
        if (string.IsNullOrWhiteSpace(key) || key.Any(c => c <= ' ' || c > '~'))
            throw Error(ErrorCode.InputMissing, $"Set {KeyVariable} on the recognition host or use models configure-neon --key-stdin.");
        return key;
    }

    internal static LeviathanException Error(ErrorCode code, string message) =>
        new(new LeviathanError { Code = code, Scope = ModelId, Message = message });

    private static void WritePrivate(string path, string value)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            using (var stream = new FileStream(temporary, options))
            using (var writer = new StreamWriter(stream))
                writer.Write(value);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
