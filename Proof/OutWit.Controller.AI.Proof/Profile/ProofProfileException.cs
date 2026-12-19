namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A step of a preparation failed. The message is fit to be shown as it is: it names no folder and
/// nothing of the machine.
/// </summary>
internal sealed class ProofProfileException : Exception
{
    #region Constructors

    /// <summary>
    /// Makes the exception.
    /// </summary>
    /// <param name="fault">What kind of failure it is.</param>
    /// <param name="message">What failed, in words without a path.</param>
    /// <param name="inner">The error behind it, if any.</param>
    public ProofProfileException(ProofProfileFault fault, string message, Exception? inner = null)
        : base(message, inner)
    {
        Fault = fault;
    }

    #endregion

    #region Functions

    /// <summary>
    /// A failure of the store's own files: the system's error by its kind and number, since its
    /// message names the file.
    /// </summary>
    /// <param name="what">What could not be done, in words without a path.</param>
    /// <param name="error">The system's error.</param>
    /// <returns>The exception.</returns>
    public static ProofProfileException Files(string what, Exception error)
    {
        var full = IsDiskFull(error);
        return new ProofProfileException(full ? ProofProfileFault.Disk : ProofProfileFault.Files,
            full ? $"{what}: the disk is full" : $"{what} ({error.GetType().Name}, 0x{error.HResult:X8})", error);
    }

    /// <summary>Whether an error of the file system is one the store can meet on its own files.</summary>
    /// <param name="error">The error.</param>
    /// <returns>True for an input or output error and for a refused access.</returns>
    public static bool IsOfFiles(Exception error)
    {
        return error is IOException or UnauthorizedAccessException;
    }

    /// <summary>Whether an error of the file system says that the volume is full: ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL (Windows), ENOSPC, EDQUOT (Linux, macOS).</summary>
    /// <param name="error">The error.</param>
    /// <returns>True when it does.</returns>
    public static bool IsDiskFull(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);

        const int DISK_FULL = unchecked((int)0x80070070);
        const int HANDLE_DISK_FULL = unchecked((int)0x80070027);
        const int NO_SPACE = 28;
        const int QUOTA_LINUX = 122;
        const int QUOTA_MAC = 69;

        return OperatingSystem.IsWindows()
            ? error.HResult is DISK_FULL or HANDLE_DISK_FULL
            : error.HResult is NO_SPACE || error.HResult == (OperatingSystem.IsMacOS() ? QUOTA_MAC : QUOTA_LINUX);
    }

    #endregion

    #region Properties

    /// <summary>What kind of failure it is.</summary>
    public ProofProfileFault Fault { get; }

    #endregion
}
