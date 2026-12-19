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
    public static readonly List<string>[] AXIOM_SETS = [["Classical.choice", "Quot.sound", "propext"], ["Classical.choice", "Lean.ofReduceBool", "Quot.sound", "propext"]];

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
        var made = new ProofCertificateMaker(binding);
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
        var made = new ProofCertificateMaker(ProofRunWords.NONE);
        yield return State(form, stages, ProofRunWords.NONE, false, made.Fail(ProofResultWords.PROFILE, ProofResultWords.UNAVAILABLE));

        var pinned = State(form, stages, ProofRunWords.NONE, true, null);
        pinned.ChallengeExport = made.Fail(ProofResultWords.CHALLENGE_EXPORT, ProofResultWords.UNAVAILABLE);
        yield return pinned;
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofCertificateStateData> AfterProfile(string form, string stages, string binding, bool pinned, ProofStepData? profile, ProofCertificateMaker made)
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

    private static IEnumerable<ProofCertificateStateData> AfterPreparations(string stages, ProofCertificateStateData prepared, ProofCertificateMaker made, bool compiled)
    {
        var fasts = compiled && stages != ProofRunWords.FULL ? made.Fasts() : [null];
        var fulls = stages != ProofRunWords.FAST ? made.Fulls() : [new ProofCertificateFullPart(null, null, null, null)];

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

    private static IEnumerable<ProofCertificateStateData> Stages(ProofCertificateStateData prepared, ProofStepData? check, IEnumerable<ProofStepData?> fasts, List<ProofCertificateFullPart> fulls)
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
}
