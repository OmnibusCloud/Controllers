namespace OutWit.Controller.AI.Vision.Spike.Hostile;

/// <summary>
/// One channel of a part's channel list: its name and its bytes per pixel.
/// </summary>
internal sealed record ExrPreflightChannel(string Name, int Bytes);
