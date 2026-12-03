using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The controller's own Lean module, built with the toolchain from the source the assembly carries
/// (<see cref="ProofLeanPrelude"/>). A compiled module is the same bytes on every platform, so what is
/// built here is held to the SHA-256 of the one the build server built: what is pinned is the list of
/// the two files, the source and the compiled module.
/// </summary>
internal sealed class ProofProfilePartModule : ProofProfilePart
{
    #region Constants

    private const long ROOM = 16L << 20;

    #endregion

    #region Fields

    private readonly ProofProfileList m_pinned;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="compiledSha256">The SHA-256 of the compiled module.</param>
    /// <param name="compiledBytes">Its size.</param>
    public ProofProfilePartModule(string compiledSha256, long compiledBytes)
    {
        ArgumentNullException.ThrowIfNull(compiledSha256);

        var source = Encoding.UTF8.GetBytes(ProofLeanPrelude.Source());
        m_pinned = new ProofProfileList(
        [
            new ProofProfileEntry(ProofLangPrelude.MODULE + ".lean", source.Length, Convert.ToHexStringLower(SHA256.HashData(source))),
            new ProofProfileEntry(ProofLangPrelude.MODULE + ".olean", compiledBytes, compiledSha256)
        ]);
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var toolchain = making.Toolchain ?? throw new InvalidOperationException("The module is built with a toolchain.");
        making.Begin(this, ProofProfileStage.Build);
        var run = making.Tools.BuildModule(toolchain, making.Files, token);
        if (!run.Succeeded)
            throw new ProofProfileException(ProofProfileFault.Program, "the controller's Lean module could not be built: " + run.Failure);

        var list = ProofProfileList.Of(making.Files, null, token);
        if (list.Sha256 != m_pinned.Sha256)
        {
            throw new ProofProfileException(ProofProfileFault.Contents, "the controller's Lean module as built here is not the pinned one: "
                + string.Join(", ", list.Entries.Select(entry => $"{entry.Path} {entry.Size} bytes {entry.Sha256}")));
        }

        making.Report.Add(new ProofProfileStepReport { Part = Kind, Stage = ProofProfileStage.Build, Seconds = run.Seconds, Bytes = list.Bytes, Files = list.Entries.Count, PeakMemory = run.PeakMemory });
        return Task.FromResult(list);
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return new ProofProfileNeed(0, ROOM, m_pinned.Bytes);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        // Two small files: read whole every time they are used.
        return ProofProfileList.Of(held.Files, null, CancellationToken.None).Sha256 == Key ? null : "its files are not the ones that were built";
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Module;

    /// <inheritdoc />
    public override string Id => ProofLangPrelude.MODULE;

    /// <inheritdoc />
    public override string Key => m_pinned.Sha256;

    /// <inheritdoc />
    public override int Longest => m_pinned.Longest;

    #endregion
}
