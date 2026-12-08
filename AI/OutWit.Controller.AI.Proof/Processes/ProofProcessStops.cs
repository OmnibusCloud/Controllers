namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Which stop decides how a run ended when more than one is seen: the cancel, then the memory cap,
/// then the wall cap, then a signal, then the exit. Our own stops come first because they are our
/// record of what acted; a signal is the program's death and the exit its own word.
/// </summary>
internal static class ProofProcessStops
{
    #region Functions

    /// <summary>
    /// The stop of ours that decides, of those seen at one look.
    /// </summary>
    /// <param name="cancelled">The run was cancelled.</param>
    /// <param name="memoryCapped">A memory cap acted, ours or the platform's.</param>
    /// <param name="timedOut">The wall cap passed.</param>
    /// <returns>The stop; null when none was seen.</returns>
    public static ProofProcessEnding? First(bool cancelled, bool memoryCapped, bool timedOut)
    {
        if (cancelled)
            return ProofProcessEnding.Cancelled;

        if (memoryCapped)
            return ProofProcessEnding.MemoryCapped;

        return timedOut ? ProofProcessEnding.TimedOut : null;
    }

    /// <summary>
    /// How a run ended: the stop of ours when one acted, else a signal when the program died by
    /// one, else its exit.
    /// </summary>
    /// <param name="ours">Our stop; null when none acted.</param>
    /// <param name="signal">The signal the program died by; null when none.</param>
    /// <returns>The ending.</returns>
    public static ProofProcessEnding Of(ProofProcessEnding? ours, int? signal)
    {
        return ours ?? (signal != null ? ProofProcessEnding.Signaled : ProofProcessEnding.Exited);
    }

    #endregion
}
