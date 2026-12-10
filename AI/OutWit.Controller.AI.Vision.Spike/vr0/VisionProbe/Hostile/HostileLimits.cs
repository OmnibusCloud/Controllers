using TinyEXR;

namespace OutWit.Controller.AI.Vision.Spike.Hostile;

/// <summary>
/// TinyEXR.NET's own ceilings, set from the task: what R-4 passes to the reader.
/// </summary>
internal static class HostileLimits
{
    #region Functions

    public static ReaderOptions ForTask(int width, int height)
    {
        var bytesPerPixel = (long)ExrPreflight.MAX_BYTES_PER_PIXEL;
        var chunk = (int)Math.Min(int.MaxValue, 32L * width * bytesPerPixel);
        return new ReaderOptions(new ReaderLimits(
            maximumHeaderByteCount: ExrPreflight.MAX_HEADER_BYTES,
            maximumParts: ExrPreflight.MAX_PARTS,
            maximumAttributesPerPart: ExrPreflight.MAX_ATTRIBUTES,
            maximumTotalAttributes: ExrPreflight.MAX_ATTRIBUTES * ExrPreflight.MAX_PARTS,
            maximumChannelsPerPart: ExrPreflight.MAX_CHANNELS,
            maximumAttributeByteCount: ExrPreflight.MAX_ATTRIBUTE_BYTES,
            maximumTotalAttributeByteCount: ExrPreflight.MAX_HEADER_BYTES,
            maximumBlocksPerPart: height,
            maximumTotalBlocks: (long)height * ExrPreflight.MAX_PARTS,
            maximumOffsetTableByteCount: 8L * height * ExrPreflight.MAX_PARTS,
            maximumDimension: Math.Max(width, height),
            maximumCompressedBlockByteCount: chunk,
            maximumUncompressedBlockByteCount: chunk,
            maximumMaterializedByteCount: ExrPreflight.MaxMaterializedBytes(width, height),
            maximumDeepSampleCount: 1,
            maximumFileByteCount: ExrPreflight.MaxFileBytes(width, height)));
    }

    #endregion
}
