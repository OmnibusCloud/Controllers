using MemoryPack;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the intake does by what a fan-out asked: how an entry of its packages is read back, and whether a row
/// is one the node's code could have written of its entry. The intake itself (<see cref="ProofIntake"/>) is
/// one for items, challenges and confirmations.
/// </summary>
internal abstract class ProofIntakeKind
{
    #region Constructors

    /// <summary>Makes the rules of a run's rows.</summary>
    /// <param name="options">The run's options, resolved.</param>
    protected ProofIntakeKind(ProofCheckOptionsData options)
    {
        Options = options;
        Policy = ProofConfirmPolicy.Of(options.PermittedAxioms, options.AllowNative);
    }

    #endregion

    #region Functions

    /// <summary>The rules of a fan-out's rows.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="options">The run's options, resolved.</param>
    /// <returns>The rules.</returns>
    public static ProofIntakeKind Of(ProofFanOut fanOut, ProofCheckOptionsData options)
    {
        return fanOut.Rows switch
        {
            ProofPackageKind.ChallengeRows => new ProofIntakeKindChallenge(options),
            ProofPackageKind.ConfirmationRows => new ProofIntakeKindConfirm(options),
            _ => new ProofIntakeKindCheck(options)
        };
    }

    /// <summary>Reads the entries of a package the server made.</summary>
    /// <param name="path">The package's file.</param>
    /// <param name="count">How many it holds.</param>
    /// <returns>What the intake keeps of each.</returns>
    /// <exception cref="ProofPackageException">The file is not such a package.</exception>
    public abstract IEnumerable<ProofIntakeEntry> Entries(string path, int count);

    /// <summary>
    /// Reads a row and holds it to its entry. Whatever the bytes lead the reading into is thrown: it is the
    /// caller's to take as the package's fault.
    /// </summary>
    /// <param name="image">The row as it came.</param>
    /// <param name="ticket">The ticket of the package it answers.</param>
    /// <param name="entries">The package's entries, by index.</param>
    /// <returns>The row's index, and the row as the ledger keeps it; null when no node could have written it.</returns>
    public abstract (int Index, ProofLedgerCopyData Copy)? Take(byte[] image, string ticket, IReadOnlyDictionary<int, ProofIntakeEntry> entries);

    /// <summary>How the program behind a row ended: a word of the executions; <c>none</c> when none ran.</summary>
    /// <param name="copy">The row.</param>
    /// <returns>The word.</returns>
    public abstract string ExecutionOf(ProofLedgerCopyData copy);

    /// <summary>Whether a row is an answer to its entry: by default one whose program came to its end.</summary>
    /// <param name="copy">The row.</param>
    /// <returns>True for an answer.</returns>
    public virtual bool IsAnswer(ProofLedgerCopyData copy)
    {
        return ExecutionOf(copy) == ProofResultWords.COMPLETED;
    }

    /// <summary>The export a row names, as it travelled.</summary>
    /// <param name="copy">The row.</param>
    /// <returns>Its record; null without one.</returns>
    public abstract ProofExportBlobData? ExportOf(ProofLedgerCopyData copy);

    /// <summary>Decodes a row.</summary>
    /// <typeparam name="T">The row's type.</typeparam>
    /// <param name="image">Its bytes.</param>
    /// <returns>The row.</returns>
    /// <exception cref="InvalidDataException">The bytes are no object.</exception>
    protected static T Decode<T>(byte[] image) where T : class
    {
        return MemoryPackSerializer.Deserialize<T>(image) ?? throw new InvalidDataException("a frame of the package is empty");
    }

    /// <summary>Whether a list of words has a word; a text that is not there is in no list.</summary>
    /// <param name="words">The words.</param>
    /// <param name="word">The word.</param>
    /// <returns>True when it has.</returns>
    protected static bool Has(IReadOnlyList<string> words, string? word)
    {
        return word != null && words.Contains(word, StringComparer.Ordinal);
    }

    /// <summary>Whether a number of seconds is one a node measured.</summary>
    /// <param name="seconds">The number.</param>
    /// <returns>True for 0 or more and within a day; false for what is no number.</returns>
    protected static bool IsSeconds(double seconds)
    {
        return seconds is >= 0 and <= ProofIntakeBounds.MAX_SECONDS;
    }

    #endregion

    #region Properties

    /// <summary>The run's options, resolved.</summary>
    protected ProofCheckOptionsData Options { get; }

    /// <summary>The run's axiom policy.</summary>
    protected ProofConfirmPolicy Policy { get; }

    #endregion
}
