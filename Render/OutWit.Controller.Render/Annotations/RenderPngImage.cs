namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// A frame's PNG after <see cref="RenderPngFilter"/>: its status word, and the filtered bytes when it is
/// <see cref="OutWit.Controller.Render.Model.RenderAnnotationStatus.OK"/>.
/// </summary>
/// <param name="Status">
/// <see cref="OutWit.Controller.Render.Model.RenderAnnotationStatus.OK"/>,
/// <see cref="OutWit.Controller.Render.Model.RenderAnnotationStatus.SIZE_MISMATCH"/> or
/// <see cref="OutWit.Controller.Render.Model.RenderAnnotationStatus.IMAGE_INVALID"/>.
/// </param>
/// <param name="Bytes">The PNG with only the kept chunks; null unless the status is ok.</param>
/// <param name="Dropped">The chunk types dropped, in file order.</param>
/// <param name="Damaged">
/// Whether the file is no whole PNG (it stops in the middle, a chunk's CRC is wrong, bytes follow the end): the
/// node's failure, which another render would not repeat. A whole PNG of another format is not damaged.
/// </param>
internal sealed record RenderPngImage(string Status, byte[]? Bytes, IReadOnlyList<string> Dropped, bool Damaged = false);
