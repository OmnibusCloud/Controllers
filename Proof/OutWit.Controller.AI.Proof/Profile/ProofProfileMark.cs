namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a file of a list is beside its contents.
/// </summary>
internal enum ProofProfileMark
{
    /// <summary>A plain file.</summary>
    None,

    /// <summary>A file its owner may run (Linux, macOS).</summary>
    Program,

    /// <summary>A symbolic link: its contents are the text of its target.</summary>
    Link
}
