using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// Every settled state of a certificate the documents' contract allows, made by walking the
/// pipeline: each step takes every value it can have (an answer on each kind of agreement, each
/// refusal it can state, each way of not completing, each dispute that stands), and a step that
/// stops the run leaves every later step not run. Nothing is picked by hand: a family is the
/// product of its steps' values, filtered only by what the steps need of each other.
/// </summary>
internal static class ProofCertificateCombinations
{
    #region Constants

    /// <summary>How a step that ran may fail to complete.</summary>
    public static readonly string[] FAILURES = [.. ProofResultWords.EXECUTIONS.Skip(1)];

    /// <summary>How a settled answer may rest on its copies.</summary>
    public static readonly string[] AGREEMENTS = [ProofRunWords.COPIES, ProofRunWords.ONE_COPY, ProofRunWords.DISPUTE];

    /// <summary>The bindings a run's results may have when something came back.</summary>
    public static readonly string[] BINDINGS = [ProofRunWords.BOUND, ProofRunWords.UNBOUND, ProofRunWords.MIXED];

    /// <summary>The axioms compare audits: the standard ones, or one beyond them.</summary>
    private static readonly List<string>[] AXIOM_SETS = [["Classical.choice", "Quot.sound", "propext"], ["Classical.choice", "Lean.ofReduceBool", "Quot.sound", "propext"]];

    #endregion

    #region Functions

    /// <summary>The forms and stages a job may ask for: the export form takes the full stage only.</summary>
    /// <returns>Each shape as form and stages.</returns>
    public static IEnumerable<(string Form, string Stages)> Shapes()
    {
        yield return (ProofRunWords.EXPORT, ProofRunWords.FULL);
        yield return (ProofRunWords.COMPILED, ProofRunWords.FULL);
        yield return (ProofRunWords.COMPILED, ProofRunWords.FAST);
        yield return (ProofRunWords.COMPILED, ProofRunWords.BOTH);
    }

    /// <summary>The profiles a run may start with: pinned, or made and settled on each kind of agreement.</summary>
    /// <returns>Null for the pinned profile, else the agreement of a made one.</returns>
    public static IEnumerable<string?> ProfileStarts()
    {
        yield return null;
        foreach (var agreement in AGREEMENTS)
            yield return agreement;
    }

    /// <summary>
    /// Every state of one shape and binding whose profile settled as given (pinned, or made on
    /// that agreement), and, with <paramref name="stops"/>, every state the profile itself stops.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="stages">The stages.</param>
    /// <param name="binding">The binding of the run's results.</param>
    /// <param name="profile">Null: the pinned profile; else the agreement the made profile settled on.</param>
    /// <param name="stops">Whether to add the states in which the made profile refused or did not complete.</param>
    /// <returns>The states.</returns>
    public static IEnumerable<ProofCertificateStateData> Family(string form, string stages, string binding, string? profile, bool stops)
    {
        var made = new Maker(binding);
        if (stops)
        {
            foreach (var step in made.Stops(ProofResultWords.PROFILE, ProofRunRefusals.PROFILE_UNAVAILABLE, standingRefusal: true))
                yield return State(form, stages, binding, false, step);
        }

        var start = profile is null ? null : made.Answer(ProofResultWords.PROFILE, ProofResultWords.ACCEPTED, profile);
        foreach (var state in AfterProfile(form, stages, binding, profile is null, start, made))
            yield return state;
    }

    /// <summary>The states of a run whose results never came back (binding <c>none</c>): every step that ran was unavailable.</summary>
    /// <param name="form">The form.</param>
    /// <param name="stages">The stages.</param>
    /// <returns>The states.</returns>
    public static IEnumerable<ProofCertificateStateData> NothingCameBack(string form, string stages)
    {
        var made = new Maker(ProofRunWords.NONE);
        yield return State(form, stages, ProofRunWords.NONE, false, made.Fail(ProofResultWords.PROFILE, ProofResultWords.UNAVAILABLE));

        var pinned = State(form, stages, ProofRunWords.NONE, true, null);
        pinned.ChallengeExport = made.Fail(ProofResultWords.CHALLENGE_EXPORT, ProofResultWords.UNAVAILABLE);
        yield return pinned;
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofCertificateStateData> AfterProfile(string form, string stages, string binding, bool pinned, ProofStepData? profile, Maker made)
    {
        ProofCertificateStateData Start(ProofStepData? challenge)
        {
            var state = State(form, stages, binding, pinned, profile);
            state.ChallengeExport = challenge;
            return state;
        }

        foreach (var stop in made.Stops(ProofResultWords.CHALLENGE_EXPORT, ProofRunRefusals.CHALLENGE_ERROR, standingRefusal: false))
            yield return Start(stop);

        foreach (var standing in ProofRunWords.DISPUTES_STANDING)
            yield return Start(made.RefuseStanding(ProofResultWords.CHALLENGE_EXPORT, ProofRunRefusals.CHALLENGE_MISMATCH, standing));

        foreach (var agreement in AGREEMENTS)
        {
            var challenge = made.Answer(ProofResultWords.CHALLENGE_EXPORT, ProofResultWords.ACCEPTED, agreement);
            if (form == ProofRunWords.EXPORT)
            {
                foreach (var state in AfterPreparations(stages, Start(challenge), made, false))
                    yield return state;

                continue;
            }

            foreach (var stop in made.Stops(ProofResultWords.EXPORT_COMPILED, ProofRunRefusals.LOAD_ERROR, standingRefusal: false, disputes: true))
            {
                var state = Start(challenge);
                state.ExportCompiled = stop;
                yield return state;
            }

            foreach (var exported in AGREEMENTS)
            {
                var state = Start(challenge);
                state.ExportCompiled = made.Answer(ProofResultWords.EXPORT_COMPILED, ProofResultWords.ACCEPTED, exported);
                foreach (var after in AfterPreparations(stages, state, made, true))
                    yield return after;
            }
        }
    }

    private static IEnumerable<ProofCertificateStateData> AfterPreparations(string stages, ProofCertificateStateData prepared, Maker made, bool compiled)
    {
        var fasts = compiled && stages != ProofRunWords.FULL ? made.Fasts() : [null];
        var fulls = stages != ProofRunWords.FAST ? made.Fulls() : [new FullPart(null, null, null, null)];

        // The compiled form's statement check: passed on the export's own agreement beside every value of
        // the stages; its refusal ends the run, nothing after it is sent; each other value (a pass on another
        // agreement, a failure, a dispute that stands) beside every fast value and the full stage's answers
        // of each kind on two copies, which is what the check can change.
        var passed = compiled ? made.Answer(ProofRunWords.STATEMENT_CHECK, ProofResultWords.ACCEPTED, prepared.ExportCompiled!.SettledBy, made.Standard) : null;
        foreach (var state in Stages(prepared, passed, fasts, fulls))
            yield return state;

        if (!compiled)
            yield break;

        foreach (var refusal in made.CheckRefusals())
        {
            var state = Prepared(prepared);
            state.StatementCheck = refusal;
            yield return state;
        }

        var probes = stages != ProofRunWords.FAST ? made.FullProbes() : fulls;
        foreach (var check in made.CheckOthers(prepared.ExportCompiled!.SettledBy))
        {
            foreach (var state in Stages(prepared, check, fasts, probes))
                yield return state;
        }
    }

    private static IEnumerable<ProofCertificateStateData> Stages(ProofCertificateStateData prepared, ProofStepData? check, IEnumerable<ProofStepData?> fasts, List<FullPart> fulls)
    {
        foreach (var fast in fasts)
        {
            foreach (var full in fulls)
            {
                var state = Prepared(prepared);
                state.StatementCheck = check;
                state.Fast = fast;
                state.Caps = full.Caps;
                state.Precheck = full.Precheck;
                state.Compare = full.Compare;
                state.Kernel = full.Kernel;
                yield return state;
            }
        }
    }

    /// <summary>A state with the preparations of another, the steps themselves shared.</summary>
    private static ProofCertificateStateData Prepared(ProofCertificateStateData prepared)
    {
        var state = State(prepared.Form, prepared.Stages, prepared.Binding, prepared.ProfilePinned, prepared.Profile);
        state.ChallengeExport = prepared.ChallengeExport;
        state.ExportCompiled = prepared.ExportCompiled;
        return state;
    }

    private static ProofCertificateStateData State(string form, string stages, string binding, bool pinned, ProofStepData? profile)
    {
        return new ProofCertificateStateData { Form = form, Stages = stages, Binding = binding, ProfilePinned = pinned, Profile = profile };
    }

    #endregion

    #region Types

    /// <summary>The full stage's steps of one state: the caps, the pre-check, compare and kernel.</summary>
    private sealed record FullPart(ProofStepData? Caps, ProofStepData? Precheck, ProofStepData? Compare, ProofStepData? Kernel);

    /// <summary>Makes the steps of one binding, each value once: the states share them.</summary>
    private sealed class Maker(string binding)
    {
        private List<ProofStepData?>? m_fasts;
        private List<FullPart>? m_fulls;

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
        public List<FullPart> FullProbes()
        {
            var caps = new ProofStepData { Step = ProofRunRefusals.CAPS, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED };
            var precheck = Answer(ProofRunRefusals.PRECHECK, ProofResultWords.ACCEPTED, ProofRunWords.COPIES);
            var compares = new[] { ProofResultWords.ACCEPTED, ProofResultWords.KERNEL_REJECTED, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.AXIOMS_REFUSED }
                .Select(outcome => Answer(ProofResultWords.COMPARE, outcome, ProofRunWords.COPIES, Standard))
                .Append(Fail(ProofResultWords.COMPARE, ProofResultWords.UNAVAILABLE))
                .ToList();
            var kernels = new[] { ProofResultWords.ACCEPTED, ProofResultWords.KERNEL_REJECTED }.Select(outcome => Answer(ProofResultWords.KERNEL, outcome, ProofRunWords.COPIES)).ToList();
            return [Fulls()[0], .. from compare in compares from kernel in kernels select new FullPart(caps, precheck, compare, kernel)];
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
        public List<FullPart> Fulls()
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

            var fulls = new List<FullPart> { new(over, null, null, null) };
            foreach (var agreement in AGREEMENTS)
            {
                var precheck = Answer(ProofRunRefusals.PRECHECK, ProofResultWords.ACCEPTED, agreement);
                fulls.AddRange(from compare in compares from kernel in kernels select new FullPart(caps, precheck, compare, kernel));

                foreach (var code in ProofRunRefusals.PRECHECK_CODES.Concat([ProofRunRefusals.EXPORT_SIZE_MISMATCH, ProofRunRefusals.EXPORT_DIGEST_MISMATCH]))
                    fulls.Add(new FullPart(caps, Refuse(ProofRunRefusals.PRECHECK, code, agreement), Refuse(ProofResultWords.COMPARE, code, agreement), Refuse(ProofResultWords.KERNEL, code, agreement)));
            }

            fulls.AddRange(from compare in Unanswered(ProofResultWords.COMPARE) from kernel in Unanswered(ProofResultWords.KERNEL) select new FullPart(caps, null, compare, kernel));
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

    #endregion
}
