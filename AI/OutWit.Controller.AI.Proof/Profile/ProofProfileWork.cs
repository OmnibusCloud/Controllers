namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What the programs a profile is prepared for write in a folder of their own, which is no part of the store: the disk it
/// takes is asked for with the store's, before anything is fetched.
/// </summary>
/// <param name="Folder">The folder.</param>
/// <param name="Bytes">The most it takes at a time.</param>
/// <param name="IsBeside">Whether it takes its disk from the same room as the store.</param>
internal sealed record ProofProfileWork(string Folder, long Bytes, bool IsBeside);
