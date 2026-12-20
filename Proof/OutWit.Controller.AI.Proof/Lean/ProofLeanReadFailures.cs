using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// Tells from a message of Lean's that it could not read a compiled file, and whose file that was.
/// <para>
/// A process of the profile maps the library's files, and a machine that has not the memory at that moment does not give
/// them (<see cref="ProofLeanRetry"/>): Lean then says <c>failed to read file '...olean.private'</c> and ends with 1, the
/// very words and the very exit it has for a compiled file that is broken. The two are told apart by the file: the
/// library's and the toolchain's were held to their digests when the store was made ready, so one of them that cannot be
/// read is the machine's want and says nothing of what was given to check; any other file is what was given.
/// </para>
/// </summary>
internal static class ProofLeanReadFailures
{
    #region Constants

    /// <summary>What Lean's runtime prints before an error a program did not catch.</summary>
    public const string UNCAUGHT = "uncaught exception: ";

    /// <summary>What a message of a file Lean could not read begins with, the file's name behind it. That a file is not there (<c>object file '...' does not exist</c>) is none of them: that says which module was asked for.</summary>
    private static readonly IReadOnlyList<string> OPENINGS = ["failed to read file '", "failed to open file '", "failed to stat file '", "failed to read '"];

    private static readonly IReadOnlyList<string> TOKENS = [ProofCheckRoots.PROFILE, ProofCheckRoots.TOOLCHAIN];

    #endregion

    #region Functions

    /// <summary>
    /// Whether a message says that a file of the library or of the toolchain could not be read: the machine's want, and no
    /// answer about what it was given.
    /// </summary>
    /// <param name="message">What Lean said, as it wrote it or normalised.</param>
    /// <param name="roots">The folders of the machine: the library's and the toolchain's among them.</param>
    /// <returns>True for such a message.</returns>
    /// <exception cref="ArgumentNullException">The message or the roots are null.</exception>
    public static bool IsOfTheMachine(string message, ProofCheckRoots roots)
    {
        ArgumentNullException.ThrowIfNull(message);

        var text = ProofCheckMessages.Normalise(message, roots);
        var start = text.StartsWith(UNCAUGHT, StringComparison.Ordinal) ? UNCAUGHT.Length : 0;
        return OPENINGS.Any(opening => text.AsSpan(start).StartsWith(opening, StringComparison.Ordinal)
                                       && TOKENS.Any(token => text.AsSpan(start + opening.Length).StartsWith(token, StringComparison.Ordinal)));
    }

    #endregion
}
