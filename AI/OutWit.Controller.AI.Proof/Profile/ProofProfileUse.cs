namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a profile is prepared for: which of its parts are needed.
/// </summary>
internal enum ProofProfileUse
{
    /// <summary>Items and challenges are elaborated and exported: every part.</summary>
    Check,

    /// <summary>Two exports are judged: the toolchain and the program its comparator asks. No library, so a machine that cannot hold one can do it.</summary>
    Confirm
}
