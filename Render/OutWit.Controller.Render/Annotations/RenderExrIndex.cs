namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The object index channel of one frame, as <see cref="RenderExrIndexReader"/> read it.
/// </summary>
/// <param name="Layer">The view layer it belongs to: the channel's name before <c>.Object Index.X</c>.</param>
/// <param name="Values">The values, row-major from the top, width × height of them.</param>
internal sealed record RenderExrIndex(string Layer, float[] Values);
