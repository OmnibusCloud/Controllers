namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// One way to read the channels of an EXR file.
/// </summary>
internal interface IExrChannelReader
{
    /// <summary>
    /// Reads a file and returns the channels whose names end with one of <paramref name="suffixes"/>.
    /// </summary>
    /// <param name="path">The EXR file.</param>
    /// <param name="suffixes">The ends of the channel names wanted, e.g. ".Object Index.X".</param>
    /// <returns>What was read.</returns>
    /// <exception cref="InvalidOperationException">The reader could not read the file.</exception>
    ExrChannelSet Read(string path, IReadOnlyList<string> suffixes);

    /// <summary>
    /// The reader's name in the results.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// What the reader is: its package or library and version.
    /// </summary>
    string Describe { get; }
}
