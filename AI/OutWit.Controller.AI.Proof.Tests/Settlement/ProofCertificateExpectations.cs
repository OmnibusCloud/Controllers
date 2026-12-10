using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What a certificate's settled state must come to, written as data from the documents' contract
/// and not from the settlement's code: each step is read as a class (<c>-</c> not run,
/// <c>ok</c>, <c>rej</c>, <c>ref</c>, <c>fail</c>, <c>disp</c>), the first rule of
/// <see cref="RULES"/> whose classes match decides the outcome and the steps the assurance rests
/// on, and the alarms, the execution and the dimensions have their own tables.
/// </summary>
internal static class ProofCertificateExpectations
{
    #region Constants

    private const string U = "undetermined";

    /// <summary>
    /// The outcome, first rule to last. A class pattern is a word, words joined by <c>|</c>, or a
    /// word after <c>!</c> for any other; null is any. <c>Prep</c> is the class of the first
    /// preparation that did not settle <c>ok</c> (the profile unless pinned, the challenge's
    /// export, the compiled form's export), <c>ok</c> when all did. An outcome <c>=step</c> is that
    /// step's outcome. The deciding steps name those whose copies decide the assurance.
    /// </summary>
    private static readonly Rule[] RULES =
    [
        new("a preparation did not complete", Prep: "fail|-", Deciding: "prep"),
        new("a preparation refused", Prep: "ref", Refusal: "prep", Deciding: "prep"),
        new("a preparation's dispute stands", Prep: "disp", Disputed: true),
        new("the statement check refused", Check: "rej", Outcome: "=statement_check", Deciding: "prep statement_check"),
        new("the fast stage refused the files", Fast: "ref", Refusal: "fast", Deciding: "prep fast"),
        new("a cap passed the ceiling", Caps: "ref", Refusal: "caps", Deciding: "prep caps"),
        new("the pre-check refused the export", Precheck: "ref", Refusal: "precheck", Deciding: "prep precheck"),
        new("compare rejected", Compare: "rej", LeanAlone: false, Outcome: "=compare", Deciding: "prep precheck compare"),
        new("a verification's dispute stands", AnyDisputed: true, Disputed: true),
        new("Lean's kernel rejected what nanoda accepted", Compare: "rej", Kernel: "ok", Deciding: "prep precheck compare kernel"),
        new("kernel rejected what compare accepted", Compare: "ok", Kernel: "rej", Outcome: "=kernel", Deciding: "prep precheck compare kernel"),
        new("the fast stage alone accepted, the statement check passed", Stages: "fast", Fast: "ok", Check: "ok", Outcome: "accepted", Reasons: "fast_only", Deciding: "all"),
        new("the fast stage alone accepted without the statement check's pass", Stages: "fast", Fast: "ok", Deciding: "all"),
        new("the fast stage alone rejected", Stages: "fast", Fast: "rej", Outcome: "=fast", Reasons: "fast_only", Deciding: "all"),
        new("the fast stage alone did not answer", Stages: "fast", Deciding: "all"),
        new("compare did not accept", Compare: "!ok", Deciding: "all"),
        new("the fast stage rejected what the full stage accepted", Stages: "both", Fast: "rej", Deciding: "all"),
        new("the fast stage did not complete beside the full stage", Stages: "both", Fast: "fail|-", Outcome: "accepted", Reasons: "fast_incomplete", OneKernel: true, Deciding: "all"),
        new("accepted", Outcome: "accepted", OneKernel: true, Deciding: "all")
    ];

    /// <summary>The reasons of a partial assurance, in their list's order.</summary>
    private static readonly string[] REASONS = ["one_kernel", "copies_short", "unbound", "fast_only", "fast_incomplete"];

    /// <summary>The steps whose execution a certificate states, in the pipeline's order.</summary>
    private static readonly string[] PIPELINE = ["profile", "challenge_export", "export_compiled", "statement_check", "fast", "compare", "kernel"];

    /// <summary>The alarms, in their list's order, each with when it is raised.</summary>
    private static readonly (string Alarm, Func<View, bool> When)[] ALARMS =
    [
        ("disputed", view => new[] { view.ExportCompiled, view.Check, view.Fast, view.Compare, view.Kernel }.Any(step => Class(step) == "disp")),
        ("kernels_disagree", view => (Class(view.Compare) == "ok" && Class(view.Kernel) == "rej") || (Class(view.Compare) == "rej" && view.Compare!.Outcome == "kernel_rejected" && Class(view.Kernel) == "ok")),
        ("stages_disagree", view => view.State.Stages == "both"
                                    && ((Class(view.Fast) == "rej" && FullOutcome(view) == "accepted")
                                        || (Class(view.Fast) == "ok" && FullOutcome(view) is "kernel_rejected" or "statement_mismatch" or "axioms_refused"))),
        ("profile_disagree", view => Differed(view.Profile) || (Class(view.Profile) == "ref" && view.Profile!.Dispute is "no_majority" or "too_few_copies" or "surplus_copies")),
        ("challenge_export_disagree", view => Differed(view.ChallengeExport) || (Class(view.ChallengeExport) == "ref" && view.ChallengeExport!.Refusal == "challenge_mismatch")),
        ("cap_on_passed_export", view => Class(view.Precheck) == "ok" && new[] { view.Compare, view.Kernel }.Any(step => step?.Execution is "timeout" or "memory_cap" or "crashed")),
        ("machines_below_two", view => view.Ran.Any(step => step.Step != "caps" && Class(step) is "ok" or "rej" or "ref" && step.MachinesAgreed < 2)),
        ("not_bound", view => view.State.Binding != "bound"),
        ("statement_checks_disagree", view => view.AnyCheck is { } check
                                             && ((check.Dispute.Length > 0 && !Differed(view.ExportCompiled))
                                                 || (Class(check) == "ok" && Class(view.Compare) == "rej" && view.Compare!.Outcome is "statement_mismatch" or "axioms_refused")))
    ];

    #endregion

    #region Functions

    /// <summary>What a state must come to.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The expected settlement, and the name of the rule that decided it.</returns>
    public static (ProofCertificateSettlementData Expected, string Rule) Of(ProofCertificateStateData state)
    {
        var view = new View(state);
        var rule = RULES.First(rule => rule.Matches(view));
        var outcome = rule.Outcome.StartsWith('=') ? view.Step(rule.Outcome[1..])!.Outcome : rule.Outcome;

        var reasons = new HashSet<string>(rule.Reasons.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (rule.OneKernel && Class(view.Kernel) != "ok")
            reasons.Add("one_kernel");

        if (view.Deciding(rule.Deciding).Any(step => step.Step != "caps" && Class(step) is "ok" or "rej" or "ref" && step.SettledBy == "one_copy"))
            reasons.Add("copies_short");

        if (state.Binding != "bound")
            reasons.Add("unbound");

        var refused = rule.Refusal.Length == 0 ? null : rule.Refusal == "prep" ? view.FirstUnsettledPreparation : view.Step(rule.Refusal);
        var expected = new ProofCertificateSettlementData
        {
            Outcome = outcome,
            Execution = PIPELINE.Select(view.Step).FirstOrDefault(step => Class(step) == "fail")?.Execution ?? "completed",
            Assurance = rule.Disputed ? "disputed" : reasons.Count == 0 ? "complete" : "partial",
            AssuranceReasons = rule.Disputed ? [] : [.. REASONS.Where(reasons.Contains)],
            RefusalCode = refused?.Refusal ?? "",
            RefusalWhere = refused is null ? "" : Where(refused),
            Alarms = [.. ALARMS.Where(alarm => alarm.When(view)).Select(alarm => alarm.Alarm)],
            FullState = view.FullRequired && (view.Compare is not null || view.Kernel is not null) ? "run" : "not_run",
            FastState = view.Fast is not null ? "run" : "not_run",
            StatementIntegrity = Statement(view),
            AxiomIntegrity = Axioms(view),
            KernelVerification = Kernels(view),
            KernelScope = view.FullRequired ? "closure" : "project",
            ExecutionIntegrity = ExecutionIntegrity(view),
            Binding = state.Binding,
            Disputes = view.Ran.Count(step => step.Step != "caps" && step.Dispute.Length > 0)
        };

        expected.CheckedBy = expected.StatementIntegrity == "not_checked" ? null : view.CheckDecides ? "statement_check" : "compare";
        expected.FullOutcome = expected.FullState == "run" ? FullOutcome(view) : null;
        expected.FastOutcome = expected.FastState == "run" ? FastOutcome(view) : null;
        return (expected, rule.Name);
    }

    /// <summary>A step's class.</summary>
    /// <param name="step">The step; null when it did not run.</param>
    /// <returns><c>-</c>, <c>fail</c>, <c>ref</c>, <c>disp</c>, <c>ok</c> or <c>rej</c>.</returns>
    public static string Class(ProofStepData? step)
    {
        if (step is null)
            return "-";

        if (step.Execution != "completed")
            return "fail";

        if (step.Refusal.Length > 0)
            return "ref";

        if (step.Dispute is "no_majority" or "too_few_copies" or "surplus_copies")
            return "disp";

        return step.Outcome == "accepted" ? "ok" : "rej";
    }

    #endregion

    #region Tools

    /// <summary>Whether the step's copies differed: three more machines settled it, or found no majority.</summary>
    private static bool Differed(ProofStepData? step)
    {
        return step?.Dispute is "resolved" or "no_majority";
    }

    private static string Where(ProofStepData step)
    {
        return step.Refusal switch
        {
            "cap_over_ceiling" => "caps",
            "profile_unavailable" => "profile",
            "challenge_error" or "challenge_mismatch" => "challenge",
            "compiled_invalid" or "load_error" => "files",
            _ => "precheck"
        };
    }

    private static string FastOutcome(View view)
    {
        return Class(view.Fast) switch
        {
            "ok" when !view.FullRequired && Class(view.AnyCheck) != "ok" => U,
            "ok" or "rej" => view.Fast!.Outcome,
            _ => U
        };
    }

    private static string FullOutcome(View view)
    {
        return (Class(view.Compare), Class(view.Kernel)) switch
        {
            ("rej", "ok") when view.Compare!.Outcome == "kernel_rejected" => U,
            ("rej", _) => view.Compare!.Outcome,
            ("disp", _) or (_, "disp") => U,
            ("ok", "rej") => "kernel_rejected",
            ("ok", _) => "accepted",
            _ => U
        };
    }

    private static string Statement(View view)
    {
        if (view.CheckDecides)
            return view.AnyCheck!.Outcome == "statement_mismatch" ? "mismatch" : "matched";

        if (!view.FullRequired)
            return "not_checked";

        return Class(view.Compare) switch
        {
            "ok" => "matched",
            "rej" => view.Compare!.Outcome == "statement_mismatch" ? "mismatch" : "matched",
            _ => "not_checked"
        };
    }

    private static string Axioms(View view)
    {
        var deciding = view.CheckDecides ? view.AnyCheck : view.Compare;
        if (Class(deciding) is not ("ok" or "rej"))
            return "not_checked";

        var standard = deciding!.Axioms.All(axiom => axiom is "propext" or "Classical.choice" or "Quot.sound");
        return deciding.Outcome switch
        {
            "axioms_refused" => "refused",
            "statement_mismatch" => "not_checked",
            _ => standard ? "standard" : "extended"
        };
    }

    private static string Kernels(View view)
    {
        if (Class(view.AnyCheck) == "rej")
            return "not_checked";

        if (!view.FullRequired)
            return Class(view.Fast) switch { "rej" => "rejected", "ok" => "one_kernel", _ => "not_checked" };

        // Lean's kernel rejecting what nanoda accepted: the kernels disagree, which is no rejection.
        var compareRejects = Class(view.Compare) == "rej" && view.Compare!.Outcome == "kernel_rejected";
        if (compareRejects && Class(view.Kernel) == "ok")
            return "disagree";

        return (compareRejects || Class(view.Kernel) == "rej", Class(view.Compare), Class(view.Kernel)) switch
        {
            (true, _, _) => "rejected",
            (_, "ok", "ok") => "two_kernels",
            (_, "ok", _) => "one_kernel",
            _ => "not_checked"
        };
    }

    private static string ExecutionIntegrity(View view)
    {
        var verifications = view.Ran.Where(step => step.Step != "caps").ToList();
        if (verifications.Any(step => step.Dispute is "no_majority" or "too_few_copies" or "surplus_copies"))
            return "disputed";

        var settled = verifications.Where(step => Class(step) is "ok" or "rej" or "ref").ToList();
        if (settled.Count == 0)
            return "none";

        return view.State.Binding == "bound" && settled.All(step => step.SettledBy is "copies" or "dispute" && step.MachinesAgreed >= 2) ? "two_machines" : "one_machine";
    }

    #endregion

    #region Types

    /// <summary>One rule of the outcome.</summary>
    private sealed record Rule(
        string Name,
        string? Prep = null,
        string? Fast = null,
        string? Caps = null,
        string? Precheck = null,
        string? Compare = null,
        string? Kernel = null,
        string? Stages = null,
        string? Check = null,
        bool? LeanAlone = null,
        bool AnyDisputed = false,
        string Outcome = U,
        string Refusal = "",
        bool Disputed = false,
        string Reasons = "",
        bool OneKernel = false,
        string Deciding = "")
    {
        public bool Matches(View view)
        {
            return Is(Prep, view.PrepClass)
                   && Is(Fast, Class(view.Fast))
                   && Is(Caps, Class(view.Caps))
                   && Is(Precheck, Class(view.Precheck))
                   && Is(Compare, Class(view.Compare))
                   && Is(Kernel, Class(view.Kernel))
                   && (Stages is null || Stages == view.State.Stages)
                   && Is(Check, Class(view.AnyCheck))
                   && (LeanAlone is null || LeanAlone == (Class(view.Compare) == "rej" && view.Compare!.Outcome == "kernel_rejected" && Class(view.Kernel) == "ok"))
                   && (!AnyDisputed || new[] { view.Fast, view.Compare, view.Kernel, view.FullRequired ? null : view.Check }.Any(step => Class(step) == "disp"));
        }

        private static bool Is(string? pattern, string value)
        {
            if (pattern is null)
                return true;

            return pattern.StartsWith('!') ? value != pattern[1..] : pattern.Split('|').Contains(value);
        }
    }

    /// <summary>A state as the rules read it: the steps the job requires, null when not required or not run.</summary>
    private sealed class View
    {
        public View(ProofCertificateStateData state)
        {
            State = state;
            FullRequired = state.Stages != "fast";
            var compiled = state.Form == "compiled";
            Profile = state.ProfilePinned ? null : state.Profile;
            ChallengeExport = state.ChallengeExport;
            ExportCompiled = compiled ? state.ExportCompiled : null;
            Fast = compiled && state.Stages is "fast" or "both" ? state.Fast : null;
            Caps = FullRequired ? state.Caps : null;
            Precheck = FullRequired ? state.Precheck : null;
            Compare = FullRequired ? state.Compare : null;
            Kernel = FullRequired ? state.Kernel : null;
            AnyCheck = compiled ? state.StatementCheck : null;
            CheckDecides = Class(AnyCheck) == "rej" || (!FullRequired && Class(AnyCheck) == "ok");
            Check = Class(AnyCheck) == "rej" || !FullRequired ? AnyCheck : null;

            var preparations = new List<ProofStepData?>();
            if (!state.ProfilePinned)
                preparations.Add(Profile);

            preparations.Add(ChallengeExport);
            if (compiled)
                preparations.Add(ExportCompiled);

            FirstUnsettledPreparation = preparations.FirstOrDefault(step => Class(step) != "ok");
            PrepClass = preparations.Select(Class).FirstOrDefault(value => value != "ok") ?? "ok";
            Preparations = [.. preparations.OfType<ProofStepData>()];
            Ran = [.. new[] { Profile, ChallengeExport, ExportCompiled, Check, Fast, Caps, Precheck, Compare, Kernel }.OfType<ProofStepData>()];
        }

        public ProofCertificateStateData State { get; }
        public bool FullRequired { get; }
        public ProofStepData? Profile { get; }
        public ProofStepData? ChallengeExport { get; }
        public ProofStepData? ExportCompiled { get; }
        public ProofStepData? Fast { get; }
        public ProofStepData? Caps { get; }
        public ProofStepData? Precheck { get; }
        public ProofStepData? Compare { get; }
        public ProofStepData? Kernel { get; }

        /// <summary>The compiled form's statement check, whether the job requires it or not.</summary>
        public ProofStepData? AnyCheck { get; }

        /// <summary>The statement check when the job requires it: its refusal, or a fast-only run.</summary>
        public ProofStepData? Check { get; }

        /// <summary>Whether the check, not compare, says the statement and the axioms.</summary>
        public bool CheckDecides { get; }

        public ProofStepData? FirstUnsettledPreparation { get; }
        public string PrepClass { get; }
        public List<ProofStepData> Preparations { get; }
        public List<ProofStepData> Ran { get; }

        public ProofStepData? Step(string name)
        {
            return name switch
            {
                "profile" => Profile,
                "challenge_export" => ChallengeExport,
                "export_compiled" => ExportCompiled,
                "statement_check" => Check,
                "fast" => Fast,
                "caps" => Caps,
                "precheck" => Precheck,
                "compare" => Compare,
                "kernel" => Kernel,
                _ => throw new ArgumentException(name)
            };
        }

        public IEnumerable<ProofStepData> Deciding(string names)
        {
            foreach (var name in names.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var steps = name switch
                {
                    "all" => Ran,
                    "prep" => Preparations,
                    _ => Step(name) is { } step ? [step] : new List<ProofStepData>()
                };

                foreach (var step in steps)
                    yield return step;
            }
        }
    }

    #endregion
}
