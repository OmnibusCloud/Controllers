using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// Every settled state of a <c>check</c> row the documents' contract allows: refused with each
/// code, without a result with each code, and answered with each first verdict on each path, then
/// for an accepted row each confirmation, for a settled non-accepted row no re-check or each one
/// (agreeing, another verdict, an acceptance found, copies split) with each outcome of the dispute
/// round it goes to; each under both bindings and each label.
/// </summary>
internal static class ProofRowCombinations
{
    #region Constants

    /// <summary>The verdicts a completed elaboration settles, accepted aside.</summary>
    public static readonly string[] NOT_ACCEPTED = ["rejected", "incomplete", "axioms_refused", "statement_mismatch", "challenge_error", "budget"];

    /// <summary>How an elaboration may not complete.</summary>
    public static readonly string[] FAILURES = ["timeout", "memory_cap", "crashed", "cancelled"];

    #endregion

    #region Functions

    /// <summary>The families of rows: refused, without a result, and answered by each first verdict.</summary>
    /// <returns>Each family's name.</returns>
    public static IEnumerable<string> Families()
    {
        yield return "refused";
        yield return "no_result";
        yield return "accepted";
        foreach (var verdict in NOT_ACCEPTED)
            yield return verdict;

        yield return "undetermined";
    }

    /// <summary>Every state of a family.</summary>
    /// <param name="family">The family.</param>
    /// <returns>The states.</returns>
    public static IEnumerable<ProofRowStateData> Family(string family)
    {
        foreach (var binding in new[] { "bound", "unbound" })
        {
            foreach (var expected in new[] { "accepted", "not_accepted", "none" })
            {
                foreach (var state in Answers(family, binding))
                {
                    state.Expected = expected;
                    state.Binding = binding;
                    yield return state;
                }
            }
        }
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofRowStateData> Answers(string family, string binding)
    {
        switch (family)
        {
            case "refused":
                foreach (var code in ProofRunRefusals.SANITIZER_CODES)
                    yield return new ProofRowStateData { Status = "refused", Code = code };

                yield break;
            case "no_result":
                foreach (var code in ProofRunRefusals.NO_RESULT_CODES)
                    yield return new ProofRowStateData { Status = "no_result", Code = code };

                yield break;
        }

        foreach (var path in new[] { "pool", "fresh" })
        {
            if (family == "undetermined")
            {
                foreach (var failure in FAILURES)
                    yield return new ProofRowStateData { Status = "ok", First = Answer("undetermined", failure, path, 1, binding) };

                continue;
            }

            var first = Answer(family, "completed", path, 1, binding);
            if (family == "accepted")
            {
                foreach (var confirmation in Confirmations(binding))
                    yield return new ProofRowStateData { Status = "ok", First = first, Confirmation = confirmation };

                continue;
            }

            foreach (var state in Rechecks(first, binding))
                yield return state;
        }
    }

    private static IEnumerable<ProofRowStateData> Rechecks(ProofRowAnswerData first, string binding)
    {
        ProofRowStateData State(ProofRowAnswerData? recheck, ProofRowAnswerData? dispute = null, ProofRowConfirmationData? confirmation = null)
        {
            return new ProofRowStateData { Status = "ok", First = first, Recheck = recheck, Dispute = dispute, Confirmation = confirmation };
        }

        yield return State(null);

        // The re-check's two copies agree: on the first verdict, or on another that is not accepted.
        foreach (var verdict in NOT_ACCEPTED)
            yield return State(Answer(verdict, "completed", "fresh", 2, binding));

        // They find an acceptance, or do not agree: the dispute round decides.
        foreach (var recheck in new[] { Answer("accepted", "completed", "fresh", 2, binding), Answer("", "completed", "fresh", 1, binding) })
        {
            foreach (var confirmation in Confirmations(binding))
                yield return State(recheck, Answer("accepted", "completed", "fresh", 2, binding, "resolved"), confirmation);

            foreach (var verdict in NOT_ACCEPTED)
                yield return State(recheck, Answer(verdict, "completed", "fresh", 2, binding, "resolved"));

            foreach (var standing in ProofRunWords.DISPUTES_STANDING)
                yield return State(recheck, Answer("", "completed", "fresh", 0, binding, standing));
        }
    }

    private static IEnumerable<ProofRowConfirmationData> Confirmations(string binding)
    {
        var machines = binding == "bound" ? 2 : 0;
        foreach (var settledBy in new[] { "copies", "dispute" })
        {
            yield return new ProofRowConfirmationData { Result = "confirmed", SettledBy = settledBy, Copies = 2, Machines = machines };
            foreach (var code in ProofRunWords.CONFIRMATION_CODES)
                yield return new ProofRowConfirmationData { Result = "refused", Code = code, SettledBy = settledBy, Copies = 2, Machines = machines };
        }

        foreach (var standing in ProofRunWords.DISPUTES_STANDING)
            yield return new ProofRowConfirmationData { Result = "disputed", Code = standing, Copies = 2 };

        yield return new ProofRowConfirmationData { Result = "confirmed", SettledBy = "one_copy", Copies = 2, Machines = machines / 2 };
        yield return new ProofRowConfirmationData { Result = "unavailable", Copies = 2 };
        yield return new ProofRowConfirmationData { Result = "not_asked" };
    }

    private static ProofRowAnswerData Answer(string verdict, string execution, string path, int copies, string binding, string dispute = "")
    {
        return new ProofRowAnswerData { Verdict = verdict, Execution = execution, Path = path, Copies = copies, Machines = binding == "bound" ? copies : 0, Dispute = dispute };
    }

    #endregion
}
