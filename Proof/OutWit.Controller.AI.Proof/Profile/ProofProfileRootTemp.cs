using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The store in the host's temp storage: a fixed folder under its root, so that every package of
/// the process meets the same store. It lives as long as that root's contents do: the client clears
/// the root when its process first uses it, so a node fetches and unpacks the profile once for
/// each life of the client.
/// </summary>
internal sealed class ProofProfileRootTemp : IProofProfileRoot
{
    #region Constants

    /// <summary>The folder's name under the temp storage's root: short, since the paths below it are long.</summary>
    public const string NAME = "proof-store";

    #endregion

    #region Constructors

    /// <summary>
    /// Takes the folder under a host's temp storage.
    /// </summary>
    /// <param name="storage">The host's temp storage.</param>
    /// <exception cref="ArgumentNullException">The storage is null.</exception>
    public ProofProfileRootTemp(IWitTempStorage storage)
        : this((storage ?? throw new ArgumentNullException(nameof(storage))).RootPath)
    {
    }

    /// <summary>
    /// Takes the folder under a temporary folder.
    /// </summary>
    /// <param name="rootPath">The temporary folder: the root of a host's temp storage.</param>
    public ProofProfileRootTemp(string rootPath)
    {
        Folder = Path.Combine(Path.GetFullPath(rootPath), NAME);
    }

    #endregion

    #region IProofProfileRoot

    /// <inheritdoc />
    public string Folder { get; }

    #endregion
}
