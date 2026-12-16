using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The imports of the profile one package begins on this machine, and whether it may begin another: none once one of
/// them has passed its cap.
/// <para>
/// An import has minutes (<see cref="ProofLeanItem.ImportCap"/>), and a package has hundreds of entries and no bound of
/// its own. On a machine where the import does not end, every entry would take those minutes in its turn, and the run
/// waits for the package for a day. So the first import that passes its cap speaks for the machine: what the package
/// has not begun by then has no answer from it, at once, and goes to another. What runs goes on: an import that had
/// begun may still end, and a process that has imported answers for its items. An import that failed by itself says
/// nothing here: it took no time, and the next may do.
/// </para>
/// <para>
/// Every process of the profile that a package starts takes its share here (<see cref="ProofLeanSetup.EnterImport"/>): a
/// pooled one, an item's, the exporter, a challenge's. The state is the package's: the next one asks the machine anew.
/// </para>
/// </summary>
internal sealed class ProofLeanImports
{
    #region Constants

    /// <summary>Why no import begins any more, in words.</summary>
    public const string GIVEN_UP = "an import of the profile did not end within its cap on this machine, and the package begins no other";

    #endregion

    #region Fields

    private readonly CancellationTokenSource m_givenUp = new();

    #endregion

    #region Functions

    /// <summary>
    /// Takes a share of the machine for a process that begins with the import (<see cref="ProofDegreeAdmission.EnterImport"/>),
    /// unless the package has given its imports up, before or while it waited for the share.
    /// </summary>
    /// <param name="admission">The admission.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>The share; or a refusal, a cancel, or that no import begins any more.</returns>
    /// <exception cref="ArgumentNullException">The admission is null.</exception>
    public ProofDegreeShare Enter(ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(admission);

        using var end = CancellationTokenSource.CreateLinkedTokenSource(token, m_givenUp.Token);
        var share = IsGivenUp ? null : admission.EnterImport(end.Token);
        if (!IsGivenUp || token.IsCancellationRequested)
            return share ?? ProofDegreeShare.Cancelled(GIVEN_UP);

        share?.Dispose();
        return ProofDegreeShare.GivenUp(GIVEN_UP);
    }

    /// <summary>
    /// An import has passed its cap: the package begins no other, and what waits to begin one is told so. Said before the
    /// process's share is given back, so that nobody begins with that share.
    /// </summary>
    public void GiveUp()
    {
        m_givenUp.Cancel();
    }

    #endregion

    #region Properties

    /// <summary>Whether the package begins no import any more.</summary>
    public bool IsGivenUp => m_givenUp.IsCancellationRequested;

    #endregion
}
