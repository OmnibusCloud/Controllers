namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The namespaces whose scoped syntax reads text by rules of its own, so that opening one makes
/// Lean read a stretch of a text otherwise than the lexer does: in <c>ProofWidgets.Jsx</c> the
/// text between two tags of a markup is read by a reader of its own, and <c>--</c> there is text,
/// where the lexer reads a comment and Lean goes on to the command behind it. No text may open
/// such a namespace, by <c>open</c>, <c>open ... in</c> or <c>namespace</c> (of it, or of a
/// namespace inside it, which enters it too), and no item may name it among the namespaces it
/// opens.
/// <para>
/// The table is what a reading of the sources finds: a <c>scoped</c> or <c>local</c> declaration
/// of syntax whose syntax names a parser that reads characters itself, in Lean's own sources at
/// the release Mathlib is built with, in the packages of Mathlib's manifest and in Mathlib, each
/// at the commit the tests pin. A test on the build server reads those sources and holds the
/// table to them.
/// </para>
/// </summary>
internal static class ProofLangScopedReaders
{
    #region Constants

    private const string ROOT = "_root_";

    /// <summary>The namespaces, by their full names.</summary>
    public static readonly string[] NAMESPACES = ["ProofWidgets.Jsx"];

    private static readonly string[][] PARTS = NAMESPACES.Select(name => name.Split('.')).ToArray();

    #endregion

    #region Functions

    /// <summary>
    /// Whether a name a text opens can be one of the namespaces: the name, read from the root
    /// or not, is the namespace or its last parts (<c>Jsx</c>, which an open <c>ProofWidgets</c>
    /// resolves to it).
    /// </summary>
    /// <param name="parts">The name's parts, a part between guillemets without them.</param>
    /// <returns>True when the name can be such a namespace.</returns>
    public static bool IsReader(IReadOnlyList<string> parts)
    {
        var first = parts.Count > 0 && parts[0] == ROOT ? 1 : 0;
        var count = parts.Count - first;
        if (count == 0)
            return false;

        foreach (var name in PARTS)
        {
            if (count > name.Length)
                continue;

            var same = true;
            for (var index = 0; index < count && same; index++)
                same = parts[first + index] == name[name.Length - count + index];

            if (same)
                return true;
        }

        return false;
    }

    #endregion
}
