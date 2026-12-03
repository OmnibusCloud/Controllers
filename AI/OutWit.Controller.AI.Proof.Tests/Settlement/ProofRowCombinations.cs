using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// Every settled state of a <c>check</c> row the documents' contract allows: refused with each
/// code, without a result with each code, and answered with each first verdict on each path, by one machine or by
/// the two of the repair round, or by two that contradict each other; then for an accepted row each confirmation,
/// for a settled non-accepted row of one machine no re-check or each one (agreeing, another verdict, an acceptance
/// found, copies split, one answer, none); and for whatever two machines did not settle each outcome of the dispute
/// round with what it brought; each under both bindings and each label.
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
        yield return "split";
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
            switch (family)
            {
                case "undetermined":
                    foreach (var failure in FAILURES)
                        yield return new ProofRowStateData { Status = "ok", First = Answer("undetermined", failure, path, 1, binding) };

                    break;
                case "split":
                    foreach (var state in Disputes(new ProofRowStateData { Status = "ok", First = Answer("", "completed", path, 2, binding) }, "", binding))
                        yield return state;

                    break;
                default:
                    foreach (var state in Settled(family, path, binding))
                        yield return state;

                    break;
            }
        }
    }

    /// <summary>What can come of a first answer with a verdict.</summary>
    private static IEnumerable<ProofRowStateData> Settled(string verdict, string path, string binding)
    {
        var one = new ProofRowStateData { Status = "ok", First = Answer(verdict, "completed", path, 1, binding) };
        var two = new ProofRowStateData { Status = "ok", First = Answer(verdict, "completed", path, 2, binding) };
        foreach (var state in new[] { one, two }.SelectMany(state => Confirmed(state, verdict, binding)))
            yield return state;

        // One answer of the two that were asked when the first machine gave none.
        foreach (var state in Disputes(one, verdict, binding))
            yield return state;

        if (verdict == "accepted")
            yield break;

        // The re-check's two machines give one answer: the first one, another that is none of acceptance, or an acceptance.
        foreach (var other in (string[])[.. NOT_ACCEPTED, "accepted"])
        {
            var state = With(one, recheck: Answer(other, "completed", "fresh", 2, binding));
            if (other == verdict || (other != "accepted" && binding == "bound"))
                yield return state;
            else
            {
                foreach (var disputed in Disputes(state, verdict, binding))
                    yield return disputed;
            }
        }

        // They contradict each other, or one answer came, or none.
        foreach (var recheck in new[] { Answer("", "completed", "fresh", 2, binding), Answer(verdict, "completed", "fresh", 1, binding), Answer("", "", "", 0, binding) })
        {
            foreach (var disputed in Disputes(With(one, recheck: recheck), verdict, binding))
                yield return disputed;
        }
    }

    /// <summary>
    /// The dispute round a state goes to: settled by two machines for each verdict, or standing, with nothing, with one
    /// answer (the first one or another), or with answers that contradict each other. Answers the platform did not say
    /// the package of settle nothing. The round not having been sent is the last: it can only be a fault of the host.
    /// </summary>
    private static IEnumerable<ProofRowStateData> Disputes(ProofRowStateData state, string first, string binding)
    {
        if (binding == "bound")
        {
            foreach (var verdict in (string[])["accepted", .. NOT_ACCEPTED])
            {
                foreach (var confirmed in Confirmed(With(state, dispute: Answer(verdict, "completed", "fresh", 2, binding, "resolved")), verdict, binding))
                    yield return confirmed;
            }
        }

        yield return With(state, dispute: Answer("", "", "", 0, binding, "too_few_copies"));
        yield return With(state, dispute: Answer(first.Length > 0 ? first : "rejected", "completed", "fresh", 1, binding, "too_few_copies"));
        yield return With(state, dispute: Answer(first == "incomplete" ? "rejected" : "incomplete", "completed", "fresh", 1, binding, "too_few_copies"));
        yield return With(state, dispute: Answer("", "completed", "fresh", 3, binding, "no_majority"));
        yield return With(state, dispute: Answer(first.Length > 0 ? first : "rejected", "completed", "fresh", 3, "unbound", "surplus_copies"));
        yield return With(state);
    }

    private static IEnumerable<ProofRowStateData> Confirmed(ProofRowStateData state, string verdict, string binding)
    {
        if (verdict != "accepted")
        {
            yield return With(state);
            yield break;
        }

        foreach (var confirmation in Confirmations(binding))
        {
            var confirmed = With(state);
            confirmed.Confirmation = confirmation;
            yield return confirmed;
        }
    }

    private static ProofRowStateData With(ProofRowStateData state, ProofRowAnswerData? recheck = null, ProofRowAnswerData? dispute = null)
    {
        return new ProofRowStateData { Status = state.Status, First = state.First, Recheck = recheck ?? state.Recheck, Dispute = dispute ?? state.Dispute };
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
        return new ProofRowAnswerData { Verdict = verdict, Execution = execution, Path = path, Copies = copies, Machines = binding == "bound" && verdict.Length > 0 ? copies : 0, Dispute = dispute };
    }

    #endregion
}
