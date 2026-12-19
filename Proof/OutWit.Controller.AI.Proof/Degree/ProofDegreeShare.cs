using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// What a request to the admission came to (<see cref="ProofDegreeAdmission"/>): a share of
/// the machine held for one process until it is disposed, or why there is none. Disposing a
/// share that was given gives it back once; disposing any other does nothing.
/// <para>
/// A share given for an import of the profile (<see cref="ProofDegreeAdmission.EnterImport"/>) is also one
/// of the imports that run, until its holder says that the import has ended (<see cref="Imported"/>) or
/// gives it back; meanwhile the admission asks it what the process has been charged
/// (<see cref="Charged"/>). The runner of a process says both when the share is given to it to hear how the
/// process goes: a process of the profile writes nothing before its import has ended.
/// </para>
/// </summary>
internal sealed class ProofDegreeShare : IDisposable, IProofProcessWatcher
{
    #region Fields

    private readonly ProofDegreeAdmission? m_admission;
    private readonly long m_bytes;
    private long m_charged;
    private int m_released;

    #endregion

    #region Constructors

    private ProofDegreeShare(ProofDegreeAdmission? admission, long bytes, ProofDegreeShareOutcome outcome, string reason)
    {
        m_admission = admission;
        m_bytes = bytes;
        Outcome = outcome;
        Reason = reason;
    }

    #endregion

    #region Functions

    /// <summary>A share the admission gave.</summary>
    /// <param name="admission">The admission it goes back to.</param>
    /// <param name="bytes">What the process may hold; 0: it is one of the profile.</param>
    /// <param name="reason">The figures it was given by, in words.</param>
    /// <returns>The share.</returns>
    public static ProofDegreeShare Given(ProofDegreeAdmission admission, long bytes, string reason)
    {
        return new ProofDegreeShare(admission, bytes, ProofDegreeShareOutcome.Admitted, reason);
    }

    /// <summary>No share: the machine can never hold the process, or has had no room for it for long while nothing of the controller's ran.</summary>
    /// <param name="reason">Why, in words.</param>
    /// <returns>The answer.</returns>
    public static ProofDegreeShare Refused(string reason)
    {
        return new ProofDegreeShare(null, 0, ProofDegreeShareOutcome.Refused, reason);
    }

    /// <summary>No share: the package asked for begins no import of the profile any more (<see cref="Lean.ProofLeanImports"/>).</summary>
    /// <param name="reason">Why, in words.</param>
    /// <returns>The answer.</returns>
    public static ProofDegreeShare GivenUp(string reason)
    {
        return new ProofDegreeShare(null, 0, ProofDegreeShareOutcome.GivenUp, reason);
    }

    /// <summary>No share: the request was cancelled while it waited.</summary>
    /// <param name="reason">What it was waiting for, in words.</param>
    /// <returns>The answer.</returns>
    public static ProofDegreeShare Cancelled(string reason)
    {
        return new ProofDegreeShare(null, 0, ProofDegreeShareOutcome.Cancelled, reason);
    }

    /// <summary>The process has imported the profile: another may begin its import in its place. Does nothing for a share of another kind, or the second time. Never throws.</summary>
    public void Imported()
    {
        m_admission?.Imported(this);
    }

    /// <summary>Gives the share back, once. Never throws.</summary>
    public void Dispose()
    {
        if (m_admission != null && Interlocked.Exchange(ref m_released, 1) == 0)
            m_admission.Release(this);
    }

    #endregion

    #region IProofProcessWatcher

    /// <inheritdoc />
    public void Spoke()
    {
        Imported();
    }

    /// <inheritdoc />
    public void Sampled(long memory)
    {
        var before = Interlocked.Exchange(ref m_charged, memory);
        if (ProofDegree.IsCharged(memory) && !ProofDegree.IsCharged(before))
            m_admission?.Wake();
    }

    #endregion

    #region Properties

    /// <summary>What the request came to.</summary>
    public ProofDegreeShareOutcome Outcome { get; }

    /// <summary>Whether a share was given.</summary>
    public bool IsAdmitted => Outcome == ProofDegreeShareOutcome.Admitted;

    /// <summary>The figures the answer was given by, in words: for a refusal, why the machine can never hold a process.</summary>
    public string Reason { get; }

    /// <summary>What the process may hold, in bytes; 0: it is one of the profile.</summary>
    public long Bytes => m_bytes;

    /// <summary>What the process held when it was last sampled, in bytes (<see cref="Sampled"/>); 0 before.</summary>
    public long Charged => Volatile.Read(ref m_charged);

    #endregion
}

/// <summary>
/// What a request to the admission came to.
/// </summary>
internal enum ProofDegreeShareOutcome
{
    /// <summary>A share was given: the process may start.</summary>
    Admitted,

    /// <summary>The machine can never hold the process, or had no room for it for long: none may start.</summary>
    Refused,

    /// <summary>The request was cancelled while it waited for a share.</summary>
    Cancelled,

    /// <summary>The package begins no import of the profile any more on this machine: one did not end within its cap.</summary>
    GivenUp
}
