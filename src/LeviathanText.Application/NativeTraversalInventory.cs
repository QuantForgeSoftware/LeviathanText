namespace LeviathanText.Application;

internal static class NativeTraversalInventory
{
    public static bool Complete<T>(IReadOnlyList<T>? rows) where T : class =>
        rows is not null && rows.All(row => row is not null);

    public static IReadOnlyList<T> Read<T>(IReadOnlyList<T>? rows) where T : class =>
        Complete(rows) ? rows! : rows?.OfType<T>().ToArray() ?? [];

    public static IReadOnlyList<T> Audit<T>(IReadOnlyList<T>? rows, string code, string scope,
        List<ProjectIntegrity.Issue> issues) where T : class
    {
        if (!Complete(rows))
            issues.Add(new ProjectIntegrity.Issue(code, scope,
                rows is null ? "The inventory is null instead of a collection." : "The inventory contains null entries."));
        return Read(rows);
    }
}
