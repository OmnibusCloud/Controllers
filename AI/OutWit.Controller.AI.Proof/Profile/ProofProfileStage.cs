namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a preparation does with a part.
/// </summary>
internal enum ProofProfileStage
{
    /// <summary>Waits for another preparation in the same store.</summary>
    Wait,

    /// <summary>Looks whether the part is held and whole.</summary>
    Look,

    /// <summary>Fetches the part's archive.</summary>
    Fetch,

    /// <summary>Unpacks the archive.</summary>
    Unpack,

    /// <summary>Reads every unpacked file and holds it to the list.</summary>
    Verify,

    /// <summary>Builds the part with the toolchain.</summary>
    Build
}
