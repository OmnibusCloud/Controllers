using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Benchmark;

/// <summary>
/// A machine of a measured run of 128 items, for the tests of the rates (<see cref="ProofBenchmarkRateTests"/>).
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Degree">How many processes it holds.</param>
/// <param name="Import">A pooled import, in seconds.</param>
/// <param name="Item">An item in a pooled process.</param>
/// <param name="Fresh">A fresh program.</param>
/// <param name="Export">An exporter.</param>
/// <param name="Recheck">What the fleet took for a re-checked entry: its share's seconds over its entries, the mean of two runs.</param>
/// <param name="Challenge">What it took for a challenge.</param>
/// <param name="Old">The rate the benchmark of 1.0.4 gave it, for both.</param>
/// <param name="Faster">How many times faster than the machine's the stand-ins are where a test measures them by the clock.</param>
internal sealed record ProofBenchmarkMachine(string Name, int Degree, double Import, double Item, double Fresh, double Export, double Recheck, double Challenge, double Old, double Faster)
{
    #region Constants

    /// <summary>The four machines: one of fourteen processes, one of seven, and two small ones of two and of one.</summary>
    public static readonly IReadOnlyList<ProofBenchmarkMachine> ALL =
    [
        new("fast", 14, 2.5, 0.2, 8.8, 4.3, 1.31, 1.45, 4.811, 12.5),
        new("middle", 7, 27, 0.9, 30.2, 16, 6.63, 8.02, 0.946, 50),
        new("slow-1", 2, 19, 0.75, 19.5, 15.3, 13.8, 17.6, 0.293, 50),
        new("slow-2", 1, 19, 1, 21, 16, 29.0, 37.3, 0.262, 50)
    ];

    #endregion

    #region Functions

    /// <summary>The time its programs take, so many times faster.</summary>
    /// <param name="faster">How many times.</param>
    /// <returns>The time of each.</returns>
    public ProofNodeLeanCosts Costs(double faster)
    {
        return new ProofNodeLeanCosts(Of(Import), Of(Item), Of(Fresh), Of(Export));

        TimeSpan Of(double seconds)
        {
            return TimeSpan.FromSeconds(seconds / faster);
        }
    }

    /// <summary>The seconds programs take of the machine, one after another.</summary>
    /// <param name="uses">The programs.</param>
    /// <returns>The seconds, by its figures and not by a clock.</returns>
    public double Seconds(IEnumerable<ProofNodeLeanUse> uses)
    {
        return uses.Sum(use => use.Kind switch
        {
            ProofNodeLeanKind.Import => Import,
            ProofNodeLeanKind.Item => Item,
            ProofNodeLeanKind.Fresh => Fresh,
            ProofNodeLeanKind.Export => Export,
            _ => throw new ArgumentException($"a {use.Kind} is no program of a check or of a challenge", nameof(uses))
        });
    }

    #endregion
}
