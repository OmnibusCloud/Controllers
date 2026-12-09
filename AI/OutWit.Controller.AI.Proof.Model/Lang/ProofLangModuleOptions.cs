using System.Globalization;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The options a module of a <c>replay</c> challenge may set with <c>set_option</c>, as a command, as <c>... in</c>, in a
/// term or a tactic block: those every text may set (<see cref="ProofLangOptions.ALLOWED"/>), whatever their value; a
/// linter's (<c>linter.</c> and a plain name), to <c>true</c> or <c>false</c>; and the options a challenge may be
/// elaborated with (<see cref="ProofLangModuleWords.OPTIONS"/>), with a value of their kind. A name is taken only as it
/// is written: a part between guillemets is refused, so that one spelling of an option is the one that passes.
/// </summary>
internal static class ProofLangModuleOptions
{
    #region Constants

    private const string TRUE = "true";
    private const string FALSE = "false";
    private const int MAX_DIGITS = 8;

    #endregion

    #region Functions

    /// <summary>
    /// Whether the option a <c>set_option</c> sets, and its value, may stand in a module.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="name">The place of the option's name among the tokens Lean's parser sees.</param>
    /// <returns>True when it may.</returns>
    public static bool IsAllowed(ProofLangText text, int name)
    {
        var token = text.CodeToken(name);
        var span = text.Span(token);
        if (ProofLangOptions.ALLOWED.GetAlternateLookup<ReadOnlySpan<char>>().Contains(span))
            return true;

        if (span.IndexOf(ProofLangCharacters.NAME_OPEN) >= 0 || span[^1] == '.')
            return false;

        var value = name + 1 < text.Code.Length ? text.CodeToken(name + 1) : (ProofLangToken?)null;
        if (span.StartsWith(ProofLangModuleWords.LINTER, StringComparison.Ordinal) && span.Length > ProofLangModuleWords.LINTER.Length)
            return IsFlag(text, value);

        var option = span.ToString();
        if (!ProofLangModuleWords.OPTIONS.Contains(option))
            return false;

        return ProofLangModuleWords.FLAGS.Contains(option) ? IsFlag(text, value) : IsCount(text, value);
    }

    #endregion

    #region Tools

    private static bool IsFlag(ProofLangText text, ProofLangToken? value)
    {
        return value is { } token && (text.IsWord(token, TRUE) || text.IsWord(token, FALSE));
    }

    /// <summary>A whole number of decimal digits from 1 to the challenge's ceiling: never 0, which lifts a limit.</summary>
    private static bool IsCount(ProofLangText text, ProofLangToken? value)
    {
        if (value is not { Kind: ProofLangTokenKind.Number } token)
            return false;

        var digits = text.Span(token);
        if (digits.Length is < 1 or > MAX_DIGITS)
            return false;

        foreach (var unit in digits)
        {
            if (!char.IsAsciiDigit(unit))
                return false;
        }

        var count = long.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        return count is >= 1 and <= ProofInputLimits.CHALLENGE_MAX_HEARTBEATS;
    }

    #endregion
}
