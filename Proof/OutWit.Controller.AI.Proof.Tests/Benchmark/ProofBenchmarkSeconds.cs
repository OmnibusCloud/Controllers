namespace OutWit.Controller.AI.Proof.Tests.Benchmark;

/// <summary>
/// The seconds an entry takes a machine, by its benchmark and in a share of a run.
/// </summary>
/// <param name="Check">A check, by the rate.</param>
/// <param name="Recheck">A re-check of a share.</param>
/// <param name="Challenge">A challenge, by the rate.</param>
/// <param name="Exported">A challenge of a share.</param>
internal sealed record ProofBenchmarkSeconds(double Check, double Recheck, double Challenge, double Exported)
{
    #region Functions

    /// <summary>The least of two measurements, each time by itself: what else the machine did only added to it.</summary>
    /// <param name="other">The other measurement.</param>
    /// <returns>The least.</returns>
    public ProofBenchmarkSeconds Least(ProofBenchmarkSeconds other)
    {
        return new ProofBenchmarkSeconds(Math.Min(Check, other.Check), Math.Min(Recheck, other.Recheck), Math.Min(Challenge, other.Challenge), Math.Min(Exported, other.Exported));
    }

    #endregion
}
