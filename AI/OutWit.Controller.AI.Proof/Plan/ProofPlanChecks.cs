using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The plan of checks of a <c>check</c> run: one pure function from the rows whose first answers
/// settled and the job's options to the confirmations and the re-checks, planned once.
/// <list type="bullet">
/// <item><b>Confirmations.</b> With <c>confirm: all</c> every accepted row is confirmed; with
/// <c>confirm: sample</c> the share <c>confirmRate</c> of them, rounded up, chosen by the seeded
/// sample (<see cref="ProofPlanSample"/>), and the rest are <c>not_asked</c>. A chosen row without an
/// export is <c>unavailable</c>. Rows that returned the same export for the same challenge share one
/// confirmation: one for each confirmation key (the challenge key, the export's SHA-256, the job's
/// effective axiom policy, the verifier).</item>
/// <item><b>Re-checks.</b> The eligible rows are the settled ones of a verdict other than
/// <c>accepted</c> (<see cref="ELIGIBLE"/>). A row the set refused, a row no node answered and a
/// disputed one are not, nor is a row whose verdict is <c>undetermined</c>: a copy that did not
/// complete is no answer, and the repair round sends it again. <c>recheckRate</c> 0 samples nothing; any other rate samples
/// <c>min(eligible, max(50, ceil(rate * eligible)))</c> rows by the seeded sample of the job's id and
/// the row's index, and the plan records the indices.</item>
/// <item><b>Packages</b> of at most the package size (256, the size of a <c>check</c> package):
/// the confirmations of one challenge's export, and the re-checks of one challenge key, stay
/// together where they fit, so each package carries few challenges; a group larger than a package
/// is cut.</item>
/// </list>
/// </summary>
internal static class ProofPlanChecks
{
    #region Constants

    /// <summary>The most confirmations, or re-checked items, a package holds: the size of a <c>check</c> package.</summary>
    public const int MAX_PACKAGE = 256;

    /// <summary>The least re-checks a job samples when its rate is above 0 (all, when fewer are eligible).</summary>
    public const int LEAST_RECHECKS = 50;

    /// <summary>The verdicts of a settled row a re-check may sample.</summary>
    public static readonly IReadOnlyList<string> ELIGIBLE =
    [
        ProofResultWords.REJECTED, ProofResultWords.INCOMPLETE, ProofResultWords.AXIOMS_REFUSED, ProofResultWords.STATEMENT_MISMATCH,
        ProofResultWords.CHALLENGE_ERROR, ProofResultWords.BUDGET
    ];

    private static readonly Regex SHA256 = new("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

    #endregion

    #region Functions

    /// <summary>
    /// Plans the checks of a run.
    /// </summary>
    /// <param name="jobId">The job's id: the seed of the samples.</param>
    /// <param name="options">The job's options, as given (out of range ones are read as their defaults).</param>
    /// <param name="rows">The rows, each once by its index, their first answers settled.</param>
    /// <param name="packageSize">The most a package holds, 1 to <see cref="MAX_PACKAGE"/>.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentNullException">The id, the options or the rows are null, or a row is.</exception>
    /// <exception cref="ArgumentException">Two rows have one index.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The package size is out of its range.</exception>
    public static ProofPlan Plan(string jobId, ProofCheckOptionsData options, IEnumerable<ProofPlanRow> rows, int packageSize = MAX_PACKAGE)
    {
        ArgumentNullException.ThrowIfNull(jobId);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfLessThan(packageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(packageSize, MAX_PACKAGE);

        var all = rows.ToList();
        if (all.Any(row => row is null))
            throw new ArgumentNullException(nameof(rows), "A plan reads no null row.");

        if (all.Select(row => row.Index).Distinct().Count() != all.Count)
            throw new ArgumentException("Two rows have one index.", nameof(rows));

        var resolved = ProofCheckOptionsRules.Resolve(ProofCheckOptionsRules.Readable(options));
        var policy = ProofConfirmPolicy.Of(resolved.PermittedAxioms, resolved.AllowNative);

        var accepted = all.Where(IsAccepted).OrderBy(row => row.Index).ToList();
        var asked = resolved.Confirm == ProofConfirm.Sample
            ? ProofPlanSample.Select(ProofPlanSample.CONFIRM, jobId, accepted.Select(row => row.Index), ProofPlanSample.Count(resolved.ConfirmRate, accepted.Count, 0)).ToHashSet()
            : accepted.Select(row => row.Index).ToHashSet();
        var chosen = accepted.Where(row => asked.Contains(row.Index)).ToList();

        var confirmations = chosen.Where(HasExport)
            .GroupBy(row => policy.ConfirmationKey(row.ChallengeKey, row.ExportSha256), StringComparer.Ordinal)
            .Select(group => Confirmation(group.Key, policy, [.. group]))
            .GroupBy(confirmation => confirmation.ChallengeExportKey, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.OrderBy(confirmation => confirmation.Rows[0]).ToList());
        var confirmationPackages = Pack(confirmations, packageSize);

        var eligible = all.Where(IsEligible).ToList();
        var rechecks = ProofPlanSample.Select(ProofPlanSample.RECHECK, jobId, eligible.Select(row => row.Index), ProofPlanSample.Count(resolved.RecheckRate, eligible.Count, LEAST_RECHECKS));
        var byIndex = eligible.ToDictionary(row => row.Index);
        var recheckGroups = rechecks.GroupBy(index => byIndex[index].ChallengeKey, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.Order().ToList());

        return new ProofPlan
        {
            Confirmations = [.. confirmationPackages.SelectMany(package => package)],
            ConfirmationPackages = confirmationPackages,
            NotAsked = [.. accepted.Where(row => !asked.Contains(row.Index)).Select(row => row.Index)],
            Unavailable = [.. chosen.Where(row => !HasExport(row)).Select(row => row.Index)],
            Eligible = eligible.Count,
            Rechecks = rechecks,
            RecheckPackages = Pack(recheckGroups, packageSize)
        };
    }

    #endregion

    #region Tools

    /// <summary>A row whose first answer accepted its item.</summary>
    private static bool IsAccepted(ProofPlanRow row)
    {
        return row.Status == ProofRunWords.OK && row.Verdict == ProofResultWords.ACCEPTED;
    }

    /// <summary>A settled row with a verdict other than an acceptance: what a re-check may sample.</summary>
    private static bool IsEligible(ProofPlanRow row)
    {
        return row.Status == ProofRunWords.OK && ELIGIBLE.Contains(row.Verdict, StringComparer.Ordinal);
    }

    /// <summary>An accepted row that returned an export a confirmation can judge.</summary>
    private static bool HasExport(ProofPlanRow row)
    {
        return SHA256.IsMatch(row.ExportSha256) && row.ExportBytes > 0 && row.ChallengeKey.Length > 0 && row.Theorem.Length > 0;
    }

    private static ProofPlanConfirmation Confirmation(string key, ProofConfirmPolicy policy, List<ProofPlanRow> rows)
    {
        var first = rows.OrderBy(row => row.Index).First();
        return new ProofPlanConfirmation
        {
            Key = key,
            ChallengeKey = first.ChallengeKey,
            ChallengeExportKey = policy.ChallengeExportKey(first.ChallengeKey),
            Theorem = first.Theorem,
            ExportSha256 = first.ExportSha256,
            ExportBytes = first.ExportBytes,
            Rows = [.. rows.Select(row => row.Index).Order()]
        };
    }

    /// <summary>
    /// Packages of at most the size, in the groups' order: a group goes whole into the package
    /// being filled when it fits, else into the next; a group larger than a package is cut.
    /// </summary>
    private static IReadOnlyList<IReadOnlyList<T>> Pack<T>(IEnumerable<List<T>> groups, int size)
    {
        var packages = new List<IReadOnlyList<T>>();
        var current = new List<T>();
        foreach (var group in groups)
        {
            if (current.Count + group.Count > size && current.Count > 0)
            {
                packages.Add(current);
                current = [];
            }

            foreach (var entry in group)
            {
                if (current.Count == size)
                {
                    packages.Add(current);
                    current = [];
                }

                current.Add(entry);
            }
        }

        if (current.Count > 0)
            packages.Add(current);

        return packages;
    }

    #endregion
}
