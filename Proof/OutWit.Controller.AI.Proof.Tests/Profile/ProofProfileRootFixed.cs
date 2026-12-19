using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The store in a folder a test names: what a host with a folder of its own for the store would give
/// in place of the temp storage's.
/// </summary>
/// <param name="folder">The folder.</param>
internal sealed class ProofProfileRootFixed(string folder) : IProofProfileRoot
{
    #region IProofProfileRoot

    /// <inheritdoc />
    public string Folder { get; } = folder;

    #endregion
}
