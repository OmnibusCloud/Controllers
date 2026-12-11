using System.Runtime.InteropServices;
using OutWit.Controller.Render.Model;
using TinyEXR;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// Reads the object index of a frame <c>Render.FrameBatch.Annotated</c> rendered: the file is held to
/// <see cref="RenderExrPreflight"/> first, then read whole by TinyEXR.NET with its own limits set from the
/// task (never its default limits, under which a file of a few hundred kilobytes can make the reader
/// allocate gigabytes before it fails), then the one <c>&lt;layer&gt;.Object Index.X</c> channel is taken.
/// A refusal is a fault word (<see cref="RenderAnnotatedFaultException"/>), except a window that is not the
/// task's, which is the row's <see cref="RenderAnnotationStatus.SIZE_MISMATCH"/>
/// (<see cref="RenderExrPreflightException"/> with <see cref="RenderExrPreflightException.WINDOW"/>).
/// </summary>
internal static class RenderExrIndexReader
{
    #region Constants

    /// <summary>
    /// The end of the object index channel's name: Blender 5 writes <c>&lt;layer&gt;.Object Index.X</c>.
    /// </summary>
    public const string INDEX_SUFFIX = ".Object Index.X";

    #endregion

    #region Functions

    /// <summary>
    /// Reads a frame's object index.
    /// </summary>
    /// <param name="file">The EXR's bytes.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <returns>The index.</returns>
    /// <exception cref="RenderExrPreflightException">The windows are not the task's (<see cref="RenderExrPreflightException.WINDOW"/>).</exception>
    /// <exception cref="RenderAnnotatedFaultException">
    /// <see cref="RenderAnnotatedFault.EXR_UNREADABLE"/>: a check or the reader refused the file;
    /// <see cref="RenderAnnotatedFault.INDEX_MISSING"/>: no object index channel, more than one, or one that is not float.
    /// </exception>
    public static RenderExrIndex Read(byte[] file, int width, int height)
    {
        try
        {
            RenderExrPreflight.Check(file, width, height);
        }
        catch (RenderExrPreflightException exception) when (exception.Word != RenderExrPreflightException.WINDOW)
        {
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.EXR_UNREADABLE);
        }

        Image image;
        try
        {
            var result = ExrFile.LoadFromMemory(file, LimitsFor(width, height));
            if (!result.IsSuccess || result.Value is not Image read)
                throw new RenderAnnotatedFaultException(RenderAnnotatedFault.EXR_UNREADABLE);
            image = read;
        }
        catch (RenderAnnotatedFaultException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.EXR_UNREADABLE);
        }

        var found = new List<(string Name, ChannelBuffer Channel)>();
        foreach (var part in image.Parts)
        {
            foreach (var channel in part.GetLevel(0, 0).Channels)
            {
                if (channel.Name.EndsWith(INDEX_SUFFIX, StringComparison.Ordinal))
                    found.Add((channel.Name, channel));
            }
        }

        if (found.Count != 1 || found[0].Channel.PixelType != PixelType.Float)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.INDEX_MISSING);

        var (name, buffer) = found[0];
        var data = buffer.Data;
        var values = MemoryMarshal.Cast<byte, float>(data).ToArray();
        if (values.LongLength != (long)width * height)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.EXR_UNREADABLE);

        return new RenderExrIndex(name[..^INDEX_SUFFIX.Length], values);
    }

    /// <summary>
    /// TinyEXR.NET's own ceilings, set from the task: what the reader is called with.
    /// </summary>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <returns>The reader's options.</returns>
    public static ReaderOptions LimitsFor(int width, int height)
    {
        var bytesPerPixel = (long)RenderExrPreflight.MAX_BYTES_PER_PIXEL;
        var chunk = (int)Math.Min(int.MaxValue, 32L * width * bytesPerPixel);
        return new ReaderOptions(new ReaderLimits(
            maximumHeaderByteCount: RenderExrPreflight.MAX_HEADER_BYTES,
            maximumParts: RenderExrPreflight.MAX_PARTS,
            maximumAttributesPerPart: RenderExrPreflight.MAX_ATTRIBUTES,
            maximumTotalAttributes: RenderExrPreflight.MAX_ATTRIBUTES * RenderExrPreflight.MAX_PARTS,
            maximumChannelsPerPart: RenderExrPreflight.MAX_CHANNELS,
            maximumAttributeByteCount: RenderExrPreflight.MAX_ATTRIBUTE_BYTES,
            maximumTotalAttributeByteCount: RenderExrPreflight.MAX_HEADER_BYTES,
            maximumBlocksPerPart: height,
            maximumTotalBlocks: (long)height * RenderExrPreflight.MAX_PARTS,
            maximumOffsetTableByteCount: 8L * height * RenderExrPreflight.MAX_PARTS,
            maximumDimension: Math.Max(width, height),
            maximumCompressedBlockByteCount: chunk,
            maximumUncompressedBlockByteCount: chunk,
            maximumMaterializedByteCount: RenderExrPreflight.MaxMaterializedBytes(width, height),
            maximumDeepSampleCount: 1,
            maximumFileByteCount: RenderExrPreflight.MaxFileBytes(width, height)));
    }

    #endregion

    #region Properties

    /// <summary>
    /// The reader as a result names it: <c>TinyEXR.NET 1.3.0</c>.
    /// </summary>
    public static string ReaderVersion { get; } = "TinyEXR.NET " + (typeof(ExrFile).Assembly.GetName().Version?.ToString(3) ?? "0.0.0");

    #endregion
}
