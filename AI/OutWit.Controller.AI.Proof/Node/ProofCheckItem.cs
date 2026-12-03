using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// An item of a package as the node runs it: sanitized and assembled here again, with the code the host
/// used, or refused by it.
/// </summary>
internal sealed class ProofCheckItem
{
    #region Constants

    /// <summary>The library an item of the profile imports.</summary>
    public static readonly IReadOnlyList<string> IMPORTS = ["Mathlib"];

    #endregion

    #region Constructors

    private ProofCheckItem(ProofItemData entry, ProofLangAssembly? assembly, string refusal)
    {
        Entry = entry;
        Assembly = assembly;
        Refusal = refusal;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Sanitizes and assembles an item.
    /// </summary>
    /// <param name="entry">The item as it travelled.</param>
    /// <param name="maxHeartbeats">The run's budget of an item.</param>
    /// <param name="imports">What its text imports before the controller's own module; null: the profile's library (<see cref="IMPORTS"/>).</param>
    /// <returns>The item, or its refusal.</returns>
    public static ProofCheckItem Of(ProofItemData entry, long maxHeartbeats, IReadOnlyList<string>? imports = null)
    {
        var challenge = ProofLangSanitizer.Challenge(entry.Challenge);
        if (!challenge.IsAccepted)
            return new ProofCheckItem(entry, null, challenge.Refusal.Code);

        var solution = ProofLangSanitizer.Solution(challenge.Value, entry.Solution);
        if (!solution.IsAccepted)
            return new ProofCheckItem(entry, null, solution.Refusal.Code);

        var open = new List<ProofLangOpen>();
        foreach (var line in entry.Open)
        {
            var read = ProofLangSanitizer.Open(line);
            if (!read.IsAccepted)
                return new ProofCheckItem(entry, null, read.Refusal.Code);

            open.Add(read.Value);
        }

        var header = new ProofLangHeader { Imports = imports ?? IMPORTS, MaxHeartbeats = maxHeartbeats };
        return new ProofCheckItem(entry, ProofLangAssembler.Assemble(header, solution.Value, open), "") { ImportLines = header.Imports.Count + 1 };
    }

    /// <summary>
    /// The item for Lean.
    /// </summary>
    /// <param name="folder">The folder its own is made in.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="policy">The axioms they permit.</param>
    /// <param name="memoryCap">The memory cap of its process; 0: none of its own.</param>
    /// <returns>The item.</returns>
    /// <exception cref="InvalidOperationException">The item was refused.</exception>
    public ProofLeanItem Lean(string folder, ProofCheckOptionsData options, IReadOnlySet<string> policy, long memoryCap)
    {
        return new ProofLeanItem
        {
            Folder = System.IO.Path.Combine(folder, "item-" + Entry.Index),
            Assembly = Assembly ?? throw new InvalidOperationException("A refused item does not run."),
            ImportLines = ImportLines,
            HardCap = TimeSpan.FromSeconds(options.HardCapSeconds),
            MemoryCap = memoryCap,
            PermittedAxioms = policy,
            AllowNative = options.AllowNative
        };
    }

    #endregion

    #region Properties

    /// <summary>The item as it travelled.</summary>
    public ProofItemData Entry { get; }

    /// <summary>Its text with the lines of its parts; null when it was refused.</summary>
    public ProofLangAssembly? Assembly { get; }

    /// <summary>The refusal's code; empty when it runs.</summary>
    public string Refusal { get; }

    private int ImportLines { get; init; }

    #endregion
}
