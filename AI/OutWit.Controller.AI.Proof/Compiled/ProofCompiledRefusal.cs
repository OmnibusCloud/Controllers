namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// A compiled form's archive refused: a code (<see cref="ProofCompiledWords"/>) and a sentence that names at most
/// one entry of the archive, cut to a bound.
/// </summary>
internal sealed class ProofCompiledRefusal : Exception
{
    #region Constants

    /// <summary>The most characters of an entry's name a refusal names.</summary>
    public const int NAME_SHOWN = 64;

    #endregion

    #region Constructors

    /// <summary>Makes a refusal.</summary>
    /// <param name="code">The code.</param>
    /// <param name="reason">The sentence.</param>
    public ProofCompiledRefusal(string code, string reason)
        : base(reason)
    {
        Code = code;
    }

    #endregion

    #region Functions

    /// <summary>An entry's name as a refusal shows it: plain characters, at most <see cref="NAME_SHOWN"/>.</summary>
    /// <param name="name">The name, as the archive has it.</param>
    /// <returns>The name shown.</returns>
    public static string Shown(string name)
    {
        var plain = string.Concat(name.Take(NAME_SHOWN).Select(character => character is >= ' ' and <= '~' ? character : '?'));
        return name.Length > NAME_SHOWN ? plain + "..." : plain;
    }

    #endregion

    #region Properties

    /// <summary>The code.</summary>
    public string Code { get; }

    #endregion
}
