using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The equality key of each verification of a <c>replay</c>, made explicit: what two copies must answer alike to
/// agree. Times, memory, the sandbox and the platform are never part of one.
/// <list type="bullet">
/// <item><b>profile</b>: the environment manifest's SHA-256 and the document's, the files and bytes Lean reads, the
/// packed files and their bytes.</item>
/// <item><b>challenge_export</b>: whether the challenge elaborated (<c>challenge_error</c> otherwise), the export's
/// SHA-256 and size, its pre-check's verdict and counts.</item>
/// <item><b>export_compiled</b>: the refusal or acceptance, the export's SHA-256 and size and the challenge's export it
/// was checked against, the pre-check's verdict and counts.</item>
/// <item><b>statement_check</b>, settled from the same copies: the check's outcome and normalised message, the export
/// it checked, and the comparator's <c>usedAxioms</c>.</item>
/// <item><b>fast</b>, one a batch: the batch's outcome and refusal, and every module's outcome and refusal.</item>
/// <item><b>compare</b> and <b>kernel</b>: the outcome and the refusal, the input digests (the export's and the
/// challenge's export's), the pre-check's verdict and counts, and the axioms the pre-check found used.</item>
/// </list>
/// A copy the node did not work on, or whose program did not end by itself, has no key: it is no answer.
/// </summary>
internal static class ProofReplayKeys
{
    #region Functions

    /// <summary>Reads a copy as an answer of a verification, or as no answer.</summary>
    /// <param name="copy">The copy.</param>
    /// <param name="verification">The verification it answers: its step's, or <c>statement_check</c> for a copy of the compiled form's export.</param>
    /// <returns>The reading.</returns>
    public static ProofReplayView View(ProofReplayCopyData copy, string verification)
    {
        ArgumentNullException.ThrowIfNull(copy);

        return verification switch
        {
            ProofResultWords.PROFILE => Profile(copy, copy.Profile!),
            ProofResultWords.CHALLENGE_EXPORT => Challenge(copy, copy.Challenge!),
            ProofResultWords.EXPORT_COMPILED => Export(copy, copy.Export!),
            ProofRunWords.STATEMENT_CHECK => Check(copy, copy.Export!),
            ProofResultWords.FAST => Fast(copy, copy.Modules!),
            _ => Verification(copy, copy.Verification!)
        };
    }

    /// <summary>A pre-check's verdict and counts as one text; empty for none.</summary>
    /// <param name="precheck">The pre-check.</param>
    /// <returns>The text.</returns>
    public static string Precheck(ProofExportCheckData? precheck)
    {
        if (precheck is null)
            return "";

        return string.Join(' ', precheck.Verdict, Number(precheck.Line), precheck.Sha256, Number(precheck.Bytes), Number(precheck.Lines), Number(precheck.Names), Number(precheck.Levels),
            Number(precheck.Expressions), Number(precheck.Constants), Number(precheck.Theorems), Number(precheck.LongestLine), Number(precheck.LargestLiteralDigits),
            Number(precheck.DeepestTerm), precheck.DuplicatesChecked ? "checked" : "unchecked", precheck.DuplicatesSkippedReason ?? "");
    }

    /// <summary>An export of a step as one text: its SHA-256 and size after decompression; empty for none.</summary>
    /// <param name="sha256">The SHA-256.</param>
    /// <param name="bytes">The size.</param>
    /// <returns>The text.</returns>
    public static string Export(string? sha256, long bytes)
    {
        return string.IsNullOrEmpty(sha256) ? "" : $"{sha256}:{Number(bytes)}";
    }

    #endregion

    #region Tools

    private static ProofReplayView Profile(ProofReplayCopyData copy, ProofProfileMadeData made)
    {
        if (made.FaultCode.Length > 0)
            return Fault(copy, made.FaultCode, made.FaultMessage);

        if (made.Profile is not { } profile)
            return new ProofReplayView(copy, null, ProofResultWords.CRASHED, "the node made no profile's document", "");

        return new ProofReplayView(copy, new ProofReplayKey(
            $"environment {Number(made.EnvironmentFiles)} {Number(made.EnvironmentBytes)} packed {Number(made.LtarFiles)} {Number(made.LtarBytes)}", "",
            $"{profile.ManifestSha256} {profile.Sha256}:{Number(profile.Bytes)} {profile.Id}", ""), "", "", "");
    }

    private static ProofReplayView Challenge(ProofReplayCopyData copy, ProofChallengeExportData exported)
    {
        if (exported.FaultCode.Length > 0)
            return Fault(copy, exported.FaultCode, exported.FaultMessage);

        var completed = exported.Execution == ProofResultWords.COMPLETED
                        && (exported.Refusal == ProofResultWords.CHALLENGE_ERROR || (exported.Export is not null && exported.Precheck is { IsAccepted: true }));
        if (!completed)
            return Failed(copy, exported.Execution, exported.Message);

        return new ProofReplayView(copy, new ProofReplayKey(Word(exported.Refusal), Precheck(exported.Precheck), Export(exported.Export?.Sha256, exported.Export?.Bytes ?? 0), ""), "", "", "");
    }

    private static ProofReplayView Export(ProofReplayCopyData copy, ProofCompiledExportData exported)
    {
        if (exported.FaultCode.Length > 0)
            return Fault(copy, exported.FaultCode, exported.FaultMessage);

        // The export's part completed when the files were refused or the export and its pre-check were made; the
        // statement check after it is a step of its own.
        var refused = exported.Refusal.Length > 0 && exported.Execution == ProofResultWords.COMPLETED;
        if (!refused && !(exported.Precheck is { IsAccepted: true } && exported.Export is not null))
            return Failed(copy, exported.Execution, exported.Message);

        return new ProofReplayView(copy, new ProofReplayKey(Word(exported.Refusal), Precheck(exported.Precheck),
            $"{Export(exported.Export?.Sha256, exported.Export?.Bytes ?? 0)} {exported.ChallengeSha256}", ""), "", "", "");
    }

    private static ProofReplayView Check(ProofReplayCopyData copy, ProofCompiledExportData exported)
    {
        if (exported.FaultCode.Length > 0)
            return Fault(copy, exported.FaultCode, exported.FaultMessage);

        var completed = exported.CheckExecution == ProofResultWords.COMPLETED && exported.CheckOutcome is ProofRunWords.PASSED or ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED;
        if (!completed)
            return exported.CheckExecution is null ? Fault(copy, "", "") : Failed(copy, exported.CheckExecution, exported.CheckMessage ?? "");

        // The export it checked is the export's own key: a copy whose export differs lied there once, not twice.
        return new ProofReplayView(copy, new ProofReplayKey($"{exported.CheckOutcome} {exported.CheckMessage ?? ""}", "", "",
            string.Join(' ', ProofAxioms.Canonical(exported.AxiomsUsed ?? []))), "", "", "");
    }

    private static ProofReplayView Fast(ProofReplayCopyData copy, ProofReplayModulesData replayed)
    {
        if (replayed.FaultCode.Length > 0)
            return Fault(copy, replayed.FaultCode, replayed.FaultMessage);

        if (replayed.Execution != ProofResultWords.COMPLETED)
            return Failed(copy, replayed.Execution, replayed.Message);

        var rows = new StringBuilder();
        foreach (var row in copy.Rows)
            rows.Append(CultureInfo.InvariantCulture, $"{row.Index}:{row.Outcome}:{row.Refusal};");

        return new ProofReplayView(copy, new ProofReplayKey($"{replayed.Outcome} {Word(replayed.Refusal)} {Number(replayed.Modules)} {rows}", "", "", ""), "", "", "");
    }

    private static ProofReplayView Verification(ProofReplayCopyData copy, ProofVerificationResultData result)
    {
        if (result.FaultCode.Length > 0)
            return Fault(copy, result.FaultCode, result.FaultMessage);

        if (result.Execution != ProofResultWords.COMPLETED)
            return Failed(copy, result.Execution, result.Ending?.Message ?? "");

        return new ProofReplayView(copy, new ProofReplayKey($"{result.Outcome} {Word(result.Refusal)}", Precheck(result.Precheck), $"{result.ExportSha256} {result.ChallengeExportSha256}",
            string.Join(' ', ProofAxioms.Canonical(result.Precheck?.AxiomsUsed ?? []))), "", "", "");
    }

    private static ProofReplayView Fault(ProofReplayCopyData copy, string code, string message)
    {
        return new ProofReplayView(copy, null, "", message, code);
    }

    private static ProofReplayView Failed(ProofReplayCopyData copy, string? execution, string message)
    {
        // An ending the controller does not know is a crash, never an answer.
        var known = ProofResultWords.EXECUTIONS.Contains(execution ?? "", StringComparer.Ordinal) && execution != ProofResultWords.COMPLETED;
        return new ProofReplayView(copy, null, known ? execution! : ProofResultWords.CRASHED, message, "");
    }

    private static string Word(string refusal)
    {
        return refusal.Length == 0 ? ProofResultWords.ACCEPTED : refusal;
    }

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    #endregion
}
