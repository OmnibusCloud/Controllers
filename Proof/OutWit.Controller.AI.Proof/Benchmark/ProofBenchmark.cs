using System.Globalization;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The results of the controller's benchmarks. A rate is the answered entries of the fixed packages a second, by the
/// clock on the wall, while the machine works on them as it works on its share of a run
/// (<see cref="ProofBenchmarkShare{TEntry, TRow}"/>): what a package costs is in it whole, and Grid deals packages by it.
/// One activity's rates are compared from machine to machine, never with another activity's. A machine that cannot do
/// an activity's work, or was too full to be measured, gives the engine's unmeasured result (a rate of 1 and no
/// iteration), with why: the planner ranks it last. It cannot be told "never": what keeps the work from a machine that
/// can never hold it is the memory its activity requires (<see cref="Node.ProofNodeNeeds"/>).
/// </summary>
internal static class ProofBenchmark
{
    #region Constants

    /// <summary>
    /// The unit of every rate, in the capabilities document's word. It names the benchmark and not what one entry costs:
    /// a server takes the rates of one version of a controller alone, so two versions' rates never meet.
    /// </summary>
    public const string UNIT = ProofDocumentWords.BENCHMARK_UNIT;

    /// <summary>The key of the degree a rate was measured at.</summary>
    public const string DEGREE = "degree";

    /// <summary>The key of how many of the entries were answered.</summary>
    public const string ANSWERED = "answered";

    /// <summary>The key of why there is no rate.</summary>
    public const string REASON = "reason";

    /// <summary>The words of a measurement that failed for a reason its log says.</summary>
    public const string FAILED = "the measurement failed; the log says why";

    /// <summary>The words of a machine that gave another verdict on the set than every machine must.</summary>
    public const string WRONG = "this machine judges the fixed set otherwise than it must be judged; the log says which item";

    /// <summary>The words of a machine that was done with nothing in the time a measurement has.</summary>
    public const string SLOW = "this machine finished no entry of the fixed set in the time the measurement has";

    private const string COUNT = "entries";

    #endregion

    #region Functions

    /// <summary>
    /// A measured rate.
    /// </summary>
    /// <param name="answered">How many entries were answered.</param>
    /// <param name="entries">How many were worked on.</param>
    /// <param name="elapsed">The wall-clock time from the first package's start to the last one's end.</param>
    /// <param name="degree">How many processes the machine held at once.</param>
    /// <returns>The result; the unmeasured one when nothing was answered or took any time.</returns>
    public static WitBenchmarkResult Rate(int answered, int entries, TimeSpan elapsed, int degree)
    {
        if (answered < 1 || entries < answered || elapsed <= TimeSpan.Zero)
            return Unmeasured(FAILED);

        return new WitBenchmarkResult
        {
            Rate = answered / elapsed.TotalSeconds,
            Unit = UNIT,
            Elapsed = elapsed,
            Iterations = entries,
            Custom = new Dictionary<string, string>
            {
                [DEGREE] = degree.ToString(CultureInfo.InvariantCulture),
                [COUNT] = entries.ToString(CultureInfo.InvariantCulture),
                [ANSWERED] = answered.ToString(CultureInfo.InvariantCulture)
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
            : string.Create(CultureInfo.InvariantCulture, $"{result.Rate:F4} {result.Unit} at degree {result.Custom?[DEGREE]} ({result.Custom?[ANSWERED]} of {result.Custom?[COUNT]} entries answered in {result.Elapsed.TotalSeconds:F0} s)");
    }

    #endregion
}
