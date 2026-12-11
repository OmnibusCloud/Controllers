namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// One channel of an EXR part's channel list, as <see cref="RenderExrPreflight"/> reads it: its name and its
/// bytes per pixel.
/// </summary>
/// <param name="Name">The channel's full name (<c>ViewLayer.Object Index.X</c>).</param>
/// <param name="Bytes">Its bytes per pixel: 2 for half, 4 for float and uint.</param>
internal sealed record RenderExrPreflightChannel(string Name, int Bytes);
