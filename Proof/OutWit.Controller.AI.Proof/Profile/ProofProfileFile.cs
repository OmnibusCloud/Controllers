namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// One file a walk of a folder met, without reading it.
/// </summary>
/// <param name="Path">The path below the folder, with forward slashes.</param>
/// <param name="Size">The size, in bytes.</param>
/// <param name="IsLink">Whether it is a link, to a file or to a folder.</param>
internal sealed record ProofProfileFile(string Path, long Size, bool IsLink);
