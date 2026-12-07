using LeviathanText.Application;
using LeviathanText.Layout;

namespace LeviathanText.Api;

/// <summary>
/// Optional learned layout packages, selected by surface kind. Configuration:
/// <c>LeviathanText:Layout:Models:&lt;kind&gt; = &lt;package-directory&gt;</c> (or <c>*</c> as a
/// default). Missing/broken packages are logged and skipped so the API falls back to the
/// projection detector instead of failing.
/// </summary>
public sealed class LayoutModelRegistry : IDisposable
{
    private readonly object _gate = new();
    private bool _disposed;
    private readonly Dictionary<string, PatchLayoutModel> _byKind;
    private readonly Dictionary<(string Kind, string Name), Profile> _profiles = [];

    public sealed record ProfileInfo(string Name, string Label, string Version);
    public sealed record Profile(ProfileInfo Info, NamedLayoutProfile Recipe);

    public LayoutModelRegistry(IConfiguration configuration, ILogger<LayoutModelRegistry> logger)
    {
        _byKind = new Dictionary<string, PatchLayoutModel>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var child in configuration.GetSection("LeviathanText:Layout:Models").GetChildren())
            {
                if (string.IsNullOrWhiteSpace(child.Value)) continue;
                try
                {
                    var loaded = PatchLayoutModel.Load(child.Value);
                    if (_byKind.TryGetValue(child.Key, out var previous)) previous.Dispose();
                    _byKind[child.Key] = loaded;
                    logger.LogInformation("layout model loaded for kind {Kind}: {Path}", child.Key, child.Value);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "layout model for kind {Kind} could not be loaded from {Path}", child.Key, child.Value);
                }
            }
            foreach (var kind in configuration.GetSection("LeviathanText:Layout:Profiles").GetChildren())
            foreach (var entry in kind.GetChildren())
            {
                if (kind.Key.Length == 0 || !IsProfileName(entry.Key)) continue;
                var directory = entry["Directory"];
                if (string.IsNullOrWhiteSpace(directory)) continue;
                var label = entry["Label"]?.Trim();
                if (string.IsNullOrWhiteSpace(label)) label = entry.Key;
                if (label.Length > 120 || label.Any(char.IsControl)) continue;
                var recovery = entry["Recovery"] ?? "none";
                if (!NamedLayoutProfile.IsRecipe(recovery))
                {
                    logger.LogWarning("layout profile {LayoutProfile} has an unknown recovery setting", entry.Key);
                    continue;
                }
                try
                {
                    var loaded = NamedLayoutProfile.Open(directory, recovery);
                    try
                    {
                        _profiles.Add((kind.Key.ToLowerInvariant(), entry.Key), new Profile(
                            new ProfileInfo(entry.Key, label, loaded.Version), loaded));
                    }
                    catch
                    {
                        loaded.Dispose();
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "layout profile {LayoutProfile} for {Kind} could not be loaded", entry.Key, kind.Key);
                }
            }
        }
        catch
        {
            foreach (var model in _byKind.Values) model.Dispose();
            foreach (var profile in _profiles.Values) profile.Recipe.Dispose();
            throw;
        }
    }

    public static bool IsProfileName(string name) => NamedLayoutProfile.IsName(name);

    public IReadOnlyList<ProfileInfo> ProfilesFor(string surfaceKind)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _profiles.Where(pair => pair.Key.Kind == surfaceKind.ToLowerInvariant())
                .Select(pair => pair.Value.Info).OrderBy(profile => profile.Name, StringComparer.Ordinal).ToArray();
        }
    }

    public Profile? ResolveProfile(string surfaceKind, string name)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _profiles.GetValueOrDefault((surfaceKind.ToLowerInvariant(), name));
        }
    }

    /// <summary>Borrowed wrapper owned by this singleton; callers must not dispose it.</summary>
    public PatchLayoutModel? Resolve(string surfaceKind)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _byKind.GetValueOrDefault(surfaceKind) ?? _byKind.GetValueOrDefault("*");
        }
    }

    public bool IsEmpty
    {
        get { lock (_gate) { ObjectDisposedException.ThrowIf(_disposed, this); return _byKind.Count == 0; } }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var model in _byKind.Values) model.Dispose();
            foreach (var profile in _profiles.Values) profile.Recipe.Dispose();
        }
    }
}
