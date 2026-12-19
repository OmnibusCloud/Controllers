namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// One entry of an images archive, as its central directory names it.
/// </summary>
/// <param name="Name">Its name, <c>images/frame_&lt;frame, 9 digits&gt;.png</c>.</param>
/// <param name="Frame">The frame its name gives.</param>
/// <param name="Offset">Where its local header starts.</param>
/// <param name="Bytes">Its stored size.</param>
/// <param name="Sha256">The SHA-256 of its bytes, lowercase hex.</param>
/// <param name="Chunks">The PNG's chunk types, in file order.</param>
public sealed record VisionArchiveEntry(string Name, int Frame, long Offset, long Bytes, string Sha256, IReadOnlyList<string> Chunks);
