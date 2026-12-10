/// <summary>
/// UCI search lifecycle: waiting for/cancelling the active search task.
/// </summary>
public static partial class UciLoop
{
    private static void WaitForSearch()
    {
        Task? task;
        lock (_searchLock)
        {
            task = _searchTask;
        }
        task?.Wait();
        lock (_searchLock)
        {
            _searchTask = null;
            _cts = null;
        }
    }

    private static void CancelSearch()
    {
        lock (_searchLock)
        {
            _cts?.Cancel();
        }
    }
}
