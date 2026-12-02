namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// A writer's refusal of what its caller handed it: a certificate that is not what its settled
/// state comes to, a row whose answer is not the one its settlement names, a run's data that lacks
/// what its mode writes. These are the host's own data, never a stranger's text (a message is held
/// by <see cref="ProofDocumentText"/> and never refused), so a refusal is a fault of the caller.
/// Nothing of the document is written before the refusal.
/// </summary>
public sealed class ProofDocumentException : Exception
{
    #region Constructors

    /// <summary>A refusal with what is wrong.</summary>
    /// <param name="problems">One sentence a problem, each naming the member by its path in the document.</param>
    public ProofDocumentException(IReadOnlyList<string> problems)
        : base("The document was not written: " + string.Join("; ", problems))
    {
        Problems = problems;
    }

    #endregion

    #region Properties

    /// <summary>What is wrong: one sentence a problem.</summary>
    public IReadOnlyList<string> Problems { get; }

    #endregion
}
