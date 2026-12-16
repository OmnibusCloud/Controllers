using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a preparation came to: a profile that is held whole and stays held until the answer is
/// disposed, or why there is none.
/// </summary>
internal sealed class ProofProfileAnswer : IDisposable
{
    #region Fields

    private readonly IReadOnlyList<IDisposable> m_holds;
    private int m_disposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes an answer.
    /// </summary>
    /// <param name="holds">The holds on the profile's parts; none when there is no profile.</param>
    public ProofProfileAnswer(IReadOnlyList<IDisposable> holds)
    {
        m_holds = holds;
    }

    #endregion

    #region Functions

    /// <summary>Gives the profile back, once: a part nobody uses any more may then be removed by a later preparation.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref m_disposed, 1) != 0)
            return;

        foreach (var hold in m_holds)
            hold.Dispose();
    }

    #endregion

    #region Properties

    /// <summary>What failed; <see cref="ProofProfileFault.None"/> when the profile is held.</summary>
    public required ProofProfileFault Fault { get; init; }

    /// <summary>What failed, in words without a folder of the machine; empty when the profile is held.</summary>
    public string Reason { get; init; } = "";

    /// <summary>The Lean to run items with: the toolchain, the profile's folders with the controller's own module, and the pooled program; null when there is none.</summary>
    public ProofLeanSetup? Setup { get; init; }

    /// <summary>
    /// For a project's compiled files: the pinned toolchain with the program of the statement check in the place of
    /// its comparator (<see cref="ProofLeanSetup.Comparator"/>); null for any other use.
    /// </summary>
    public ProofLeanSetup? Checker { get; init; }

    /// <summary>For the making of a replay profile on a machine without a git: the portable one's program; null for any other use, and where the machine's own is run.</summary>
    public string? Git { get; init; }

    /// <summary>What the preparation did.</summary>
    public required ProofProfileReport Report { get; init; }

    /// <summary>Whether the profile is held.</summary>
    public bool IsReady => Fault == ProofProfileFault.None;

    #endregion
}
