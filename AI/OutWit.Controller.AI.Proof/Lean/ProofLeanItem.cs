using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// One assembled item to run through Lean: its text with the lines of its parts, the folder it
/// is written to and Lean runs in, and its caps.
/// </summary>
internal sealed class ProofLeanItem
{
    #region Constants

    /// <summary>The name of the file the text is written to, in the item's folder.</summary>
    public const string FILE_NAME = "item.lean";

    /// <summary>What the wall-clock cap adds to the item's hard cap.</summary>
    public static readonly TimeSpan GRACE = TimeSpan.FromSeconds(5);

    /// <summary>The hard cap of an item when none is given: the default of the <c>check</c> mode.</summary>
    public static readonly TimeSpan DEFAULT_HARD_CAP = TimeSpan.FromSeconds(60);

    /// <summary>The axioms a solution may rest on when the item names none: the three every proof of Mathlib may use.</summary>
    public static readonly IReadOnlySet<string> STANDARD_AXIOMS = new HashSet<string>(StringComparer.Ordinal) { "propext", "Classical.choice", "Quot.sound" };

    #endregion

    #region Properties

    /// <summary>The item's own folder: the text is written there, and Lean runs there with it as its home.</summary>
    public required string Folder { get; init; }

    /// <summary>The text the item became, with the lines of its parts.</summary>
    public required ProofLangAssembly Assembly { get; init; }

    /// <summary>
    /// How many of the header's first lines import modules (the profile's and the controller's
    /// own): an error there means the environment did not load, not that the item failed.
    /// </summary>
    public required int ImportLines { get; init; }

    /// <summary>The item's hard cap; the wall-clock cap is this, <see cref="ImportCap"/> and <see cref="GRACE"/>.</summary>
    public TimeSpan HardCap { get; init; } = DEFAULT_HARD_CAP;

    /// <summary>
    /// What the wall-clock cap gives the profile's import beside the hard cap. None on the fresh path, whose hard cap
    /// holds the import as it holds the item. The run that writes the module of an item a pooled process accepted has
    /// the pool's import cap: the pooled process imported the profile under it, and the item then ran under its hard
    /// cap alone (<see cref="Check.ProofCheckExports.ModuleRun"/>).
    /// </summary>
    public TimeSpan ImportCap { get; init; }

    /// <summary>The memory cap of Lean's process tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The axioms a solution may rest on.</summary>
    public IReadOnlySet<string> PermittedAxioms { get; init; } = STANDARD_AXIOMS;

    /// <summary>Whether a solution may rest on the axioms of native evaluations too, whatever their names (the report says which they are).</summary>
    public bool AllowNative { get; init; }

    #endregion
}
