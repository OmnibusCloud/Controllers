namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// How a program run under the controller's caps ended. Our own record of a cap or a cancel
/// decides, whatever the program's exit code says.
/// </summary>
internal enum ProofProcessEnding
{
    /// <summary>The program ended by itself, with an exit code.</summary>
    Exited,

    /// <summary>The program died by a signal that none of ours sent (Linux, macOS).</summary>
    Signaled,

    /// <summary>The wall-clock cap passed, and the whole tree was ended.</summary>
    TimedOut,

    /// <summary>The program had written nothing when its silence cap passed (<see cref="ProofProcessRequest.SilenceCap"/>), and the whole tree was ended.</summary>
    Silent,

    /// <summary>The memory cap acted, and the whole tree was ended.</summary>
    MemoryCapped,

    /// <summary>The run was cancelled, and the whole tree was ended.</summary>
    Cancelled,

    /// <summary>The program could not be started.</summary>
    NotStarted
}
