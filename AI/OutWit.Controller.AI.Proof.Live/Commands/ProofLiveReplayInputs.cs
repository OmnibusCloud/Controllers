namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// The three files a replay and its preflight are given, uploaded in their order: the manifest, the
/// challenge, the project.
/// </summary>
internal static class ProofLiveReplayInputs
{
    #region Functions

    /// <summary>
    /// Uploads the three files.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    /// <param name="manifest">The manifest.</param>
    /// <param name="challenge">The challenge.</param>
    /// <param name="project">The project.</param>
    /// <param name="ct">Cancels the uploads.</param>
    /// <returns>The three blobs.</returns>
    public static async Task<(Guid Manifest, Guid Challenge, Guid Project)> UploadAsync(ProofLiveSession session, string manifest, string challenge, string project, CancellationToken ct)
    {
        var manifestBlob = await ProofLiveInput.UploadAsync(session, "manifest", manifest, ct);
        var challengeBlob = await ProofLiveInput.UploadAsync(session, "challenge", challenge, ct);
        var projectBlob = await ProofLiveInput.UploadAsync(session, "project", project, ct);
        return (manifestBlob, challengeBlob, projectBlob);
    }

    #endregion
}
