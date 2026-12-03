namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The bounds of what a lab sends that neither the language layer (<see cref="Lang.ProofLangLimits"/>)
/// nor the pre-check (<see cref="Export.ProofExportLimits"/>) holds: the size of a <c>check</c> item
/// set and of its lines, the length of an item's id and tags and how many namespaces it opens, the
/// shape of a <c>replay</c>'s challenge and compiled form, and the Lean options a challenge may set.
/// The schemas of the inputs and the capabilities document state these numbers; the readers of the
/// inputs hold a lab to them.
/// </summary>
public static class ProofInputLimits
{
    #region Constants

    /// <summary>The most items of a <c>check</c> set: the item after this one is refused, and the set is cut there.</summary>
    public const int ITEMS = 1_000_000;

    /// <summary>The most bytes of one line of a <c>check</c> set, its line end not counted: 16 MiB.</summary>
    public const int ITEM_LINE_BYTES = 16 * 1024 * 1024;

    /// <summary>
    /// The most bytes of a <c>check</c> set, every byte counted: 4 GiB. The line inside which the set
    /// passes it is refused, and the set is cut there. A run's host reads the set whole several times and
    /// holds every text to the language layer each time; 4 GiB is a million items of 4 KiB each.
    /// </summary>
    public const long ITEM_SET_BYTES = 4L * 1024 * 1024 * 1024;

    /// <summary>The most characters of an item's id.</summary>
    public const int ID_CHARACTERS = 64;

    /// <summary>The most entries of the namespaces an item opens.</summary>
    public const int OPEN_ENTRIES = 16;

    /// <summary>The most characters of an item's tags.</summary>
    public const int TAGS_CHARACTERS = 256;

    /// <summary>The most modules of a <c>replay</c>'s challenge.</summary>
    public const int CHALLENGE_MODULES = 16;

    /// <summary>The most heartbeats a challenge's options may give its elaboration.</summary>
    public const long CHALLENGE_MAX_HEARTBEATS = 10_000_000;

    /// <summary>The most KB of Lean's thread stack a challenge may ask for.</summary>
    public const long THREAD_STACK_KB = 1_048_576;

    /// <summary>The most modules of a compiled form.</summary>
    public const int COMPILED_MODULES = 20_000;

    /// <summary>The most bytes of a compiled form's archive: 16 GiB.</summary>
    public const long COMPILED_BYTES = 16L * 1024 * 1024 * 1024;

    /// <summary>The Lean options a <c>replay</c>'s challenge may set, as Lean names them.</summary>
    public static readonly IReadOnlyList<string> CHALLENGE_OPTIONS =
        ["autoImplicit", "relaxedAutoImplicit", "maxHeartbeats", "maxSynthPendingDepth", "maxRecDepth", "synthInstance.maxHeartbeats"];

    #endregion
}
