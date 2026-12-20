using System.Text;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// Makes a message of Lean's fit to keep: a program's message can name folders of the machine
/// that ran it (the item's folder, the profile, the home folder, and with it the user's name), and
/// what the controller keeps of a message may reach a row that other people read. So, before a
/// message is kept:
/// <list type="number">
/// <item>every known root (<see cref="ProofCheckRoots"/>), in any spelling, is replaced by its
/// token, and the rest of its path is kept: <c>&lt;profile&gt;/Mathlib/Order/Basic.olean</c>;</item>
/// <item>every other absolute path, in any platform's shape (<see cref="ProofCheckPaths"/>), is cut
/// to its last part: <c>/opt/other/lib/x.olean</c> becomes <c>x.olean</c>;</item>
/// <item>then the text is cut to <see cref="CAP"/> characters, never inside a surrogate pair.</item>
/// </list>
/// A root is replaced wherever it stands; a path is cut only where a path can start (after a
/// blank, a quote, a bracket). Reading stops once the kept text is past its bound, so a message
/// of megabytes costs no more than its first part.
/// <para>
/// What a cut leaves can read as a path again (<c>//C:/x</c> leaves <c>C:/x</c>), so the text is made so until nothing
/// of it changes any more: the host takes a row only when its message, made fit to keep once more, is the same
/// (<see cref="Settlement.ProofRowTexts"/>).
/// </para>
/// </summary>
internal static class ProofCheckMessages
{
    #region Constants

    /// <summary>The most characters of a message that are kept: as many as the host takes.</summary>
    public const int CAP = ProofResultWords.MAX_MESSAGE_CHARACTERS;

    /// <summary>How often a text is gone through at the most: each time takes a path's prefix off, and a text that still changes after so many is made of nothing else.</summary>
    private const int PASSES = 64;

    #endregion

    #region Functions

    /// <summary>
    /// Normalises a message.
    /// </summary>
    /// <param name="text">The message as the program wrote it.</param>
    /// <param name="roots">The roots of the machine.</param>
    /// <param name="cap">The most characters kept.</param>
    /// <returns>The message as it may be kept: at most <paramref name="cap"/> characters.</returns>
    /// <exception cref="ArgumentNullException">The text or the roots are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The cap is below 1.</exception>
    public static string Normalise(string text, ProofCheckRoots roots, int cap = CAP)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentOutOfRangeException.ThrowIfLessThan(cap, 1);

        var kept = Pass(text, roots, cap);
        for (var pass = 1; pass < PASSES; pass++)
        {
            var again = Pass(kept, roots, cap);
            if (string.Equals(again, kept, StringComparison.Ordinal))
                return kept;

            kept = again;
        }

        // Without a separator there is no path in it.
        return kept.Replace('/', ' ').Replace('\\', ' ');
    }

    /// <summary>
    /// Cuts a text to a number of characters, never between the two halves of a surrogate pair:
    /// a pair that would be cut is left out whole.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cap">The most characters kept.</param>
    /// <returns>The text, or its first part.</returns>
    public static string Cut(string text, int cap = CAP)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Length <= cap ? text : text[..Boundary(text, cap)];
    }

    #endregion

    #region Tools

    /// <summary>The text gone through once: its roots by their tokens, its other absolute paths cut to their last parts, and then the whole to its length.</summary>
    private static string Pass(string text, ProofCheckRoots roots, int cap)
    {
        var kept = new StringBuilder(Math.Min(text.Length, cap) + 16);
        var at = 0;
        while (at < text.Length && kept.Length <= cap)
        {
            if (Root(text, at, roots, out var length, out var token))
            {
                // The rest of the path behind a root is the machine's own relative path: kept as it is.
                kept.Append(token);
                var end = ProofCheckPaths.End(text, at + length);
                kept.Append(text, at + length, end - at - length);
                at = end;
                continue;
            }

            if (ProofCheckPaths.IsAbsolute(text, at, out var body))
            {
                var end = ProofCheckPaths.End(text, body);
                kept.Append(ProofCheckPaths.Last(text.AsSpan(at, end - at)));
                at = end;
                continue;
            }

            kept.Append(text[at]);
            at++;
        }

        return Cut(kept, cap);
    }

    /// <summary>Whether a root stands at a place, behind any prefix a path may carry, and how much of the text it takes.</summary>
    private static bool Root(string text, int at, ProofCheckRoots roots, out int length, out string token)
    {
        foreach (var start in ProofCheckPaths.RootStarts(text, at))
        {
            foreach (var (spelling, name) in roots.Spellings)
            {
                if (!ProofCheckPaths.MatchRoot(text, start, spelling, out var matched))
                    continue;

                length = start - at + matched;
                token = name;
                return true;
            }
        }

        length = 0;
        token = "";
        return false;
    }

    private static string Cut(StringBuilder text, int cap)
    {
        if (text.Length <= cap)
            return text.ToString();

        var end = char.IsHighSurrogate(text[cap - 1]) ? cap - 1 : cap;
        return text.ToString(0, end);
    }

    private static int Boundary(string text, int cap)
    {
        return char.IsHighSurrogate(text[cap - 1]) ? cap - 1 : cap;
    }

    #endregion
}
