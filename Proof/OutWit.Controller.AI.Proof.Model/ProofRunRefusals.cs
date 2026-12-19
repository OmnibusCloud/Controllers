using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The codes a run refuses with, and the words of what it could not settle: an item of a
/// <c>check</c> set refused by the set's reader or the sanitizer, the refusals a <c>replay</c>
/// certificate states and where each was found, the results the host refuses, and why a row has
/// no result. The codes of a Lean text are the language layer's (<see cref="ProofRefusalCodes"/>)
/// and those of an export the pre-check's (<see cref="ProofExportCodes"/>); here they stand in the
/// lists a document's contract gives, in its order.
/// </summary>
public static class ProofRunRefusals
{
    #region Constants

    /// <summary>A line that is not one JSON object of valid UTF-8, or gives a field twice.</summary>
    public const string ROW_MALFORMED = "row_malformed";

    /// <summary>A line over 16 MiB.</summary>
    public const string ROW_TOO_LONG = "row_too_long";

    /// <summary>An id that is not 1 to 64 of <c>A-Z a-z 0-9 . _ -</c>.</summary>
    public const string ID_INVALID = "id_invalid";

    /// <summary>An earlier item has the id.</summary>
    public const string ID_DUPLICATE = "id_duplicate";

    /// <summary>A field the item needs is absent.</summary>
    public const string FIELD_MISSING = "field_missing";

    /// <summary>A field of another type, or out of range.</summary>
    public const string FIELD_INVALID = "field_invalid";

    /// <summary>A name that is no field.</summary>
    public const string FIELD_NOT_ALLOWED = "field_not_allowed";

    /// <summary>The item after the 1,000,000th: written as a refused row, and no row after it.</summary>
    public const string TOO_MANY_ITEMS = "too_many_items";

    /// <summary>The line that passes the set's size: written as a refused row, and no row after it.</summary>
    public const string SET_TOO_LARGE = "set_too_large";

    /// <summary>The export's length after decompression is not the manifest's.</summary>
    public const string EXPORT_SIZE_MISMATCH = "export_size_mismatch";

    /// <summary>The export's SHA-256 after decompression is not the manifest's.</summary>
    public const string EXPORT_DIGEST_MISMATCH = "export_digest_mismatch";

    /// <summary>A cap computed from the verified artifacts' sizes before dispatch passes the ceiling.</summary>
    public const string CAP_OVER_CEILING = "cap_over_ceiling";

    /// <summary>Mathlib's cache lacks the revision, or two machines did not agree on its profile's manifest.</summary>
    public const string PROFILE_UNAVAILABLE = ProofResultWords.PROFILE_UNAVAILABLE;

    /// <summary>The challenge does not elaborate on the revision's profile.</summary>
    public const string CHALLENGE_ERROR = ProofResultWords.CHALLENGE_ERROR;

    /// <summary>The copies of the challenge's export made exports of different bytes, and three more did not settle it.</summary>
    public const string CHALLENGE_MISMATCH = "challenge_mismatch";

    /// <summary>Lean cannot load a submitted compiled file that the node took.</summary>
    public const string LOAD_ERROR = "load_error";

    /// <summary>
    /// The node refused the compiled form's archive before any program read it: a name, an entry or a size outside the
    /// rules, a file the manifest does not list or of another digest, or a module the library already holds.
    /// </summary>
    public const string COMPILED_INVALID = "compiled_invalid";

    /// <summary>Where a refusal was found: the pre-check, on the nodes.</summary>
    public const string PRECHECK = "precheck";

    /// <summary>Where a refusal was found: the caps the host computed before dispatch.</summary>
    public const string CAPS = "caps";

    /// <summary>Where a refusal was found: the revision's profile.</summary>
    public const string PROFILE = ProofResultWords.PROFILE;

    /// <summary>Where a refusal was found: the challenge's elaboration and export.</summary>
    public const string CHALLENGE = "challenge";

    /// <summary>Where a refusal was found: the submitted compiled files.</summary>
    public const string FILES = "files";

    /// <summary>A result refused: a ticket the host never gave out.</summary>
    public const string UNKNOWN_TICKET = "unknown_ticket";

    /// <summary>A result refused: a result the host had already.</summary>
    public const string DUPLICATE = "duplicate";

    /// <summary>A result refused: a result that cannot be read.</summary>
    public const string UNREADABLE = "unreadable";

    /// <summary>A result refused: a result no copy could have written, or other digests than its package's.</summary>
    public const string CONTENT = "content";

    /// <summary>A result refused: a result for another package than the one it was bound to.</summary>
    public const string OTHER_PACKAGE = "other_package";

    /// <summary>No result: a node refused an item the host had taken.</summary>
    public const string NODE_REFUSED = "node_refused";

    /// <summary>No result: the job was cancelled.</summary>
    public const string CANCELLED = ProofResultWords.CANCELLED;

    /// <summary>No result: the host could not settle it.</summary>
    public const string HOST_FAULT = "host_fault";

    /// <summary>No result: no accepted answer came back for its package.</summary>
    public const string NO_ANSWER = "no_answer";

    /// <summary>The codes of the sanitizer and the set's reader, items and challenges, in the contract's order.</summary>
    public static readonly IReadOnlyList<string> SANITIZER_CODES =
    [
        ROW_MALFORMED, ROW_TOO_LONG, ID_INVALID, ID_DUPLICATE, FIELD_MISSING, FIELD_INVALID, FIELD_NOT_ALLOWED, ProofRefusalCodes.TEXT_TOO_LONG,
        ProofRefusalCodes.CHARACTER_NOT_ALLOWED, ProofRefusalCodes.SYNTAX_ERROR, ProofRefusalCodes.COMMAND_NOT_ALLOWED, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED,
        ProofRefusalCodes.OPTION_NOT_ALLOWED, ProofRefusalCodes.DECLARATION_COUNT, ProofRefusalCodes.NAME_MISMATCH, ProofRefusalCodes.CHALLENGE_INVALID, TOO_MANY_ITEMS,
        SET_TOO_LARGE
    ];

    /// <summary>The pre-check's codes, in the contract's order.</summary>
    public static readonly IReadOnlyList<string> PRECHECK_CODES =
    [
        ProofExportCodes.META_INVALID, ProofExportCodes.INDEX_INVALID, ProofExportCodes.ENTRY_DUPLICATE, ProofExportCodes.LINE_TOO_LONG, ProofExportCodes.LITERAL_TOO_LONG,
        ProofExportCodes.TERM_TOO_DEEP, ProofExportCodes.JSON_INVALID, ProofExportCodes.THEOREM_MISSING, ProofExportCodes.TOO_LARGE, ProofExportCodes.COMPRESSION_INVALID
    ];

    /// <summary>The refusals a certificate states beside the pre-check's codes, in the contract's order.</summary>
    public static readonly IReadOnlyList<string> CERTIFICATE_CODES =
        [EXPORT_SIZE_MISMATCH, EXPORT_DIGEST_MISMATCH, CAP_OVER_CEILING, PROFILE_UNAVAILABLE, CHALLENGE_ERROR, CHALLENGE_MISMATCH, COMPILED_INVALID, LOAD_ERROR];

    /// <summary>Where a certificate's refusal was found.</summary>
    public static readonly IReadOnlyList<string> PLACES = [PRECHECK, CAPS, PROFILE, CHALLENGE, FILES];

    /// <summary>The results the host refuses.</summary>
    public static readonly IReadOnlyList<string> RESULTS_REFUSED = [UNKNOWN_TICKET, DUPLICATE, UNREADABLE, CONTENT, ProofRunWords.SURPLUS, OTHER_PACKAGE];

    /// <summary>The codes of a <c>check</c> row without a result: what the nodes said last.</summary>
    public static readonly IReadOnlyList<string> NO_RESULT_CODES =
        [.. ProofResultWords.NODE_FAULTS, NODE_REFUSED, CANCELLED, HOST_FAULT, .. RESULTS_REFUSED, NO_ANSWER];

    #endregion

    #region Functions

    /// <summary>Where a certificate's refusal of this code was found: one of <see cref="PLACES"/>.</summary>
    /// <param name="code">A code of <see cref="PRECHECK_CODES"/> or <see cref="CERTIFICATE_CODES"/>.</param>
    /// <returns>The place; empty for a code a certificate does not state.</returns>
    public static string PlaceOf(string code)
    {
        return code switch
        {
            EXPORT_SIZE_MISMATCH or EXPORT_DIGEST_MISMATCH => PRECHECK,
            CAP_OVER_CEILING => CAPS,
            PROFILE_UNAVAILABLE => PROFILE,
            CHALLENGE_ERROR or CHALLENGE_MISMATCH => CHALLENGE,
            COMPILED_INVALID or LOAD_ERROR => FILES,
            _ when PRECHECK_CODES.Contains(code, StringComparer.Ordinal) => PRECHECK,
            _ => ""
        };
    }

    #endregion
}
