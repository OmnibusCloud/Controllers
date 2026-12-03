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
    Confirm
}
