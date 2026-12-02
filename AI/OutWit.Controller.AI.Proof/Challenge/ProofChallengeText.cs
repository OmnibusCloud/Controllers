using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The text a challenge is elaborated in alone, to be exported: the profile's imports, the
/// profile's budget of a challenge (<see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>, never
/// an item's), the namespaces the profile opens and then the item's entries, one <c>open</c> line
/// each, and the challenge as it came, at the top level, so that its theorem has the name a
/// solution's theorem has. Nothing of the controller's own stands in it: it does not import the
/// controller's module and measures nothing. The same header, entries and challenge give the same
/// bytes on every machine. Its form is part of the assembler's version in the challenge key
/// (<see cref="ProofLangAssembler.VERSION"/>): a change of it is a new version there.
/// </summary>
internal static class ProofChallengeText
{
    #region Constants

    private const char LINE_FEED = '\n';
    private const string IMPORT = "import ";
    private const string OPEN = "open ";
    private const string BUDGET = "set_option maxHeartbeats ";

    #endregion

    #region Functions

    /// <summary>
    /// The text of a challenge alone.
    /// </summary>
    /// <param name="header">The profile's imports and namespaces (its budget of an item is not used).</param>
    /// <param name="challenge">The challenge as the sanitizer accepted it.</param>
    /// <param name="open">The item's entries as the sanitizer accepted them, in order; null: none.</param>
    /// <param name="importLines">How many of the text's first lines import modules.</param>
    /// <returns>The text: every line ends with a line feed.</returns>
    /// <exception cref="ArgumentNullException">The header or the challenge is null.</exception>
    /// <exception cref="ArgumentException">A module or a namespace of the header is no name.</exception>
    public static string Assemble(ProofLangHeader header, ProofLangChallenge challenge, IReadOnlyList<ProofLangOpen>? open, out int importLines)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(challenge);
        foreach (var name in header.Imports.Concat(header.Open))
        {
            if (!ProofLangSanitizer.Name(name).IsAccepted)
                throw new ArgumentException("The header names a module or a namespace that is no plain Lean name.", nameof(header));
        }

        var text = new StringBuilder(challenge.Text.Length + 256);
        foreach (var module in header.Imports)
            text.Append(IMPORT).Append(module).Append(LINE_FEED);

        importLines = header.Imports.Count;
        text.Append(BUDGET).Append(ProofLangHeader.CHALLENGE_MAX_HEARTBEATS.ToString(CultureInfo.InvariantCulture)).Append(LINE_FEED);
        if (header.Open.Count > 0)
            text.Append(OPEN).Append(string.Join(' ', header.Open)).Append(LINE_FEED);

        foreach (var entry in open ?? [])
            text.Append(OPEN).Append(entry.Text).Append(LINE_FEED);

        text.Append(challenge.Text);
        if (challenge.Text.Length == 0 || challenge.Text[^1] != LINE_FEED)
            text.Append(LINE_FEED);

        return text.ToString();
    }

    #endregion
}
