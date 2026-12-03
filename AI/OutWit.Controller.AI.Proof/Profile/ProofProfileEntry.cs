namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// One file of a list: its path below the folder, its size, its SHA-256, and what it is.
/// </summary>
/// <param name="Path">The path below the folder, with forward slashes.</param>
/// <param name="Size">The size, in bytes; of a link, that of its target's text.</param>
/// <param name="Sha256">The SHA-256, in lower-case hex; of a link, that of its target's text.</param>
/// <param name="Mark">What the file is.</param>
internal sealed record ProofProfileEntry(string Path, long Size, string Sha256, ProofProfileMark Mark = ProofProfileMark.None);
