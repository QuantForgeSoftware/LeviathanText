using LeviathanText.Infrastructure;

namespace LeviathanText.Api;

/// <summary>Initialize the API database once and keep a configured in-memory database alive.</summary>
internal sealed class ApiStoreLifetime(string databasePath) : IDisposable
{
    private readonly LocalStore _anchor = new(databasePath);
    private readonly bool _inMemory = databasePath == ":memory:";

    public string UploadDirectory { get; } = databasePath == ":memory:"
        ? Path.Combine(Path.GetTempPath(), $"leviathan-captures-{Guid.NewGuid():N}")
        : Path.GetFullPath(databasePath) + ".captures";

    public LocalStore OpenRequestStore() => _anchor.OpenPeer();

    public void Dispose()
    {
        _anchor.Dispose();
        if (_inMemory && Directory.Exists(UploadDirectory))
            Directory.Delete(UploadDirectory, recursive: true);
    }
}
