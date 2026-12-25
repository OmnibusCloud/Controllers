using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// Makes the rows of checked items in the documents' words. Nothing of the machine is in a row: the
/// messages were normalised where they were read.
/// </summary>
internal static class ProofCheckRows
{
    #region Functions

    /// <summary>The row of an item the sanitizer refused.</summary>
    /// <param name="item">The item.</param>
    /// <param name="ticket">The package's ticket.</param>
    /// <returns>The row.</returns>
    public static ProofCheckRowData Refused(ProofCheckItem item, string ticket)
    {
        return new ProofCheckRowData
        {
            Row = new ProofResultData
            {
                Index = item.Entry.Index,
                Id = item.Entry.Id,
                Ticket = ticket,
                Status = ProofRunWords.REFUSED,
                Code = item.Refusal,
                Verdict = ProofResultWords.NONE,
                Execution = ProofResultWords.NONE,
                Path = ProofResultWords.NONE
            }
        };
    }

    /// <summary>The row of an item that ran, or that no process could be had for.</summary>
    /// <param name="item">The item.</param>
    /// <param name="ticket">The package's ticket.</param>
    /// <param name="result">What its run came to.</param>
    /// <param name="path">The path that gave it.</param>
    /// <param name="export">The export of an accepted item, as it was sent; null: none.</param>
    /// <param name="budget">The item's budget of heartbeats, as the option names it: the count a row says is cut to the most it may say of it.</param>
    /// <returns>The row.</returns>
    public static ProofCheckRowData Of(ProofCheckItem item, string ticket, ProofCheckResult result, string path, ProofExportBlobData? export, long budget)
    {
        var unavailable = IsUnavailable(result);
        return new ProofCheckRowData
        {
            Export = export,
            Row = new ProofResultData
            {
                Index = item.Entry.Index,
                Id = item.Entry.Id,
                Ticket = ticket,
                Status = ProofRunWords.OK,
                Verdict = ProofCheckWords.Of(result.Verdict),
                Execution = unavailable ? ProofResultWords.UNAVAILABLE : ProofCheckWords.Of(result.Execution),
                Path = result.Cause is ProofCheckCause.NotAdmitted or ProofCheckCause.NotStarted ? ProofResultWords.NONE : path,
                Error = Error(item.Assembly!, result),
                ErrorKind = result.ErrorKind == ProofCheckErrorKind.None ? "" : ProofCheckWords.Of(result.ErrorKind),
                Errors = result.SolutionErrors + result.ChallengeErrors,
                Axioms = [.. result.Axioms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
                Heartbeats = result.SolutionHeartbeats is { } spent ? Math.Min(spent, ProofIntakeBounds.Heartbeats(budget)) : null,
                ExportSha256 = export?.Sha256,
                ExportBytes = export?.Bytes,
                Seconds = result.Seconds > 0 ? result.Seconds : null
            }
        };
    }

    /// <summary>Whether an item has no verdict because Lean could not be had for it, whatever the item is.</summary>
    /// <param name="result">What its run came to.</param>
    /// <returns>True when no process was started, or the profile did not load in it.</returns>
    public static bool IsUnavailable(ProofCheckResult result)
    {
        return IsUnavailable(result.Cause);
    }

    /// <summary>Whether a cause says that Lean could not be had.</summary>
    /// <param name="cause">The cause.</param>
    /// <returns>True when no process was started, or the profile did not load in it.</returns>
    public static bool IsUnavailable(ProofCheckCause cause)
    {
        return cause is ProofCheckCause.NotAdmitted or ProofCheckCause.NotStarted or ProofCheckCause.ProfileNotLoaded;
    }

    #endregion

    #region Tools

    /// <summary>The first error with its place in the text it is about: the challenge's for a challenge that does not elaborate, else the solution's.</summary>
    private static ProofErrorData? Error(ProofLangAssembly assembly, ProofCheckResult result)
    {
        if (result.FirstError.Length == 0)
            return null;

        var part = result.Verdict == ProofCheckVerdict.ChallengeError ? assembly.Challenge : assembly.Solution;
        var (line, column) = (result.FirstErrorLine, result.FirstErrorColumn);

        // Lean puts an error at what it was reading: the challenge's head before a proof body, or the line behind the text.
        if (line < part.First)
            (line, column) = (part.First, 0);
        else if (line > part.Last)
            (line, column) = (part.Last, 0);

        return new ProofErrorData { Line = line - part.First + 1, Column = Math.Max(0, column), Message = ProofCheckMessages.Cut(result.FirstError) };
    }

    #endregion
}
