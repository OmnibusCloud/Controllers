using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The texts of a node's row held to what a node writes: a message is text, is cut to its length, and is
/// normalised, so that making it fit to keep again changes nothing (<see cref="ProofCheckMessages"/>). A text
/// with the absolute path of a machine in it is none a node of this version writes.
/// </summary>
internal static class ProofRowTexts
{
    #region Constants

    private const char FIRST_SURROGATE = (char)0xD800;

    private const char LAST_SURROGATE = (char)0xDFFF;

    /// <summary>No folder of any machine: what is left to normalise then is what no node keeps.</summary>
    private static readonly ProofCheckRoots NO_ROOTS = ProofCheckRoots.Of("", [], "", []);

    #endregion

    #region Functions

    /// <summary>Whether a text is a message as a node keeps one.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True for text within its length that is normalised; also for an empty one.</returns>
    public static bool IsMessage(string? text)
    {
        return text is { Length: <= ProofResultWords.MAX_MESSAGE_CHARACTERS } && IsText(text) && string.Equals(ProofCheckMessages.Normalise(text, NO_ROOTS), text, StringComparison.Ordinal);
    }

    /// <summary>Whether a text is valid UTF-16: every half of a surrogate pair stands with its other half, in order.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True for text.</returns>
    public static bool IsText(string text)
    {
        var index = text.AsSpan().IndexOfAnyInRange(FIRST_SURROGATE, LAST_SURROGATE);
        if (index < 0)
            return true;

        for (; index < text.Length; index++)
        {
            if (!char.IsSurrogate(text[index]))
                continue;

            if (!char.IsHighSurrogate(text[index]) || index + 1 == text.Length || !char.IsLowSurrogate(text[index + 1]))
                return false;

            index++;
        }

        return true;
    }

    /// <summary>
    /// Whether a list is the axioms of a proof as a node writes them: the names of one report of Lean, sorted by
    /// their characters, each once.
    /// </summary>
    /// <param name="axioms">The list.</param>
    /// <returns>True for such a list, and for an empty one.</returns>
    public static bool AreAxioms(IReadOnlyList<string?>? axioms)
    {
        if (axioms is not { Count: <= ProofLeanReport.AXIOM_CAP })
            return false;

        for (var at = 0; at < axioms.Count; at++)
        {
            if (axioms[at] is not { Length: > 0 and <= ProofLeanReport.NAME_CAP } name || !IsText(name) || ProofDocumentText.HoldsAbsolutePath(name)
                || (at > 0 && string.CompareOrdinal(axioms[at - 1], name) >= 0))
                return false;
        }

        return true;
    }

    #endregion
}
