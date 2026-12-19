namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A part the store holds, whole.
/// </summary>
internal sealed class ProofProfileHeld
{
    #region Constants

    /// <summary>The folder of the part's files in the part's own folder.</summary>
    public const string FILES = "files";

    /// <summary>The list of the part's files, beside them.</summary>
    public const string LIST = "files.tsv";

    #endregion

    #region Properties

    /// <summary>The part's own folder: the record, the list, the files.</summary>
    public required string Folder { get; init; }

    /// <summary>What the part is.</summary>
    public required ProofProfileRecord Record { get; init; }

    /// <summary>The part's files.</summary>
    public required ProofProfileList List { get; init; }

    /// <summary>The folder of the part's files.</summary>
    public string Files => Path.Combine(Folder, FILES);

    #endregion
}
