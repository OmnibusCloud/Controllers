using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The rows an honest node returns, made by hand: what the node's code writes of an item, a challenge and a
/// confirmation, for each way one can end. A test that wants a lie changes one of them.
/// </summary>
internal static class ProofRunRows
{
    #region Constants

    /// <summary>The seconds of every program.</summary>
    public const double SECONDS = 2;

    /// <summary>The heartbeats of every item.</summary>
    public const long HEARTBEATS = 12_345;

    /// <summary>The axioms an item rests on unless a test says otherwise.</summary>
    public static readonly IReadOnlyList<string> AXIOMS = ["Classical.choice", "Quot.sound", "propext"];

    /// <summary>The axioms of an item with a native evaluation.</summary>
    public static readonly IReadOnlyList<string> NATIVE = ["Lean.ofReduceBool", "Lean.trustCompiler", "propext"];

    #endregion

    #region Functions

    /// <summary>An item's row.</summary>
    /// <param name="ticket">The package's ticket.</param>
    /// <param name="item">The item.</param>
    /// <param name="verdict">The verdict; <c>undetermined</c> with another execution than <c>completed</c>.</param>
    /// <param name="execution">How the program ended.</param>
    /// <param name="what">What an accepted item's export is of; null: the item; empty: it has none.</param>
    /// <param name="axioms">What it rests on; null: by its verdict.</param>
    /// <returns>The row.</returns>
    public static ProofCheckRowData Check(string ticket, ProofItemData item, string verdict = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED, string? what = null,
        IReadOnlyList<string>? axioms = null)
    {
        var completed = execution == ProofResultWords.COMPLETED;
        var failed = completed && verdict is ProofResultWords.REJECTED or ProofResultWords.BUDGET or ProofResultWords.CHALLENGE_ERROR;
        var export = completed && verdict == ProofResultWords.ACCEPTED && what != "" ? Export(what ?? $"item {item.Index}") : null;
        return new ProofCheckRowData
        {
            Export = export,
            Row = new ProofResultData
            {
                Index = item.Index,
                Id = item.Id,
                Ticket = ticket,
                Status = ProofRunWords.OK,
                Verdict = completed ? verdict : ProofResultWords.UNDETERMINED,
                Execution = execution,
                Path = execution == ProofResultWords.UNAVAILABLE ? ProofResultWords.NONE : ProofResultWords.POOL,
                Error = failed ? new ProofErrorData { Line = 1, Column = 3, Message = "unsolved goals" } : null,
                ErrorKind = failed ? ProofResultWords.UNSOLVED_GOALS : "",
                Errors = failed ? 1 : 0,
                Axioms = [.. axioms ?? verdict switch
                {
                    _ when !completed => [],
                    ProofResultWords.ACCEPTED or ProofResultWords.STATEMENT_MISMATCH => AXIOMS,
                    ProofResultWords.INCOMPLETE => ["propext", ProofAxioms.SORRY],
                    ProofResultWords.AXIOMS_REFUSED => ["my.axiom", "propext"],
                    _ => []
                }],
                Heartbeats = completed ? HEARTBEATS : null,
                ExportSha256 = export?.Sha256,
                ExportBytes = export?.Bytes,
                Seconds = execution == ProofResultWords.UNAVAILABLE ? null : SECONDS
            }
        };
    }

    /// <summary>A challenge's row.</summary>
    /// <param name="ticket">The package's ticket.</param>
    /// <param name="entry">The challenge.</param>
    /// <param name="verdict">The verdict.</param>
    /// <param name="execution">How the program ended.</param>
    /// <param name="what">What its export is of; null: the challenge; empty: it has none.</param>
    /// <param name="options">The run's options; null: the defaults.</param>
    /// <returns>The row.</returns>
    public static ProofChallengeRowData Challenge(string ticket, ProofChallengeEntryData entry, string verdict = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED,
        string? what = null, ProofCheckOptionsData? options = null)
    {
        options ??= new ProofCheckOptionsData();
        return new ProofChallengeRowData
        {
            Index = entry.Index,
            Key = entry.Key,
            ExportKey = ProofConfirmPolicy.Of(options.PermittedAxioms, options.AllowNative).ChallengeExportKey(entry.Key),
            Ticket = ticket,
            Verdict = execution == ProofResultWords.COMPLETED ? verdict : ProofResultWords.UNDETERMINED,
            Execution = execution,
            Message = verdict == ProofResultWords.CHALLENGE_ERROR ? "unknown identifier" : "",
            Errors = verdict == ProofResultWords.CHALLENGE_ERROR ? 1 : 0,
            Export = verdict == ProofResultWords.ACCEPTED && execution == ProofResultWords.COMPLETED && what != "" ? Export(what ?? $"challenge {entry.Key}") : null,
            Seconds = SECONDS,
            PeakBytes = 1 << 20
        };
    }

    /// <summary>A confirmation's row.</summary>
    /// <param name="ticket">The package's ticket.</param>
    /// <param name="entry">The confirmation.</param>
    /// <param name="outcome">The outcome; of a refused one its code.</param>
    /// <param name="execution">How the comparator ended; <c>none</c> with a refusal.</param>
    /// <param name="refusal">Why the input was not taken.</param>
    /// <returns>The row.</returns>
    public static ProofConfirmRowData Confirm(string ticket, ProofConfirmEntryData entry, string outcome = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED, string refusal = "")
    {
        var answered = execution == ProofResultWords.COMPLETED && refusal.Length == 0;
        return new ProofConfirmRowData
        {
            Index = entry.Index,
            Key = entry.Key,
            Ticket = ticket,
            Result = !answered ? "" : outcome == ProofResultWords.ACCEPTED ? ProofRunWords.CONFIRMED : ProofRunWords.REFUSED,
            Outcome = answered ? outcome : ProofResultWords.UNDETERMINED,
            Execution = refusal.Length > 0 ? ProofResultWords.NONE : execution,
            Refusal = refusal,
            SolutionSha256 = entry.Solution.Sha256,
            ChallengeSha256 = entry.Challenge.Sha256,
            Seconds = SECONDS,
            PeakBytes = 2 << 20
        };
    }

    /// <summary>The exports an answer of these rows names in its reference, as an honest node names them.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="rows">The rows.</param>
    /// <returns>The blobs, each once; null when no row has an export.</returns>
    public static List<Guid>? Exports<T>(IEnumerable<T> rows) where T : class
    {
        var blobs = rows.Select(row => row switch
        {
            ProofCheckRowData check => check.Export,
            ProofChallengeRowData challenge => challenge.Export,
            _ => null
        }).Where(export => export != null && export.BlobId != Guid.Empty).Select(export => export!.BlobId).Distinct().ToList();
        return blobs.Count == 0 ? null : blobs;
    }

    /// <summary>The record of an export, the same for the same text but for its blob, which every upload has anew.</summary>
    /// <param name="what">What it is of.</param>
    /// <returns>The record.</returns>
    public static ProofExportBlobData Export(string what)
    {
        return new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = Digest("blob of " + what), BlobBytes = 1_000 + what.Length, Sha256 = Digest(what), Bytes = 6_000 + what.Length };
    }

    /// <summary>A digest that stands for a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Lower-case hex.</returns>
    public static string Digest(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    #endregion
}
