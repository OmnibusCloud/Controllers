namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Gives the folder the store of toolchains and profiles lives in
/// (<see cref="ProofProfileStore"/>). The folder is the store's alone and the store writes nothing
/// outside it; how long what is in it stays is the folder's matter: the store takes whatever it finds
/// there whole, and prepares what it does not.
/// <para>
/// One folder for every use in a process: the store's own lock keeps two preparations apart, and
/// only where both name the same folder. A host that has a folder to give that outlives the process
/// gives it through a class of its own in this one's place; nothing in the store asks how old
/// the folder is.
/// </para>
/// </summary>
internal interface IProofProfileRoot
{
    #region Properties

    /// <summary>The store's folder, by its full path. It need not exist yet: the store makes it.</summary>
    string Folder { get; }

    #endregion
}
