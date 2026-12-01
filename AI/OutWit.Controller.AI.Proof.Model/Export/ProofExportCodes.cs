using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The words of the pre-check's verdict (<see cref="ProofExportCheckData.Verdict"/>): fixed
/// strings, a public contract. An export that broke no rule is <see cref="ACCEPTED"/>; any other
/// verdict is the code of the first rule the export broke.
/// </summary>
public static class ProofExportCodes
{
    #region Constants

    /// <summary>The verdict of an export that broke no rule. Not a refusal code.</summary>
    public const string ACCEPTED = "accepted";

    /// <summary>The first line is not the meta object the format gives it: its exporter, a format of the line 3.1, the Lean version and git hash the caller expects.</summary>
    public const string META_INVALID = "meta_invalid";

    /// <summary>A name, a level or an expression is bound out of order or twice, or used before it is bound.</summary>
    public const string INDEX_INVALID = "index_invalid";

    /// <summary>An entry repeats an earlier one, or a constant is declared twice.</summary>
    public const string ENTRY_DUPLICATE = "entry_duplicate";

    /// <summary>A line is longer than a line may be.</summary>
    public const string LINE_TOO_LONG = "line_too_long";

    /// <summary>A number literal has more digits than a literal may have.</summary>
    public const string LITERAL_TOO_LONG = "literal_too_long";

    /// <summary>A term is deeper than a term may be.</summary>
    public const string TERM_TOO_DEEP = "term_too_deep";

    /// <summary>
    /// A line is not one JSON object of a kind the format has, with the format's keys in the
    /// exporter's order and no other; or it nests too deep, holds a number out of range, holds a
    /// blank outside a string, or is a metadata node, which an export is made without.
    /// </summary>
    public const string JSON_INVALID = "json_invalid";

    /// <summary>A theorem the caller expects is not declared in the export as a theorem.</summary>
    public const string THEOREM_MISSING = "theorem_missing";

    /// <summary>The export has more bytes or lines than an export may have, or its compressed form more bytes than the caller states.</summary>
    public const string TOO_LARGE = "too_large";

    /// <summary>
    /// The compressed form cannot be decompressed to its end: it is not zstd, is damaged, ends
    /// inside a frame, or asks for a window above the limit. Only an export that is read from its
    /// compressed form can be refused with it.
    /// </summary>
    public const string COMPRESSION_INVALID = "compression_invalid";

    private static readonly FrozenSet<string> CODES = new[]
    {
        META_INVALID, INDEX_INVALID, ENTRY_DUPLICATE, LINE_TOO_LONG, LITERAL_TOO_LONG, TERM_TOO_DEEP, JSON_INVALID, THEOREM_MISSING, TOO_LARGE, COMPRESSION_INVALID
    }.ToFrozenSet(StringComparer.Ordinal);

    #endregion

    #region Properties

    /// <summary>Every refusal code: a frozen set, which no caller can change, a cast included.</summary>
    public static IReadOnlyCollection<string> All => CODES;

    #endregion
}
