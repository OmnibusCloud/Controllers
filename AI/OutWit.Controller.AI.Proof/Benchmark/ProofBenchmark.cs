using System.Globalization;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The results of the controller's benchmarks. A rate is entries of a fixed set a second at the machine's
/// own degree, in one unit for every activity, so the planner compares machines and never activities. A
/// machine that cannot do an activity's work, or was too full to be measured, gives the engine's unmeasured
/// result (a rate of 1 and no iteration), with why: the planner ranks it last. It cannot be told "never":
/// what keeps the work from a machine that can never hold it is the memory its activity requires
/// (<see cref="Node.ProofNodeNeeds"/>).
/// </summary>
internal static class ProofBenchmark
{
    #region Constants

    /// <summary>The unit of every rate. Moves with every change of a set's cost.</summary>
    public const string UNIT = "proof-bench@v1";

    /// <summary>The key of the degree a rate was measured at.</summary>
    public const string DEGREE = "degree";

    /// <summary>The key of why there is no rate.</summary>
    public const string REASON = "reason";

    /// <summary>The words of a measurement that failed for a reason its log says.</summary>
    public const string FAILED = "the measurement failed; the log says why";

    /// <summary>The words of a machine that gave another verdict on the set than every machine must.</summary>
    public const string WRONG = "this machine judges the fixed set otherwise than it must be judged; the log says which item";

    private const string SECONDS = "seconds_each";
    private const string COUNT = "entries";

    #endregion

    #region Functions

    /// <summary>
    /// A measured rate.
    /// </summary>
    /// <param name="count">How many entries were worked on.</param>
    /// <param name="seconds">The seconds of each one's own process time, in all.</param>
    /// <param name="degree">How many run at once.</param>
    /// <param name="elapsed">The wall-clock time of the measurement.</param>
    /// <returns>The result; the unmeasured one when nothing took any time.</returns>
    public static WitBenchmarkResult Rate(int count, double seconds, int degree, TimeSpan elapsed)
    {
        if (count < 1 || degree < 1 || !(seconds > 0))
            return Unmeasured(FAILED);

        return new WitBenchmarkResult
        {
            Rate = degree * count / seconds,
            Unit = UNIT,
            Elapsed = elapsed,
            Iterations = count,
            Custom = new Dictionary<string, string>
            {
                [DEGREE] = degree.ToString(CultureInfo.InvariantCulture),
                [COUNT] = count.ToString(CultureInfo.InvariantCulture),
                [SECONDS] = (seconds / count).ToString("F3", CultureInfo.InvariantCulture)
            }
        };
    }

    /// <summary>
    /// No rate, and why.
    /// </summary>
    /// <param name="reason">Why, in words without a path or a name.</param>
    /// <returns>The engine's unmeasured result with the reason.</returns>
    public static WitBenchmarkResult Unmeasured(string reason)
    {
        return new WitBenchmarkResult
        {
            Rate = WitBenchmarkResult.Default.Rate,
            Unit = UNIT,
            Elapsed = TimeSpan.Zero,
            Iterations = 0,
            Custom = new Dictionary<string, string> { [REASON] = reason }
        };
    }

    /// <summary>
    /// A result in words, for the log.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The rate and what it was measured with, or why there is none.</returns>
    public static string Describe(WitBenchmarkResult result)
    {
        return result.Iterations == 0
            ? "not measured: " + (result.Custom != null && result.Custom.TryGetValue(REASON, out var reason) ? reason : FAILED)
            : string.Create(CultureInfo.InvariantCulture, $"{result.Rate:F3} {result.Unit} at degree {result.Custom?[DEGREE]} ({result.Custom?[COUNT]} entries, {result.Custom?[SECONDS]} s each, {result.Elapsed.TotalSeconds:F0} s in all)");
    }

    #endregion
}
