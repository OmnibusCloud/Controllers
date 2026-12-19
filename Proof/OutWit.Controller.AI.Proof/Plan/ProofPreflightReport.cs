using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// Makes the preflight of an item set and a <c>check</c> run's options (<see cref="ProofCheckPreflightData"/>):
/// the set read as a run reads it, the options checked by name and stated as numbers, the packages a run
/// would cut the set into, the nominal bound of the candidates' own budgets and, in words, what a run moves.
/// Nothing here is an estimate of time: how long a proof takes cannot be told from its text.
/// </summary>
internal static class ProofPreflightReport
{
    #region Constants

    /// <summary>The sentence of a set without a row.</summary>
    public const string EMPTY = "The item set has no row: a run would be refused.";

    /// <summary>The sentence of a set whose every row is refused.</summary>
    public const string ALL_REFUSED = "Every row of the item set is refused: a run would send nothing to a machine, and its results would say why for each row.";

    /// <summary>The sentence of a set a limit cut.</summary>
    public const string TRUNCATED = "The set is larger than a run reads: the row that crosses the limit is refused with its code, and nothing behind it is read.";

    /// <summary>The sentence of the nominal bound.</summary>
    public const string BOUND = "The nominal bound is the taken items and, twice each, the most items the samples check again, times the hard cap: the items' own budgets, not an estimate of the job's time. "
                                + "It leaves out making the profile ready, its import by each process, the challenges' exports, the accepted items checked again for an export another item shares, other work that is sent again, and the confirmations.";

    /// <summary>The sentence of a policy that names <c>sorryAx</c>.</summary>
    public const string SORRY = "'permitted_axioms' names 'sorryAx', which no policy permits: an item that rests on it is refused all the same.";

    /// <summary>The sentence of a policy that names an axiom of a native evaluation.</summary>
    public const string NATIVE_NAMED = "'permitted_axioms' names an axiom of a native evaluation: such axioms are permitted by 'allow_native' alone, never by their names.";

    /// <summary>The sentence of <c>allow_native</c>.</summary>
    public const string NATIVE_ALLOWED = "'allow_native' is on: an accepted item that rests on a native evaluation is never confirmed, since no kernel checks what compiled code computed.";

    #endregion

    #region Functions

    /// <summary>
    /// Reads a set and makes its preflight. Options out of range are said, not thrown: the set is read all
    /// the same, with each such option at its default.
    /// </summary>
    /// <param name="path">The set's local file.</param>
    /// <param name="options">The run's options as given; null for the defaults.</param>
    /// <param name="cancellation">The job's cancellation, looked at before every row.</param>
    /// <returns>The preflight.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static ProofCheckPreflightData Of(string path, ProofCheckOptionsData? options, CancellationToken cancellation = default)
    {
        return Of(ProofPlanSetScan.Read(path, cancellation), options ?? new ProofCheckOptionsData());
    }

    /// <summary>
    /// Makes the preflight of a set that was read.
    /// </summary>
    /// <param name="scan">The set, read to its end.</param>
    /// <param name="options">The run's options as given.</param>
    /// <returns>The preflight.</returns>
    public static ProofCheckPreflightData Of(ProofPlanSetScan scan, ProofCheckOptionsData options)
    {
        var summary = scan.Summary;
        var problems = ProofPlanOptions.Problems(options);
        var readable = ProofCheckOptionsRules.Resolve(ProofCheckOptionsRules.Readable(options));
        var packages = ProofPlanPackages.Of(summary.Accepted);

        return new ProofCheckPreflightData
        {
            Runnable = problems.Count == 0 && summary.Rows > 0,
            Rows = summary.Rows,
            Accepted = summary.Accepted,
            Refused = summary.Refused,
            BytesRead = summary.BytesRead,
            BytesReadSha256 = summary.BytesReadSha256,
            Challenges = scan.Challenges,
            RefusalCodes = [.. summary.RefusalCodes.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => ProofCountData.Of(pair.Key, pair.Value))],
            Refusals = [.. summary.Refusals.Select(refusal => refusal.Clone())],
            OptionProblems = [.. problems],
            Profile = ProofProfilePins.ID,
            MaxHeartbeats = readable.MaxHeartbeats,
            HardCapSeconds = readable.HardCapSeconds,
            PermittedAxioms = readable.PermittedAxioms,
            AllowNative = readable.AllowNative,
            Confirm = readable.Confirm,
            ConfirmRate = readable.ConfirmRate,
            RecheckRate = readable.RecheckRate,
            NominalCheckBoundSeconds = ((long)summary.Accepted + (long)ProofPlanTraffic.RECHECK_COPIES * ProofSample.MostRechecked(readable.RecheckRate, summary.Accepted)) * readable.HardCapSeconds,
            Packages = packages.Count,
            ItemsPerPackage = packages.Largest,
            Messages = [.. Messages(scan, readable)]
        };
    }

    #endregion

    #region Tools

    private static IEnumerable<string> Messages(ProofPlanSetScan scan, ProofCheckOptionsData options)
    {
        if (scan.Summary.Rows == 0)
            yield return EMPTY;
        else if (scan.Summary.Accepted == 0)
            yield return ALL_REFUSED;

        if (scan.Summary.Truncated)
            yield return TRUNCATED;

        if (options.PermittedAxioms.Contains(ProofAxioms.SORRY, StringComparer.Ordinal))
            yield return SORRY;

        if (options.PermittedAxioms.Any(ProofAxioms.IsNative))
            yield return NATIVE_NAMED;

        if (options.AllowNative)
            yield return NATIVE_ALLOWED;

        yield return BOUND;

        if (scan.Summary.Accepted == 0)
            yield break;

        yield return ProofPlanTraffic.Of(scan.Summary.Accepted, scan.Challenges, options).Describe();
        yield return ProofPlanTraffic.FIGURES;
    }

    #endregion
}
