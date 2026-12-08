namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// What the frames of a package blob are: the byte its header holds.
/// </summary>
internal enum ProofPackageKind : byte
{
    /// <summary>The items of a <c>check</c> or <c>recheck</c> package (<see cref="Model.ProofItemData"/>).</summary>
    Items = 1,

    /// <summary>The rows of a <c>check</c> or <c>recheck</c> package (<see cref="ProofCheckRowData"/>).</summary>
    Rows = 2,

    /// <summary>The challenges to export (<see cref="ProofChallengeEntryData"/>).</summary>
    Challenges = 3,

    /// <summary>What the challenges came to (<see cref="ProofChallengeRowData"/>).</summary>
    ChallengeRows = 4,

    /// <summary>The confirmations to make (<see cref="ProofConfirmEntryData"/>).</summary>
    Confirmations = 5,

    /// <summary>What the confirmations came to (<see cref="ProofConfirmRowData"/>).</summary>
    ConfirmationRows = 6,

    /// <summary>What the entries of a fan-out came to, as the server keeps it (<see cref="Ledger.ProofLedgerRecordData"/>); it never travels.</summary>
    Records = 7,

    /// <summary>The modules of a compiled form's manifest, in its order (<see cref="Model.Manifest.ProofReplayManifestModuleData"/>).</summary>
    Modules = 8,

    /// <summary>What the replays of a batch of modules came to (<see cref="Replay.ProofModuleRowData"/>).</summary>
    ModuleRows = 9
}
