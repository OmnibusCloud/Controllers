using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// Holds a written certificate, or a written row of the results, to what the presence rules demand
/// of its members (<see cref="ProofPresenceRules.Certificate"/>, <see cref="ProofPresenceRules.Row"/>): each demand read at its member's place in the
/// document, a member named by a dimension or a stage being its <c>result</c> or its <c>state</c>,
/// and a member a stage that did not run leaves out being null.
/// </summary>
internal static class ProofPresenceCheck
{
    #region Constants

    /// <summary>Where each member a demand names stands in the document: its path, and whether the demand is of every item of a list.</summary>
    private static readonly IReadOnlyDictionary<string, string> PLACES = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ProofPresenceRules.VERSIONS_PROFILE] = "versions.profile",
        [ProofPresenceRules.CHALLENGE_EXPORT_SHA256] = "claim.challenge.export_sha256",
        [ProofPresenceRules.CHALLENGE_EXPORT_BYTES] = "claim.challenge.export_bytes",
        [ProofPresenceRules.THEOREM_AXIOMS] = "claim.theorems[].axioms",
        [ProofPresenceRules.INPUTS_EXPORT] = "inputs.export",
        [ProofPresenceRules.INPUTS_PRECHECK] = "inputs.export.precheck",
        [ProofPresenceRules.INPUTS_VERIFIED] = "inputs.export.verified",
        [ProofPresenceRules.STAGES_FAST] = "stages.fast.state",
        [ProofPresenceRules.STAGES_FAST_OUTCOME] = "stages.fast.outcome",
        [ProofPresenceRules.STAGES_FAST_SECONDS] = "stages.fast.seconds",
        [ProofPresenceRules.STAGES_FULL] = "stages.full.state",
        [ProofPresenceRules.STAGES_FULL_OUTCOME] = "stages.full.outcome",
        [ProofPresenceRules.STAGES_FULL_DECLARATIONS] = "stages.full.declarations",
        [ProofPresenceRules.STATEMENT_INTEGRITY] = "dimensions.statement_integrity.result",
        [ProofPresenceRules.AXIOM_INTEGRITY] = "dimensions.axiom_integrity.result",
        [ProofPresenceRules.AXIOMS_USED] = "dimensions.axiom_integrity.used",
        [ProofPresenceRules.AXIOMS_NATIVE] = "dimensions.axiom_integrity.native",
        [ProofPresenceRules.KERNEL_VERIFICATION] = "dimensions.kernel_verification.result",
        [ProofPresenceRules.EXECUTION_INTEGRITY] = "dimensions.execution_integrity.result",
        [ProofPresenceRules.RECIPE] = "recheck.recipe",
        [ProofPresenceRules.COMMANDS] = "recheck.commands",
        [ProofPresenceRules.MEASURED_SECONDS] = "recheck.measured_seconds",
        [ProofPresenceRules.ENDINGS] = "stages.full.verifications[].ending",
        [ProofPresenceRules.PEAKS] = "stages.full.verifications[].peak_bytes",
        [ProofPresenceRules.COMPARE_SECONDS] = "stages.full.verifications[compare].seconds",
        [ProofPresenceRules.KERNEL_SECONDS] = "stages.full.verifications[kernel].seconds"
    };

    #endregion

    #region Functions

    /// <summary>The demands a written certificate, or a written row of the results, does not meet.</summary>
    /// <param name="document">The written certificate or row.</param>
    /// <param name="demands">What the presence rules demand for its state.</param>
    /// <param name="row">Whether the document is a row, whose members are named by their own paths.</param>
    /// <returns>One sentence a demand not met; none when all are.</returns>
    public static IReadOnlyList<string> Unmet(JsonElement document, IReadOnlyList<ProofPresenceData> demands, bool row = false)
    {
        var unmet = new List<string>();
        foreach (var demand in demands)
        {
            var place = demand.Member;
            if (!row && !PLACES.TryGetValue(demand.Member, out place))
            {
                unmet.Add($"{demand.Member} has no place in the document");
                continue;
            }

            foreach (var value in At(document, place))
            {
                var meets = demand.Demand switch
                {
                    ProofPresenceRules.NULL => value is null || value.Value.ValueKind == JsonValueKind.Null,
                    ProofPresenceRules.EMPTY => value is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() == 0,
                    _ => value is { ValueKind: JsonValueKind.String } word && word.GetString() == demand.Demand
                };

                if (!meets)
                    unmet.Add($"{demand.Member} is {value?.GetRawText() ?? "absent"} where the rules ask for {demand.Demand}");
            }
        }

        return unmet;
    }

    #endregion

    #region Tools

    /// <summary>The values at a place: one, or one an item of a list; null for a member that is not there.</summary>
    private static List<JsonElement?> At(JsonElement root, string place)
    {
        var current = new List<JsonElement?> { root };
        foreach (var part in place.Split('.'))
        {
            var bracket = part.IndexOf('[', StringComparison.Ordinal);
            var name = bracket < 0 ? part : part[..bracket];
            var filter = bracket < 0 ? null : part[(bracket + 1)..^1];
            var next = new List<JsonElement?>();
            foreach (var element in current)
            {
                if (element is not { ValueKind: JsonValueKind.Object } parent || !parent.TryGetProperty(name, out var member))
                {
                    next.Add(null);
                    continue;
                }

                if (filter is null)
                {
                    next.Add(member);
                    continue;
                }

                if (member.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var item in member.EnumerateArray())
                {
                    if (filter.Length == 0 || (item.TryGetProperty("verification", out var verification) && verification.GetString() == filter))
                        next.Add(item);
                }
            }

            current = next;
        }

        return current;
    }

    #endregion
}
