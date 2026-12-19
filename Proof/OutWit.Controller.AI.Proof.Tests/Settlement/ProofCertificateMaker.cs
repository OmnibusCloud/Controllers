using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using static OutWit.Controller.AI.Proof.Tests.Settlement.ProofCertificateCombinations;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>Makes the steps of one binding, each value once: the states share them.</summary>
internal sealed class ProofCertificateMaker(string binding)
{
    private List<ProofStepData?>? m_fasts;
    private List<ProofCertificateFullPart>? m_fulls;

    /// <summary>The standard axioms, which a passed check audits.</summary>
    public List<string> Standard => [.. AXIOM_SETS[0]];

    /// <summary>Every refusal the statement check can settle: a mismatch and an axiom outside the policy, on each agreement.</summary>
    public IEnumerable<ProofStepData> CheckRefusals()
    {
        foreach (var agreement in AGREEMENTS)
        {
            yield return Answer(ProofRunWords.STATEMENT_CHECK, ProofResultWords.STATEMENT_MISMATCH, agreement, Standard);
            yield return Answer(ProofRunWords.STATEMENT_CHECK, ProofResultWords.AXIOMS_REFUSED, agreement, [.. AXIOM_SETS[1]]);
        }
    }

    /// <summary>The statement check's other values: a pass on another agreement than the export's, one beyond the standard axioms, each failure, each dispute that stands.</summary>
    public IEnumerable<ProofStepData> CheckOthers(string exported)
    {
        foreach (var agreement in AGREEMENTS.Where(agreement => agreement != exported))
            yield return Answer(ProofRunWords.STATEMENT_CHECK, ProofResultWords.ACCEPTED, agreement, Standard);

        yield return Answer(ProofRunWords.STATEMENT_CHECK, ProofResultWords.ACCEPTED, exported, [.. AXIOM_SETS[1]]);
        foreach (var failure in FAILURES)
            yield return Fail(ProofRunWords.STATEMENT_CHECK, failure);

        foreach (var standing in ProofRunWords.DISPUTES_STANDING)
            yield return Dispute(ProofRunWords.STATEMENT_CHECK, standing);
    }

    /// <summary>
    /// The full stage's answers of each kind on two copies, the pre-check accepted: compare accepted, rejected each
    /// way or not completed, beside kernel accepted or rejected; and the caps over the ceiling.
    /// </summary>
    public List<ProofCertificateFullPart> FullProbes()
    {
        var caps = new ProofStepData { Step = ProofRunRefusals.CAPS, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED };
        var precheck = Answer(ProofRunRefusals.PRECHECK, ProofResultWords.ACCEPTED, ProofRunWords.COPIES);
        var compares = new[] { ProofResultWords.ACCEPTED, ProofResultWords.KERNEL_REJECTED, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.AXIOMS_REFUSED }
            .Select(outcome => Answer(ProofResultWords.COMPARE, outcome, ProofRunWords.COPIES, Standard))
            .Append(Fail(ProofResultWords.COMPARE, ProofResultWords.UNAVAILABLE))
            .ToList();
        var kernels = new[] { ProofResultWords.ACCEPTED, ProofResultWords.KERNEL_REJECTED }.Select(outcome => Answer(ProofResultWords.KERNEL, outcome, ProofRunWords.COPIES)).ToList();
        return [Fulls()[0], .. from compare in compares from kernel in kernels select new ProofCertificateFullPart(caps, precheck, compare, kernel)];
    }

    public ProofStepData Answer(string step, string outcome, string agreement, List<string>? axioms = null)
    {
        return new ProofStepData
        {
            Step = step,
            Execution = ProofResultWords.COMPLETED,
            Outcome = outcome,
            SettledBy = agreement,
            Dispute = agreement == ProofRunWords.DISPUTE ? ProofRunWords.RESOLVED : "",
            CopiesAsked = 2,
            CopiesCompleted = agreement == ProofRunWords.ONE_COPY ? 1 : 2,
            MachinesAgreed = Machines(agreement),
            Axioms = axioms ?? []
        };
    }

    public ProofStepData Refuse(string step, string code, string agreement)
    {
        var refused = Answer(step, ProofResultWords.UNDETERMINED, agreement);
        refused.Refusal = code;
        return refused;
    }

    public ProofStepData RefuseStanding(string step, string code, string standing)
    {
        return new ProofStepData
        {
            Step = step,
            Execution = ProofResultWords.COMPLETED,
            Outcome = ProofResultWords.UNDETERMINED,
            Refusal = code,
            SettledBy = ProofRunWords.DISPUTE,
            Dispute = standing,
            CopiesAsked = 2,
            CopiesCompleted = 2
        };
    }

    public ProofStepData Fail(string step, string execution)
    {
        return new ProofStepData { Step = step, Execution = execution, Outcome = ProofResultWords.UNDETERMINED, CopiesAsked = 2 };
    }

    public ProofStepData Dispute(string step, string standing)
    {
        return new ProofStepData { Step = step, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.UNDETERMINED, Dispute = standing, CopiesAsked = 2, CopiesCompleted = 2 };
    }

    /// <summary>Every way a preparation stops the run: its refusal on each agreement, a dispute that stands, each failure.</summary>
    public IEnumerable<ProofStepData> Stops(string step, string refusal, bool standingRefusal, bool disputes = false)
    {
        foreach (var agreement in AGREEMENTS)
            yield return Refuse(step, refusal, agreement);

        foreach (var standing in ProofRunWords.DISPUTES_STANDING)
        {
            if (standingRefusal)
                yield return RefuseStanding(step, refusal, standing);

            if (disputes)
                yield return Dispute(step, standing);
        }

        foreach (var failure in FAILURES)
            yield return Fail(step, failure);
    }

    /// <summary>Every value of the fast stage: an acceptance and a rejection on each agreement, its refusal, a dispute that stands, each failure.</summary>
    public List<ProofStepData?> Fasts()
    {
        return m_fasts ??=
        [
            .. AGREEMENTS.Select(agreement => Answer(ProofResultWords.FAST, ProofResultWords.ACCEPTED, agreement)),
            .. AGREEMENTS.Select(agreement => Answer(ProofResultWords.FAST, ProofResultWords.KERNEL_REJECTED, agreement)),
            .. AGREEMENTS.Select(agreement => Refuse(ProofResultWords.FAST, ProofRunRefusals.LOAD_ERROR, agreement)),
            .. ProofRunWords.DISPUTES_STANDING.Select(standing => Dispute(ProofResultWords.FAST, standing)),
            .. FAILURES.Select(failure => Fail(ProofResultWords.FAST, failure))
        ];
    }

    /// <summary>
    /// Every value of the full stage: the caps over the ceiling (nothing sent); or the
    /// pre-check accepted with every answer of compare and kernel, refused with each code
    /// (compare and kernel stopped at it), or unsettled (no copy finished it: compare and
    /// kernel failed or disputed).
    /// </summary>
    public List<ProofCertificateFullPart> Fulls()
    {
        if (m_fulls is not null)
            return m_fulls;

        var caps = new ProofStepData { Step = ProofRunRefusals.CAPS, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED };
        var over = caps.Clone();
        over.Outcome = ProofResultWords.UNDETERMINED;
        over.Refusal = ProofRunRefusals.CAP_OVER_CEILING;

        var compares = new List<ProofStepData>();
        foreach (var agreement in AGREEMENTS)
        {
            foreach (var axioms in AXIOM_SETS)
            {
                compares.Add(Answer(ProofResultWords.COMPARE, ProofResultWords.ACCEPTED, agreement, axioms));
                compares.Add(Answer(ProofResultWords.COMPARE, ProofResultWords.KERNEL_REJECTED, agreement, axioms));
            }

            compares.Add(Answer(ProofResultWords.COMPARE, ProofResultWords.STATEMENT_MISMATCH, agreement));
            compares.Add(Answer(ProofResultWords.COMPARE, ProofResultWords.AXIOMS_REFUSED, agreement));
        }

        List<ProofStepData> kernels =
        [
            .. AGREEMENTS.Select(agreement => Answer(ProofResultWords.KERNEL, ProofResultWords.ACCEPTED, agreement)),
            .. AGREEMENTS.Select(agreement => Answer(ProofResultWords.KERNEL, ProofResultWords.KERNEL_REJECTED, agreement))
        ];

        List<ProofStepData> Unanswered(string step)
        {
            return [.. ProofRunWords.DISPUTES_STANDING.Select(standing => Dispute(step, standing)), .. FAILURES.Select(failure => Fail(step, failure))];
        }

        compares.AddRange(Unanswered(ProofResultWords.COMPARE));
        kernels.AddRange(Unanswered(ProofResultWords.KERNEL));

        var fulls = new List<ProofCertificateFullPart> { new(over, null, null, null) };
        foreach (var agreement in AGREEMENTS)
        {
            var precheck = Answer(ProofRunRefusals.PRECHECK, ProofResultWords.ACCEPTED, agreement);
            fulls.AddRange(from compare in compares from kernel in kernels select new ProofCertificateFullPart(caps, precheck, compare, kernel));

            foreach (var code in ProofRunRefusals.PRECHECK_CODES.Concat([ProofRunRefusals.EXPORT_SIZE_MISMATCH, ProofRunRefusals.EXPORT_DIGEST_MISMATCH]))
                fulls.Add(new ProofCertificateFullPart(caps, Refuse(ProofRunRefusals.PRECHECK, code, agreement), Refuse(ProofResultWords.COMPARE, code, agreement), Refuse(ProofResultWords.KERNEL, code, agreement)));
        }

        fulls.AddRange(from compare in Unanswered(ProofResultWords.COMPARE) from kernel in Unanswered(ProofResultWords.KERNEL) select new ProofCertificateFullPart(caps, null, compare, kernel));
        return m_fulls = fulls;
    }

    private int Machines(string agreement)
    {
        return binding switch
        {
            ProofRunWords.BOUND => agreement == ProofRunWords.ONE_COPY ? 1 : 2,
            ProofRunWords.MIXED => 1,
            _ => 0
        };
    }
}
