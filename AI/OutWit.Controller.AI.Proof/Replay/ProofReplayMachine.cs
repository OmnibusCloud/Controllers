using System.Globalization;
using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// Whether a machine holds a verification's memory cap now, before anything of it is fetched: a
/// node takes a package only when it can run it with its cap free. The admission of the node's
/// processes says it for the memory (and on Windows for the commit) beside the controller's other
/// work. On Windows the machine also keeps a floor of its commit free: the commit that can be
/// charged (the limit, what the page files may still grow by, less the charge), less the floor,
/// must hold the cap.
/// </summary>
internal static class ProofReplayMachine
{
    #region Functions

    /// <summary>
    /// Whether the machine holds the cap now.
    /// </summary>
    /// <param name="admission">The node's admission.</param>
    /// <param name="machine">The machine's figures now.</param>
    /// <param name="cap">The memory cap of the verification's tree.</param>
    /// <returns>True and the admission's words; or false and why, in words of numbers alone.</returns>
    public static (bool Holds, string Reason) Holds(ProofDegreeAdmission admission, ProofDegreeMachine machine, long cap)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(machine);

        if (machine.Platform == ProofDegreePlatform.Windows)
        {
            var chargeable = machine.CommitLimit + machine.PageFileGrowth - machine.CommitCharge;
            if (chargeable - ProofReplayCaps.WINDOWS_FREE_COMMIT_FLOOR < cap)
            {
                return (false, $"{Shown(chargeable)} GiB of the machine's commit can be charged (the limit {Shown(machine.CommitLimit)} GiB, which the page files may grow by "
                    + $"{Shown(machine.PageFileGrowth)} GiB, less {Shown(machine.CommitCharge)} GiB charged); less the {Shown(ProofReplayCaps.WINDOWS_FREE_COMMIT_FLOOR)} GiB "
                    + $"the machine keeps free, they do not hold the cap of {Shown(cap)} GiB");
            }
        }

        var answer = admission.Ask(cap);
        if (answer.Degree > 0)
            return (true, answer.Reason);

        // While other work of the controller's runs, a machine that is merely full now is let wait:
        // that work gives its memory back, and the admission waits for it.
        return answer.Limit != ProofDegreeLimit.Machine && admission.Held > 0 ? (true, answer.Reason) : (false, answer.Reason);
    }

    #endregion

    #region Tools

    private static string Shown(long bytes)
    {
        return (bytes / (double)ProofReplayCaps.GIBIBYTE).ToString("F1", CultureInfo.InvariantCulture);
    }

    #endregion
}
