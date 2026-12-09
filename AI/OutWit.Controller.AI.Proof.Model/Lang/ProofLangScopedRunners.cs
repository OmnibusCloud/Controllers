namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The namespaces whose scoped syntax evaluates code written in the text: <c>Qq</c> declares <c>by_elabq</c> (a term)
/// and <c>run_tacq</c> (a tactic), the twins of the refused <c>by_elab</c> and <c>run_tac</c>, which run the text's
/// own <c>TermElabM</c> and <c>TacticM</c> code with every right of the process (Qq's <c>Commands.lean</c>, both
/// <c>scoped</c>, at the revisions the profiles pin). Both words are refused in every text; opening the namespace,
/// which turns its scoped syntax on, is refused in a module of a challenge (<c>open</c>, <c>open ... in</c>, and
/// <c>namespace</c> of it or of a namespace inside it, which enters it too) and among the namespaces an item opens.
/// </summary>
internal static class ProofLangScopedRunners
{
    #region Constants

    private const string ROOT = "_root_";

    /// <summary>The namespaces, by their full names.</summary>
    public static readonly string[] NAMESPACES = ["Qq"];

    private static readonly string[][] PARTS = NAMESPACES.Select(name => name.Split('.')).ToArray();

    #endregion

    #region Functions

    /// <summary>
    /// Whether a name a text opens can be one of the namespaces: the name, read from the root or not, is the namespace
    /// or its last parts.
    /// </summary>
    /// <param name="parts">The name's parts, a part between guillemets without them.</param>
    /// <returns>True when the name can be such a namespace.</returns>
    public static bool IsRunner(IReadOnlyList<string> parts)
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
