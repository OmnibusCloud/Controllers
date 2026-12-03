using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A part of one small file, for the tests of the store.
/// </summary>
/// <param name="name">The part's name: another one is another part.</param>
internal sealed class ProofProfilePartFake(string name) : ProofProfilePart
{
    #region Functions

    /// <summary>Makes the part's file in a folder of the store.</summary>
    /// <param name="staged">The folder.</param>
    /// <returns>The list of its files.</returns>
    public Task<ProofProfileList> MakeAsync(string staged)
    {
        Directory.CreateDirectory(Path.Combine(staged, ProofProfileHeld.FILES, "bin"));
        File.WriteAllText(Path.Combine(staged, ProofProfileHeld.FILES, "bin", "file"), "contents of " + name);
        return Task.FromResult(ProofProfileList.Of(Path.Combine(staged, ProofProfileHeld.FILES), null, CancellationToken.None));
    }

    /// <inheritdoc />
    public override Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        return MakeAsync(making.Staged);
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return new ProofProfileNeed(0, 0, 0);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Toolchain;

    /// <inheritdoc />
    public override string Id => "id of " + name;

    /// <inheritdoc />
    public override string Key => ProofProfileSample.Digest([(byte)name[0]]);

    /// <inheritdoc />
    public override int Longest => 8;

    #endregion
}
