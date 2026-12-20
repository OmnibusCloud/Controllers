using System.Diagnostics;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A program of the stand-ins that ran (<see cref="ProofNodeLeanFake.Uses"/>).
/// </summary>
/// <param name="Kind">What it was.</param>
/// <param name="Start">When it had its share of the machine, by <see cref="Stopwatch.GetTimestamp"/>.</param>
/// <param name="End">When it ended.</param>
internal sealed record ProofNodeLeanUse(ProofNodeLeanKind Kind, long Start, long End)
{
    #region Functions

    /// <summary>The time from the first program's start to the last one's end.</summary>
    /// <param name="uses">The programs.</param>
    /// <returns>The time.</returns>
    public static TimeSpan Span(IReadOnlyCollection<ProofNodeLeanUse> uses)
    {
        return Stopwatch.GetElapsedTime(uses.Min(use => use.Start), uses.Max(use => use.End));
    }

    #endregion
}
