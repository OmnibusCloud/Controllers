using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// A program of the toolchain that the machine ended, not its input, is run once more.
/// <para>
/// Every Lean process of the profile maps the profile's compiled files, and on Windows it is charged
/// commit for the whole of them (<see cref="ProofDegree"/>). The admission counts what the page files
/// may still grow by as commit that can be charged, and Windows grows a page file when the charge
/// reaches its limit: while it does, memory requests may be denied (the system's own words). The
/// admission lets only as many processes begin the import together as the commit free then holds, and
/// one when it holds none; that one, and whatever else runs on the machine, may still meet a page file
/// that grows: Lean cannot read a compiled file ("failed to read file '...olean'", an error on the text's
/// import line for <c>lean</c>, an exit of 1 for the exporter), or an allocation fails
/// (<c>std::bad_alloc</c>, an exit of the system's own), and the program ends at once. Nothing of
/// the item is in that, and an accepted item whose export is lost so is an acceptance no other
/// machine can repeat, which sends it to three more machines. The same program run a moment later,
/// once the page files have grown or the others have ended, gives its answer: it is run once more,
/// after the admission's period of reading the machine again
/// (<see cref="ProofDegreeAdmission.Reread"/>), with its share taken again. What a run gives that is
/// not such an ending (a verdict, a cap, a refusal of the pre-check, a cancel, a program that did not
/// start) is its answer at once, and so is the second run's whatever it is.
/// </para>
/// <para>
/// The second runs of a process go one at a time. Programs the machine ended together, run again
/// together, meet the same want of memory: four exporters started at once on a hosted Windows runner
/// of 16 GiB all ended so, and so did their second runs when they started together again.
/// </para>
/// </summary>
internal static class ProofLeanRetry
{
    #region Constants

    /// <summary>How many times a program runs at the most: once, and once more after the machine ended it.</summary>
    public const int ATTEMPTS = 2;

    /// <summary>Lets the second runs of the process go one at a time.</summary>
    private static readonly SemaphoreSlim AGAIN = new(1, 1);

    #endregion

    #region Functions

    /// <summary>
    /// Runs a program, and once more after a pause when the machine ended it; the second runs of the process one at a
    /// time.
    /// </summary>
    /// <typeparam name="T">What a run gives.</typeparam>
    /// <param name="attempt">One run, which takes its share of the machine itself.</param>
    /// <param name="endedByMachine">Whether a run's result is an ending of the machine's.</param>
    /// <param name="admission">The admission the runs take their shares from; its period of reading the machine again is the pause.</param>
    /// <param name="token">Cancels the pause and the wait for the turn of a second run: the first run's result is the answer then.</param>
    /// <returns>The last run's result.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static T Run<T>(Func<T> attempt, Func<T, bool> endedByMachine, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(endedByMachine);
        ArgumentNullException.ThrowIfNull(admission);

        var result = attempt();
        for (var run = 1; run < ATTEMPTS && endedByMachine(result); run++)
        {
            if (token.IsCancellationRequested || token.WaitHandle.WaitOne(admission.Reread))
                break;

            try
            {
                AGAIN.Wait(token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                result = attempt();
            }
            finally
            {
                AGAIN.Release();
            }
        }

        return result;
    }

    /// <summary>
    /// Whether Lean ended for the machine: it crashed without a cap or a cancel, at the import of the profile or with
    /// an exit or a signal that no text gives it. An import that passed its own cap is the machine's want too, but is not
    /// run again: it had its minutes.
    /// </summary>
    /// <param name="execution">How the run ended.</param>
    /// <param name="cause">Why it gave no verdict.</param>
    /// <returns>True for such an ending.</returns>
    public static bool IsEndedByMachine(ProofCheckExecution execution, ProofCheckCause cause)
    {
        return execution == ProofCheckExecution.Crashed && cause is ProofCheckCause.ProfileNotLoaded or ProofCheckCause.ExitUnexpected or ProofCheckCause.Signal;
    }

    /// <summary>Whether a run of <c>lean</c> on an item ended for the machine (<see cref="IsEndedByMachine(ProofCheckExecution, ProofCheckCause)"/>).</summary>
    /// <param name="result">The run.</param>
    /// <returns>True for such an ending.</returns>
    /// <exception cref="ArgumentNullException">The result is null.</exception>
    public static bool IsEndedByMachine(ProofCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return IsEndedByMachine(result.Execution, result.Cause);
    }

    #endregion
}
