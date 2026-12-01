namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// How long a Lean text may be before it is refused. The constants are the ceilings; a limits
/// object can only lower them (a value above its ceiling, or below 1, is brought back into the
/// range), so no caller takes a text under looser bounds than these. A text past its bound is
/// refused before anything of it is read.
/// </summary>
public sealed class ProofLangLimits
{
    #region Constants

    /// <summary>The most bytes of UTF-8 of the challenge of a <c>check</c> item: 16 KiB.</summary>
    public const int CHALLENGE_BYTES = 16 * 1024;

    /// <summary>The most bytes of UTF-8 of the solution of a <c>check</c> item: 64 KiB.</summary>
    public const int SOLUTION_BYTES = 64 * 1024;

    /// <summary>The most bytes of UTF-8 of one module of a <c>replay</c> challenge: 64 KiB.</summary>
    public const int MODULE_BYTES = 64 * 1024;

    /// <summary>The most bytes of UTF-8 of a name a caller hands in.</summary>
    public const int NAME_BYTES = 255;

    /// <summary>The most bytes of UTF-8 of one entry of the namespaces an item opens.</summary>
    public const int OPEN_BYTES = 1024;

    #endregion

    #region Fields

    private readonly int m_maxChallengeBytes = CHALLENGE_BYTES;
    private readonly int m_maxSolutionBytes = SOLUTION_BYTES;
    private readonly int m_maxModuleBytes = MODULE_BYTES;

    #endregion

    #region Properties

    /// <summary>The ceilings.</summary>
    public static ProofLangLimits Default { get; } = new();

    /// <summary>The most bytes of the challenge of a <c>check</c> item.</summary>
    public int MaxChallengeBytes
    {
        get => m_maxChallengeBytes;
        init => m_maxChallengeBytes = Math.Clamp(value, 1, CHALLENGE_BYTES);
    }

    /// <summary>The most bytes of the solution of a <c>check</c> item.</summary>
    public int MaxSolutionBytes
    {
        get => m_maxSolutionBytes;
        init => m_maxSolutionBytes = Math.Clamp(value, 1, SOLUTION_BYTES);
    }

    /// <summary>The most bytes of one module of a <c>replay</c> challenge.</summary>
    public int MaxModuleBytes
    {
        get => m_maxModuleBytes;
        init => m_maxModuleBytes = Math.Clamp(value, 1, MODULE_BYTES);
    }

    #endregion
}
