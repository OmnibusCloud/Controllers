using System.Text.Json;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The rules <see cref="ProofDocumentsValidator.ReplayRun"/> holds a <c>replay</c>'s documents to:
/// the report states the certificate; two kernels are claimed only when nanoda settled acceptance
/// beside the comparator's; the alarms, the outcome and the messages agree with the stages and the
/// kernels; the provenance names the certificate's profile and versions; the commands a reader runs are
/// the lines derived from the recipe.
/// </summary>
internal static class ProofReplayRunRules
{
    #region Functions

    /// <summary>The report states the certificate: its outcomes, its stages, its copies, its pre-check and its messages.</summary>
    public static void Report(List<ProofViolationData> found, JsonElement certificate, JsonElement report)
    {
        foreach (var member in new[] { "outcome", "execution", "assurance" })
            Same(found, REPORT_COUNTS, $"report.replay.{member}", Text(report, "replay", member), Text(certificate, member), $"certificate.{member}");

        // A profile that did not settle is null in both.
        if (Text(report, "run", "profile") != Text(certificate, "versions", "profile", "id"))
            Add(found, REPORT_COUNTS, "report.run.profile is not certificate.versions.profile.id");

        if (Raw(report, "replay", "precheck") != (Raw(certificate, "inputs", "export", "precheck") ?? "null"))
            Add(found, REPORT_COUNTS, "report.replay.precheck is not certificate.inputs.export.precheck");

        if (!Texts(report, "messages").SequenceEqual(Texts(certificate, "messages"), StringComparer.Ordinal))
            Add(found, REPORT_COUNTS, "report.messages are not certificate.messages");

        foreach (var stage in new[] { "fast", "full" })
            Same(found, REPORT_COUNTS, $"report.replay.stages.{stage}.state", Text(report, "replay", "stages", stage, "state"), Text(certificate, "stages", stage, "state"),
                $"certificate.stages.{stage}.state");

        var listed = Items(report, "replay", "stages", "full", "verifications");
        var settled = Items(certificate, "stages", "full", "verifications");
        if (!listed.Select(item => Text(item, "verification")).SequenceEqual(settled.Select(item => Text(item, "verification"))))
        {
            Add(found, REPORT_COUNTS, "report.replay.stages.full.verifications are not the certificate's");
            return;
        }

        for (var index = 0; index < settled.Count; index++)
        {
            var completed = Items(listed[index], "copies").LongCount(copy => Text(copy, "execution") == ProofResultWords.COMPLETED);
            Same(found, REPORT_COUNTS, $"report.replay.stages.full.verifications[{index}]: the completed copies listed", completed,
                Number(settled[index], "copies_completed"), $"certificate.stages.full.verifications[{index}].copies_completed");
        }
    }

    /// <summary>A certificate claims two kernels only when the comparator and nanoda both settled acceptance.</summary>
    public static void Kernels(List<ProofViolationData> found, JsonElement certificate)
    {
        if (Text(certificate, "dimensions", "kernel_verification", "result") != ProofRunWords.TWO_KERNELS)
            return;

        var compare = Verification(certificate, ProofResultWords.COMPARE);
        var kernel = Verification(certificate, ProofResultWords.KERNEL);
        var nanoda = Items(certificate, "dimensions", "kernel_verification", "kernels")
            .FirstOrDefault(entry => Text(entry, "verification") == ProofResultWords.KERNEL);

        if (compare is null || Text(compare.Value, "outcome") != ProofResultWords.ACCEPTED)
            Add(found, TWO_KERNELS, "certificate claims two_kernels and compare did not settle accepted");

        if (kernel is null || Text(kernel.Value, "outcome") != ProofResultWords.ACCEPTED)
            Add(found, TWO_KERNELS, "certificate claims two_kernels and kernel did not settle accepted");

        if (nanoda.ValueKind != JsonValueKind.Object || Text(nanoda, "outcome") != ProofResultWords.ACCEPTED)
            Add(found, TWO_KERNELS, "certificate claims two_kernels and dimensions.kernel_verification.kernels has no accepted nanoda");
    }

    /// <summary>The alarms, the outcome and the messages follow from the stages and the kernels.</summary>
    public static void Stages(List<ProofViolationData> found, JsonElement certificate, JsonElement integrity)
    {
        var alarms = Texts(integrity, "alarms");
        var messages = Texts(certificate, "messages");
        var both = Text(certificate, "stages", "fast", "state") == ProofRunWords.RUN && Text(certificate, "stages", "full", "state") == ProofRunWords.RUN;
        var fast = Text(certificate, "stages", "fast", "outcome");
        var full = Text(certificate, "stages", "full", "outcome");
        var fastRejects = both && IsRejection(fast) && full == ProofResultWords.ACCEPTED;
        var fullRejects = both && fast == ProofResultWords.ACCEPTED && IsRejection(full);

        Agree(found, alarms.Contains(ProofRunWords.STAGES_DISAGREE), fastRejects || fullRejects, "integrity.alarms stages_disagree", "the stages settled opposite answers");
        Agree(found, messages.Contains(ProofSentences.STAGES_DISAGREE), fastRejects, "the certificate's sentence on a fast rejection", "the fast stage rejected what the full stage accepted");
        Agree(found, messages.Contains(ProofSentences.STAGES_DISAGREE_REJECTED), fullRejects, "the certificate's sentence on a fast acceptance", "the fast stage accepted what the full stage rejected");
        if (fastRejects && Text(certificate, "outcome") != ProofResultWords.UNDETERMINED)
            Add(found, ALARMS_STAGES, "the fast stage rejected what the full stage accepted and certificate.outcome is not undetermined");

        var compare = Verification(certificate, ProofResultWords.COMPARE) is { } c ? Text(c, "outcome") : null;
        var kernel = Verification(certificate, ProofResultWords.KERNEL) is { } k ? Text(k, "outcome") : null;
        var kernels = (compare == ProofResultWords.ACCEPTED && kernel == ProofResultWords.KERNEL_REJECTED)
                      || (compare == ProofResultWords.KERNEL_REJECTED && kernel == ProofResultWords.ACCEPTED);

        Agree(found, alarms.Contains(ProofRunWords.KERNELS_DISAGREE), kernels, "integrity.alarms kernels_disagree", "the kernels settled opposite answers");
        Agree(found, Flag(integrity, "replay", "kernels_disagree") == true, kernels, "integrity.replay.kernels_disagree", "the kernels settled opposite answers");
        Agree(found, messages.Contains(ProofSentences.KERNELS_DISAGREE), kernels, "the certificate's sentence on the kernels", "the kernels settled opposite answers");

        var leanAlone = compare == ProofResultWords.KERNEL_REJECTED && kernel == ProofResultWords.ACCEPTED;
        Agree(found, Text(certificate, "dimensions", "kernel_verification", "result") == ProofRunWords.DISAGREE, leanAlone,
            "certificate.dimensions.kernel_verification.result disagree", "Lean's kernel rejected what nanoda accepted");
    }

    /// <summary>The commands a reader runs are the lines derived from the recipe, one a step, in its order; none without a recipe.</summary>
    public static void Recipe(List<ProofViolationData> found, JsonElement certificate)
    {
        var commands = Texts(certificate, "recheck", "commands");
        var steps = Items(certificate, "recheck", "recipe");
        if (commands.Count != steps.Count)
        {
            Add(found, RECIPE_COMMANDS, $"certificate.recheck.commands has {commands.Count} lines where its recipe has {steps.Count} steps");
            return;
        }

        for (var index = 0; index < steps.Count; index++)
        {
            var line = ProofCertificateCommand.TryLine(ProofCertificateRecipeJson.Read(steps[index]));
            if (line is null)
                Add(found, RECIPE_COMMANDS, $"certificate.recheck.recipe[{index}] names a platform or a variable no line can be derived with");
            else if (!string.Equals(line, commands[index], StringComparison.Ordinal))
                Add(found, RECIPE_COMMANDS, $"certificate.recheck.commands[{index}] is not the line derived from recipe[{index}]");
        }
    }

    /// <summary>The provenance names the certificate's profile and versions.</summary>
    public static void Provenance(List<ProofViolationData> found, JsonElement certificate, JsonElement provenance)
    {
        Same(found, PROVENANCE, "provenance.controller", Text(provenance, "controller"), Text(certificate, "versions", "controller"), "certificate.versions.controller");
        Same(found, PROVENANCE, "provenance.model", Text(provenance, "model"), Text(certificate, "versions", "model"), "certificate.versions.model");

        var settled = At(certificate, "versions", "profile") is { ValueKind: JsonValueKind.Object };
        var stated = At(provenance, "profile") is { ValueKind: JsonValueKind.Object };
        if (settled != stated)
        {
            Add(found, PROVENANCE, $"provenance.profile is {(stated ? "a profile" : "null")} where certificate.versions.profile is {(settled ? "a profile" : "null")}");
            return;
        }

        if (!settled)
            return;

        Same(found, PROVENANCE, "provenance.profile.id", Text(provenance, "profile", "id"), Text(certificate, "versions", "profile", "id"), "certificate.versions.profile.id");
        Same(found, PROVENANCE, "provenance.profile.manifest_sha256", Text(provenance, "profile", "manifest_sha256"), Text(certificate, "versions", "profile", "manifest_sha256"),
            "certificate.versions.profile.manifest_sha256");
        Same(found, PROVENANCE, "provenance.profile.machines_agreed", Number(provenance, "profile", "machines_agreed"), Number(certificate, "versions", "profile", "machines_agreed"),
            "certificate.versions.profile.machines_agreed");
    }

    #endregion

    #region Tools

    private static JsonElement? Verification(JsonElement certificate, string word)
    {
        foreach (var verification in Items(certificate, "stages", "full", "verifications"))
        {
            if (Text(verification, "verification") == word)
                return verification;
        }

        return null;
    }

    private static bool IsRejection(string? outcome)
    {
        return outcome is ProofResultWords.KERNEL_REJECTED or ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED;
    }

    private static void Agree(List<ProofViolationData> found, bool stated, bool holds, string what, string why)
    {
        if (stated != holds)
            Add(found, ALARMS_STAGES, holds ? $"{what} is missing: {why}" : $"{what} stands where not: {why}");
    }

    #endregion
}
