using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// One challenge to elaborate alone and export: its key, the profile's header, the challenge and
/// its item's <c>open</c> entries as the sanitizer accepted them, the axiom policy its export
/// carries, where it is written, and the bounds of the run.
/// </summary>
internal sealed class ProofChallengeRequest
{
    #region Constants

    /// <summary>
    /// The wall-clock cap of a challenge's elaboration once the profile is imported: far above what a
    /// statement takes under the profile's budget of 200,000 heartbeats.
    /// </summary>
    public static readonly TimeSpan DEFAULT_HARD_CAP = TimeSpan.FromMinutes(5);

    #endregion

    #region Properties

    /// <summary>The challenge's key (<see cref="ProofChallengeExport.Key"/>).</summary>
    public required string Key { get; init; }

    /// <summary>The profile's imports and namespaces.</summary>
    public required ProofLangHeader Header { get; init; }

    /// <summary>The challenge as the sanitizer accepted it.</summary>
    public required ProofLangChallenge Challenge { get; init; }

    /// <summary>The item's <c>open</c> entries as the sanitizer accepted them, in order.</summary>
    public IReadOnlyList<ProofLangOpen> Open { get; init; } = [];

    /// <summary>The folder the challenge's text, its compiled module and its export are written to: its own.</summary>
    public required string Folder { get; init; }

    /// <summary>The wall-clock cap of the elaboration, from the end of the profile's import (the exporter has its own).</summary>
    public TimeSpan HardCap { get; init; } = DEFAULT_HARD_CAP;

    /// <summary>The cap of the profile's import before the elaboration: the one an item's process has (<see cref="Lean.ProofLeanItem.ImportCap"/>).</summary>
    public TimeSpan ImportCap { get; init; } = ProofPoolOptions.DEFAULT_IMPORT_CAP;

    /// <summary>The memory cap of each process's tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>
    /// The axiom policy of the confirmations the export serves: its axioms are exported beside the
    /// theorem, since the comparator compares each in both exports.
    /// </summary>
    public ProofConfirmPolicy Policy { get; init; } = ProofConfirmPolicy.STANDARD;

    /// <summary>The key the export is made and reused by: the challenge key and the policy (<see cref="ProofConfirmPolicy.ChallengeExportKey"/>).</summary>
    public string ExportKey => Policy.ChallengeExportKey(Key);

    #endregion
}
