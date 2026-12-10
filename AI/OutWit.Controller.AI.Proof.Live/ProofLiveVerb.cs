namespace OutWit.Controller.AI.Proof.Live;

/// <summary>What the tool is asked to do: the first word of its command line.</summary>
internal enum ProofLiveVerb
{
    /// <summary>Runs <c>ProofRuntimeDiagnostics</c>; prints what the server's controller carries and holds the capabilities document to its schema.</summary>
    Diagnostics,

    /// <summary>Runs <c>ProofPrepareProfile</c>; prints one line a machine, counts and states only.</summary>
    Prepare,

    /// <summary>Uploads an item set and runs <c>ProofPreflight</c>.</summary>
    Preflight,

    /// <summary>Uploads an item set, runs <c>ProofRun</c>, downloads and checks its four documents.</summary>
    Run,

    /// <summary>Uploads a manifest, a challenge and a project and runs <c>ProofReplayPreflight</c>.</summary>
    ReplayPreflight,

    /// <summary>Uploads a manifest, a challenge and a project, runs <c>ProofReplay</c>, downloads and checks its four documents.</summary>
    Replay,

    /// <summary>The documents of a run or a replay submitted earlier, by its job's id.</summary>
    Fetch,

    /// <summary>Holds a folder <c>run</c>, <c>replay</c>, <c>fetch</c> or a preflight wrote to what a kit expects of it.</summary>
    Expect
}
