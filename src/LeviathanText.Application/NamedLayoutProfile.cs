using System.Security.Cryptography;
using System.Text;
using LeviathanText.Contracts;
using LeviathanText.Formats;
using LeviathanText.Layout;

namespace LeviathanText.Application;

/// <summary>The exact package and recovery recipe shared by the preview and durable layout paths.</summary>
public sealed class NamedLayoutProfile : IDisposable
{
    private const string WritingAreaRecipe = "single-column-writing-area";
    private readonly string directory;
    private readonly string recovery;
    private readonly PatchLayoutModel model;

    private NamedLayoutProfile(string directory, string recovery, string version, PatchLayoutModel model)
    {
        this.directory = directory;
        this.recovery = recovery;
        this.model = model;
        Version = version;
    }

    public string Version { get; }

    public static bool IsName(string? name) => name is { Length: >= 1 and <= 64 }
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static bool IsRecipe(string recovery) => recovery is "none" or "split-edges" or WritingAreaRecipe;

    public static bool IsVersion(string? version) => version is { Length: 64 } && version.All(char.IsAsciiHexDigit);

    public static NamedLayoutProfile Open(string directory, string recovery, string? expectedVersion = null)
    {
        if (!IsRecipe(recovery)) throw new InvalidDataException("The layout profile recovery setting is unsupported.");
        string version = Fingerprint(directory, recovery);
        if (expectedVersion is not null && expectedVersion != version)
            throw new InvalidDataException("The installed layout profile differs from the requested version.");
        var model = PatchLayoutModel.Load(directory);
        try
        {
            if (Fingerprint(directory, recovery) != version)
                throw new InvalidDataException("Layout profile files changed while opening the model.");
            return new NamedLayoutProfile(directory, recovery, version, model);
        }
        catch
        {
            model.Dispose();
            throw;
        }
    }

    public bool FilesStillMatch() => Fingerprint(directory, recovery) == Version;

    public LayoutService.Outcome Detect(LayoutService service, NativeProject project, EntityId surfaceId,
        EntityId expectedFrame, Checksum expectedSource, bool previewOnly = false,
        Action? beforePersist = null, Action<NativeSurface>? beforeLayoutWrite = null)
    {
        bool isolateWritingArea = recovery == WritingAreaRecipe;
        bool splitEdges = recovery == "split-edges" || isolateWritingArea;
        return service.Detect(project, surfaceId, model: model, splitFusedLines: splitEdges, recoverEdgeLines: splitEdges,
            recoverPeriodicLines: isolateWritingArea, recoverFirstLine: isolateWritingArea,
            recoverBodyLines: isolateWritingArea, isolateWritingArea: isolateWritingArea,
            expectedFrame: expectedFrame, previewOnly: previewOnly, expectedSourceChecksum: expectedSource,
            beforePersist: beforePersist, beforeLayoutWrite: beforeLayoutWrite);
    }

    private static string Fingerprint(string directory, string recovery)
    {
        static string HashFile(string filename)
        {
            using var input = File.OpenRead(filename);
            return Convert.ToHexStringLower(SHA256.HashData(input));
        }
        string binding = string.Join('\n', HashFile(Path.Combine(directory, "model.pt")),
            HashFile(Path.Combine(directory, "layout-metadata.json")), recovery);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(binding)));
    }

    public void Dispose() => model.Dispose();
}
