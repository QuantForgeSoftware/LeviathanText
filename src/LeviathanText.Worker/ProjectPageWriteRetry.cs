using LeviathanText.Contracts;

namespace LeviathanText.Worker;

/// <summary>Repeat a selected-page write after an unrelated edit advances the collection version.</summary>
internal static class ProjectPageWriteRetry
{
    public static T Run<T>(Func<T> reloadAndWrite, Action beforeRetry)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return reloadAndWrite(); }
            catch (LeviathanException error) when (error.Error.Code == ErrorCode.RevisionConflict && attempt < 2)
            {
                beforeRetry();
            }
        }
    }
}
