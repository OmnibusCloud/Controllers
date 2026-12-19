using System;
using System.Threading;
using NUnit.Framework;

namespace OutWit.Controller.Testing;

/// <summary>
/// How long a test waits for a job. A job that never ends must fail its test, not hang the run.
/// </summary>
internal static class JobWaits
{
    #region Constants

    /// <summary>The longest a test waits for a job to finish. Far above what any job here needs: it is not a measure of speed.</summary>
    public static readonly TimeSpan LIMIT = TimeSpan.FromSeconds(60);

    /// <summary>How long a test looks on to see that a paused job stays where it is, or lets an activity begin.</summary>
    public static readonly TimeSpan MOMENT = TimeSpan.FromMilliseconds(300);

    /// <summary>A pause nobody waits for: <c>Pause(30000)</c> in a script that is cancelled.</summary>
    public static readonly TimeSpan LONG_PAUSE = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan CLOCK_STEP = TimeSpan.FromMilliseconds(20);

    #endregion

    #region Functions

    /// <summary>
    /// Waits until the job has finished and fails the test when it has not in <see cref="LIMIT"/>.
    /// </summary>
    /// <param name="finished">Set by the job's <c>ProcessingFinished</c>.</param>
    public static void WaitForJob(this WaitHandle finished)
    {
        if (!finished.WaitOne(LIMIT))
            Assert.Fail($"The job did not finish in {LIMIT.TotalSeconds:F0} s.");
    }

    /// <summary>
    /// The least a job that waits can take by the clock: a timer may end one step of it early.
    /// There is no helper for the most: that is the machine's load, not the job's.
    /// </summary>
    /// <param name="milliseconds">What the script waits in all.</param>
    /// <returns>The time to compare with.</returns>
    public static TimeSpan AtLeast(int milliseconds)
    {
        return TimeSpan.FromMilliseconds(milliseconds) - CLOCK_STEP;
    }

    #endregion
}
