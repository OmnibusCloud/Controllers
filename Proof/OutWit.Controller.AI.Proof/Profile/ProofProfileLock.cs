namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Locks of the store, each an open file: held by this process or by another, and free again when
/// its holder ends, however it ends. One lock is the store's own, for one preparation at a time; the
/// others are the parts' (a part in use is held by everyone who uses it, shared, and only a removal
/// wants it alone).
/// </summary>
internal static class ProofProfileLock
{
    #region Constants

    private static readonly TimeSpan POLL = TimeSpan.FromMilliseconds(200);

    #endregion

    #region Functions

    /// <summary>
    /// Takes a lock alone, or waits for it.
    /// </summary>
    /// <param name="file">The lock's file.</param>
    /// <param name="waiting">Told once when the lock is another's; null: nobody is told.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>The lock: disposed, it is free.</returns>
    /// <exception cref="OperationCanceledException">The wait was cancelled.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be opened.</exception>
    /// <exception cref="IOException">The file could not be opened, for another reason than that the lock is held.</exception>
    public static async Task<IDisposable> AloneAsync(string file, Action? waiting, CancellationToken token)
    {
        var told = false;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (TryAlone(file) is { } held)
                return held;

            if (!told)
                waiting?.Invoke();

            told = true;
            await Task.Delay(POLL, token).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Takes a lock alone when it is free.
    /// </summary>
    /// <param name="file">The lock's file.</param>
    /// <returns>The lock; null when somebody holds it.</returns>
    /// <exception cref="UnauthorizedAccessException">The file may not be opened.</exception>
    /// <exception cref="IOException">The file could not be opened, for another reason than that the lock is held.</exception>
    public static IDisposable? TryAlone(string file)
    {
        try
        {
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 0);
        }
        catch (IOException exception) when (IsHeld(exception))
        {
            return null;
        }
    }

    /// <summary>
    /// Takes a lock together with others who share it. Asked for under the store's own lock, under
    /// which alone a part is removed, so nobody can hold it alone then.
    /// </summary>
    /// <param name="file">The lock's file.</param>
    /// <returns>The lock: disposed, it is given back.</returns>
    /// <exception cref="UnauthorizedAccessException">The file may not be opened.</exception>
    /// <exception cref="IOException">The file could not be opened.</exception>
    public static IDisposable Shared(string file)
    {
        return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite, 0);
    }

    #endregion

    #region Tools

    /// <summary>Whether an open failed because the file is another's, and for no other reason: only that is waited for.</summary>
    private static bool IsHeld(IOException exception)
    {
        const int SHARING_VIOLATION = unchecked((int)0x80070020);
        const int LOCK_VIOLATION = unchecked((int)0x80070021);
        const int WOULD_BLOCK_LINUX = 11;
        const int WOULD_BLOCK_MAC = 35;

        return OperatingSystem.IsWindows()
            ? exception.HResult is SHARING_VIOLATION or LOCK_VIOLATION
            : exception.HResult == (OperatingSystem.IsMacOS() ? WOULD_BLOCK_MAC : WOULD_BLOCK_LINUX);
    }

    #endregion
}
