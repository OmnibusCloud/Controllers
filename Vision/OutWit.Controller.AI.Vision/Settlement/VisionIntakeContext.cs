using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// What the reading of a run's fan-outs shares: the blobs, the blob ids every result read so far named (a blob
/// returned a second time, in any round, is a duplicate), and what was read of the answers' blobs.
/// </summary>
internal sealed class VisionIntakeContext
{
    #region Constructors

    /// <summary>Makes the context of one reading of a run.</summary>
    /// <param name="blobs">The blob service.</param>
    public VisionIntakeContext(IWitBlobService blobs)
    {
        Blobs = blobs;
    }

    #endregion

    #region Properties

    /// <summary>The blob service.</summary>
    public IWitBlobService Blobs { get; }

    /// <summary>The blob ids the results read so far named.</summary>
    public HashSet<Guid> Seen { get; } = new();

    /// <summary>What was read of the answers' blobs.</summary>
    public VisionBlobReads Reads { get; } = new();

    #endregion
}
