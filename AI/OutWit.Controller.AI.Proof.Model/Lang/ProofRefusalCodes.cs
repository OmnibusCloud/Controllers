using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The codes a Lean text is refused with (<see cref="ProofRefusalData.Code"/>): fixed strings, a
/// public contract. A text that broke no rule has no refusal; a refusal carries the code of the
/// rule it is about.
/// </summary>
public static class ProofRefusalCodes
{
    #region Constants

    /// <summary>The text has more bytes of UTF-8 than a text of its kind may have.</summary>
    public const string TEXT_TOO_LONG = "text_too_long";

    /// <summary>
    /// The text is no UTF-8 or holds half of a surrogate pair, or holds a character that a reader
    /// cannot see or that changes what a reader sees: a control character other than a line feed
    /// and a carriage return directly before one, a byte order mark, a line or paragraph
    /// separator, a character that turns the direction of text or has no width.
    /// </summary>
    public const string CHARACTER_NOT_ALLOWED = "character_not_allowed";

    /// <summary>
    /// A comment, a string or a name between guillemets is left open; a construct cannot be read
    /// with certainty; an <c>end</c> closes nothing or another name; the text cannot be cut into
    /// commands.
    /// </summary>
    public const string SYNTAX_ERROR = "syntax_error";

    /// <summary>The text holds a command it may not hold, or a word that runs code or changes what later text means.</summary>
    public const string COMMAND_NOT_ALLOWED = "command_not_allowed";

    /// <summary>The text holds an attribute it may not hold.</summary>
    public const string ATTRIBUTE_NOT_ALLOWED = "attribute_not_allowed";

    /// <summary>The text sets an option it may not set.</summary>
    public const string OPTION_NOT_ALLOWED = "option_not_allowed";

    /// <summary>A solution holds more than one declaration.</summary>
    public const string DECLARATION_COUNT = "declaration_count";

    /// <summary>A solution declares another name than its challenge's.</summary>
    public const string NAME_MISMATCH = "name_mismatch";

    /// <summary>A challenge is not of the one shape a challenge has.</summary>
    public const string CHALLENGE_INVALID = "challenge_invalid";

    private static readonly FrozenSet<string> CODES = new[]
    {
        TEXT_TOO_LONG, CHARACTER_NOT_ALLOWED, SYNTAX_ERROR, COMMAND_NOT_ALLOWED, ATTRIBUTE_NOT_ALLOWED, OPTION_NOT_ALLOWED, DECLARATION_COUNT, NAME_MISMATCH, CHALLENGE_INVALID
    }.ToFrozenSet(StringComparer.Ordinal);

    #endregion

    #region Properties

    /// <summary>Every refusal code of a Lean text: a frozen set, which no caller can change, a cast included.</summary>
    public static IReadOnlyCollection<string> All => CODES;

    #endregion
}
