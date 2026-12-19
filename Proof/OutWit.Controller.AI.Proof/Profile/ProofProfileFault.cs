namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Why a profile could not be prepared.
/// </summary>
internal enum ProofProfileFault
{
    /// <summary>Nothing failed.</summary>
    None,

    /// <summary>The preparation was cancelled.</summary>
    Cancelled,

    /// <summary>No toolchain is pinned for this machine's platform.</summary>
    Platform,

    /// <summary>The store's folder is too deep for the programs of this platform.</summary>
    PathTooLong,

    /// <summary>The store's volume has too little free disk.</summary>
    Disk,

    /// <summary>The store's own files could not be read or written.</summary>
    Files,

    /// <summary>An address, or where it redirects to, is not one the controller fetches from.</summary>
    Origin,

    /// <summary>An archive could not be fetched.</summary>
    Fetch,

    /// <summary>What was fetched is not the pinned archive.</summary>
    Digest,

    /// <summary>An archive cannot be unpacked: it is damaged, or it holds what is not unpacked.</summary>
    Archive,

    /// <summary>The unpacked or the built files are not the ones the pins name.</summary>
    Contents,

    /// <summary>A program of the toolchain failed.</summary>
    Program
}
