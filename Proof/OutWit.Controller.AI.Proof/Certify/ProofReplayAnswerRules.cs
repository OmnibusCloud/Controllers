using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The form of an answer of a <c>replay</c>, held before anything of it is read. An answer travels inline and is what a
/// node sent: a list or a text its type never leaves out can be missing in it, a word can be one nobody knows, a number
/// none a document can say. An honest node sends none of that, and one that does must not end the run of everybody: the
/// answer is refused as unreadable, and its package is asked of other machines.
/// </summary>
internal static class ProofReplayAnswerRules
{
    #region Constants

    /// <summary>The longest word of a refusal or of a step: the controller's own are a third of it.</summary>
    private const int MAX_WORD = 64;

    /// <summary>The longest sentence of a pre-check: it may quote the export it refuses, and is kept in no document as it is.</summary>
    private const int MAX_REASON = 64 << 10;

    #endregion

    #region Functions

    /// <summary>Whether a result is of the form every node gives it.</summary>
    /// <param name="result">The result.</param>
    /// <returns>True when every text and list of it is there, every word is known or short, and every number is one.</returns>
    public static bool IsWellFormed(object result)
    {
        return result switch
        {
            ProofProfileMadeData made => IsHead(made.Ticket, made.FaultCode, made.FaultMessage) && IsSeconds(made.Seconds) && made.LtarFiles >= 0 && made.LtarBytes >= 0 && made.EnvironmentFiles >= 0
                                         && made.EnvironmentBytes >= 0 && made.Steps is not null && (made.Profile is null || IsProfile(made.Profile)),
            ProofChallengeExportData exported => IsHead(exported.Ticket, exported.FaultCode, exported.FaultMessage) && IsExecution(exported.Execution, exported.FaultCode) && IsWord(exported.Refusal)
                                                 && IsMessage(exported.Message) && IsExport(exported.Export) && IsPrecheck(exported.Precheck) && IsCost(exported.Seconds, exported.PeakBytes, exported.Sandbox),
            ProofCompiledExportData exported => IsHead(exported.Ticket, exported.FaultCode, exported.FaultMessage) && IsExecution(exported.Execution, exported.FaultCode) && IsWord(exported.Refusal)
                                                && IsMessage(exported.Message) && IsExport(exported.Export) && IsPrecheck(exported.Precheck) && IsCheck(exported) && AreSteps(exported.Steps)
                                                && IsCost(exported.Seconds, exported.PeakBytes, exported.Sandbox),
            ProofReplayModulesData replayed => IsHead(replayed.Ticket, replayed.FaultCode, replayed.FaultMessage) && IsExecution(replayed.Execution, replayed.FaultCode) && IsOutcome(replayed.Outcome)
                                               && IsWord(replayed.Refusal) && IsMessage(replayed.Message) && IsDigest(replayed.RowsSha256) && AreSteps(replayed.Steps)
                                               && replayed is { Modules: >= 0, Accepted: >= 0, Rejected: >= 0, LoadErrors: >= 0, NotCompleted: >= 0 } && IsCost(replayed.Seconds, replayed.PeakBytes, replayed.Sandbox),
            ProofVerificationResultData verified => IsHead(verified.Ticket, verified.FaultCode, verified.FaultMessage) && IsExecution(verified.Execution, verified.FaultCode) && IsWord(verified.Verification)
                                                    && IsOutcome(verified.Outcome) && IsWord(verified.Refusal) && IsPrecheck(verified.Precheck) && (verified.Ending is null || IsMessage(verified.Ending.Message))
                                                    && IsDigest(verified.ExportSha256 ?? "") && IsDigest(verified.ChallengeExportSha256 ?? "") && verified.Theorems is not null
                                                    && IsCost(verified.Seconds, verified.PeakBytes, verified.Sandbox),
            _ => false
        };
    }

    /// <summary>Whether the row of a module is of the form every node gives it.</summary>
    /// <param name="row">The row.</param>
    /// <returns>True when its texts are there and its words are known.</returns>
    public static bool IsWellFormed(ProofModuleRowData? row)
    {
        return row is { Module: not null } && IsExecution(row.Execution, "") && IsOutcome(row.Outcome) && IsWord(row.Refusal) && IsMessage(row.Message) && IsCost(row.Seconds, row.PeakBytes, "");
    }

    #endregion

    #region Tools

    private static bool IsHead(string? ticket, string? code, string? message)
    {
        return ticket is not null && code is not null && (code.Length == 0 || ProofResultWords.NODE_FAULTS.Contains(code, StringComparer.Ordinal)) && IsMessage(message);
    }

    /// <summary>An execution the documents know; a copy the node did not work on has none.</summary>
    private static bool IsExecution(string? execution, string code)
    {
        return execution is not null && (ProofResultWords.EXECUTIONS.Contains(execution, StringComparer.Ordinal) || (code.Length > 0 && execution.Length == 0));
    }

    private static bool IsOutcome(string? outcome)
    {
        return outcome is { Length: 0 } || (outcome is not null && ProofResultWords.OUTCOMES.Contains(outcome, StringComparer.Ordinal));
    }

    private static bool IsWord(string? word)
    {
        return word is { Length: <= MAX_WORD } && word.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '_');
    }

    /// <summary>A message within its length; one that names a path of a machine is withheld where it would be written.</summary>
    private static bool IsMessage(string? message)
    {
        return message is { Length: <= ProofResultWords.MAX_MESSAGE_CHARACTERS } && ProofRowTexts.IsText(message);
    }

    private static bool IsDigest(string? digest)
    {
        return digest is { Length: 0 } || ProofPackageCodec.IsDigest(digest);
    }

    private static bool IsProfile(ProofProfileRefData profile)
    {
        return profile.Id is { Length: > 0 and <= MAX_WORD } && ProofPackageCodec.IsDigest(profile.ManifestSha256) && ProofPackageCodec.IsDigest(profile.Sha256) && profile.Bytes > 0;
    }

    private static bool IsExport(ProofExportBlobData? export)
    {
        return export is null || (ProofPackageCodec.IsDigest(export.BlobSha256) && ProofPackageCodec.IsDigest(export.Sha256) && export is { BlobBytes: > 0, Bytes: > 0 });
    }

    private static bool IsPrecheck(ProofExportCheckData? precheck)
    {
        return precheck is null || (IsWord(precheck.Verdict) && precheck.Reason is { Length: <= MAX_REASON } && IsDigest(precheck.Sha256) && IsDigest(precheck.BlobSha256) && precheck.DuplicatesSkippedReason is null or { Length: <= MAX_REASON }
                                    && precheck is { Line: >= 0, Bytes: >= 0, Lines: >= 0, Names: >= 0, Levels: >= 0, Expressions: >= 0, Constants: >= 0, Theorems: >= 0 } && AreAxioms(precheck.AxiomsUsed));
    }

    /// <summary>What the statement check of an export says, where it ran.</summary>
    private static bool IsCheck(ProofCompiledExportData exported)
    {
        return (exported.ChallengeSha256 is null || IsDigest(exported.ChallengeSha256)) && (exported.CheckOutcome is null || IsWord(exported.CheckOutcome))
               && (exported.CheckExecution is null || IsExecution(exported.CheckExecution, "")) && (exported.CheckMessage is null || IsMessage(exported.CheckMessage)) && AreAxioms(exported.AxiomsUsed);
    }

    private static bool AreAxioms(IReadOnlyCollection<string?>? axioms)
    {
        return axioms is null || axioms.All(axiom => axiom is { Length: > 0 and <= ProofResultWords.MAX_MESSAGE_CHARACTERS } && ProofRowTexts.IsText(axiom));
    }

    private static bool AreSteps(IReadOnlyCollection<ProofCompiledStepData?>? steps)
    {
        return steps is not null && steps.All(step => step is not null && IsWord(step.Step) && IsSeconds(step.Seconds) && step.PeakBytes >= 0);
    }

    private static bool IsCost(double? seconds, long? peak, string? sandbox)
    {
        return (seconds is not { } spent || IsSeconds(spent)) && peak is null or >= 0 && IsWord(sandbox);
    }

    /// <summary>A number of seconds a document can add up; no cap of a replay is a tenth of it.</summary>
    private static bool IsSeconds(double seconds)
    {
        return seconds is >= 0 and <= 10 * ProofIntakeBounds.MAX_SECONDS;
    }

    #endregion
}
