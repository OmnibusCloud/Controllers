namespace OutWit.Controller.AI.Vision.Live;

/// <summary>
/// The exit codes of the tool, one meaning each: a caller tells a difference from a failure, a
/// stop and an error by the code alone.
/// </summary>
internal static class VisionLiveExitCodes
{
    #region Constants

    /// <summary>Everything that was asked for was done and held.</summary>
    public const int OK = 0;

    /// <summary>
    /// The work was done and did not hold: a job did not complete, a document did not come, does
    /// not hold to its schema or does not agree with the others, a preflight says a run would not
    /// start.
    /// </summary>
    public const int FAILED = 1;

    /// <summary>The command line, an input, the folder or the environment is wrong; nothing was sent.</summary>
    public const int USAGE = 2;

    /// <summary>
    /// A run completed and its documents hold, but something a lab must look at was found: an alarm
    /// of the integrity document, a dispute, or a machine's name, a node's id or a path in a
    /// document or a line the tool was to print.
    /// </summary>
    public const int ALARM = 3;

    /// <summary>The documents of a folder are not what the kit expects of them (<c>expect</c>).</summary>
    public const int DIFFER = 4;

    /// <summary>Stopped by Ctrl+C; what was stopped, and what goes on on the server, is said.</summary>
    public const int STOPPED = 5;

    /// <summary>
    /// The tool could not finish: the connection, the server or this machine failed (a sign-in,
    /// an upload, the waiting for a job, a download, a file); what is left on the server is said.
    /// </summary>
    public const int ERROR = 6;

    #endregion
}
