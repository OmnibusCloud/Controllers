namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a node does for a job: the step of a job's plan its progress belongs to.
/// </summary>
internal enum ProofNodeWork
{
    /// <summary>Makes the profile ready, and nothing else.</summary>
    Prepare,

    /// <summary>Checks proofs.</summary>
    Check,

    /// <summary>Exports challenges.</summary>
    Challenges,

    /// <summary>Confirms exports.</summary>
    Confirm,

    /// <summary>Makes a replay profile with Mathlib's own tool.</summary>
    Profile,

    /// <summary>Exports a project's compiled files and checks the export's statement.</summary>
    Export,

    /// <summary>Replays a project's modules.</summary>
    Replay
}
