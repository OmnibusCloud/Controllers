using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What a name must be to be written into a text Lean reads: one Lean name of plain parts
/// (nothing between guillemets), no keyword, not read from the root, and short.
/// </summary>
internal static class ProofLangNameRules
{
    #region Constants

    private const char DOT = '.';

    private const string TOO_LONG = "A name has at most 255 bytes of UTF-8.";
    private const string CHARACTER = "The name holds a character that a reader cannot see or that changes what a reader sees.";
    private const string NOT_PLAIN = "This is no Lean name of plain parts: letters, digits and underscores, with a dot between two parts.";
    private const string FROM_ROOT = "A name is given as it is, not from the root.";
    private const string KEYWORD = "This word is a keyword of Lean, not a name.";

    #endregion

    #region Functions

    /// <summary>Whether a part of a name is plain: a part Lean reads without guillemets.</summary>
    /// <param name="part">The part.</param>
    /// <returns>True for a plain part.</returns>
    public static bool IsPlainPart(ReadOnlySpan<char> part)
    {
        if (part.IsEmpty)
            return false;

        var index = 0;
        while (index < part.Length)
        {
            var scalar = char.IsHighSurrogate(part[index]) && index + 1 < part.Length && char.IsLowSurrogate(part[index + 1])
                ? char.ConvertToUtf32(part[index], part[index + 1])
                : part[index];

            if (index == 0 ? !ProofLangCharacters.IsNameStart(scalar) : !ProofLangCharacters.IsNameRest(scalar))
                return false;

            index += scalar > char.MaxValue ? 2 : 1;
        }

        return true;
    }

    /// <summary>Whether a name can be written as it is: every part plain, the first not the root.</summary>
    /// <param name="parts">The name's parts.</param>
    /// <returns>True when the name is of plain parts.</returns>
    public static bool IsPlain(List<string> parts)
    {
        if (parts.Count == 0 || parts[0] == ProofLangWords.ROOT)
            return false;

        foreach (var part in parts)
        {
            if (!IsPlainPart(part))
                return false;
        }

        return true;
    }

    /// <summary>A name as a text holds it: its parts with dots, a part that is not plain between guillemets.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The name.</returns>
    public static string Write(IEnumerable<string> parts)
    {
        var name = new StringBuilder();
        foreach (var part in parts)
        {
            if (name.Length > 0)
                name.Append(DOT);

            if (IsPlainPart(part))
                name.Append(part);
            else
                name.Append(ProofLangCharacters.NAME_OPEN).Append(part).Append(ProofLangCharacters.NAME_CLOSE);
        }

        return name.ToString();
    }

    /// <summary>
    /// Holds a name a caller hands in to the rules.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The refusal; null when the name passes.</returns>
    public static ProofRefusalData? Check(string name)
    {
        if (name.Length > ProofLangLimits.NAME_BYTES || Encoding.UTF8.GetByteCount(name) > ProofLangLimits.NAME_BYTES)
            return Refusal(name, ProofRefusalCodes.TEXT_TOO_LONG, TOO_LONG);

        if (ProofLangCharacters.FirstRefused(name, out _) >= 0 || name.Contains('\n'))
            return Refusal(name, ProofRefusalCodes.CHARACTER_NOT_ALLOWED, CHARACTER);

        var parts = 0;
        var rest = name.AsSpan();
        while (true)
        {
            var dot = rest.IndexOf(DOT);
            if (!IsPlainPart(dot < 0 ? rest : rest[..dot]))
                return Refusal(name, ProofRefusalCodes.SYNTAX_ERROR, NOT_PLAIN);

            parts++;
            if (dot < 0)
                break;

            rest = rest[(dot + 1)..];
        }

        if (name == ProofLangWords.ROOT || name.StartsWith(ProofLangWords.ROOT + DOT, StringComparison.Ordinal))
            return Refusal(name, ProofRefusalCodes.SYNTAX_ERROR, FROM_ROOT);

        if (parts > 1)
            return null;

        if (ProofLangWords.COMMANDS.Contains(name) || ProofLangWords.MODIFIERS.Contains(name) || ProofLangWords.REFUSED.Contains(name))
            return Refusal(name, ProofRefusalCodes.COMMAND_NOT_ALLOWED, KEYWORD);

        return ProofLangWords.RESERVED.Contains(name) ? Refusal(name, ProofRefusalCodes.SYNTAX_ERROR, KEYWORD) : null;
    }

    #endregion

    #region Tools

    private static ProofRefusalData Refusal(string name, string code, string reason)
    {
        return new ProofRefusalData { Construct = ProofExportText.Token(name), Code = code, Reason = reason };
    }

    #endregion
}
