using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// An exception as the node's log gets it: its kind, its words and where it was thrown, without the folders of
/// the machine: of every path its last part is kept. The system's own words name the file they are about, and
/// with it the user's folder, and a log is read by others than the machine's user.
/// </summary>
internal sealed partial class ProofLoggedException : Exception
{
    #region Constants

    /// <summary>The most characters of an exception that are kept.</summary>
    public const int CAP = 8 << 10;

    #endregion

    #region Fields

    private static readonly Lazy<ProofCheckRoots> ROOTS = new(ProofCheckRoots.Machine);

    private readonly string m_text;

    #endregion

    #region Constructors

    private ProofLoggedException(string message, string text)
        : base(message)
    {
        m_text = text;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The form of an exception for the log.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>Its form; the exception itself when it is one already.</returns>
    public static ProofLoggedException Of(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception as ProofLoggedException
               ?? new ProofLoggedException(Fit(exception.Message, ProofCheckMessages.CAP), Fit(exception.ToString(), CAP));
    }

    /// <summary>The kind, the words and the calls of the exception it was made of.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        return m_text;
    }

    /// <summary>A text without folders: a quoted path first, which may hold blanks, then every other one.</summary>
    private static string Fit(string text, int cap)
    {
        var quoted = Quoted().Replace(text, match => "'" + LastPart(match.Value.Trim('\'')) + "'");
        return Home().Replace(ProofCheckMessages.Normalise(quoted, ROOTS.Value, cap), match => LastPart(match.Value));
    }

    private static string LastPart(string path)
    {
        return ProofCheckPaths.Last(path).ToString();
    }

    [GeneratedRegex("'[^'\\r\\n]*[\\\\/][^'\\r\\n]*'")]
    private static partial Regex Quoted();

    /// <summary>What <see cref="ProofCheckMessages.Normalise"/> leaves of a path below the user's home.</summary>
    [GeneratedRegex("<home>[\\\\/][^\\s'\"]*")]
    private static partial Regex Home();

    #endregion
}
