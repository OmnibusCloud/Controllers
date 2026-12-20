using System.Security.Cryptography;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// One frame's labels from the two files Blender wrote for it: the multilayer EXR (its object index) and
/// the PNG (the image). The row's status is the first of the structural checks the frame fails, in this
/// order: <see cref="RenderAnnotationStatus.SIZE_MISMATCH"/> (the PNG or the EXR's windows are not the
/// task's resolution: the index is then not read), <see cref="RenderAnnotationStatus.INDEX_NOT_INTEGRAL"/>,
/// <see cref="RenderAnnotationStatus.INDEX_OUT_OF_RANGE"/>, <see cref="RenderAnnotationStatus.IMAGE_INVALID"/>,
/// <see cref="RenderAnnotationStatus.LABELS_TOO_LARGE"/> (more than 4,096 objects; a row over 1 MiB is
/// held to it when it is written). A PNG that is not whole (the disk filled up, the write was cut short) is a node
/// fault, as an EXR that is not: another render of the frame would be good. Per non-zero value of an ok frame: the pixel count, the box and the
/// compressed COCO RLE (<see cref="RenderRle"/>). What the file's checks or the reader refuse is a node
/// fault, not a row (<see cref="RenderExrIndexReader"/>).
/// </summary>
internal static class RenderFrameAnnotator
{
    #region Functions

    /// <summary>
    /// A frame's row, and its filtered PNG when the frame is ok.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <param name="exr">The EXR's bytes.</param>
    /// <param name="png">The PNG's bytes.</param>
    /// <returns>The row, and the PNG for the archive (null unless the row is ok).</returns>
    /// <exception cref="RenderAnnotatedFaultException">The PNG is not whole, the EXR was refused, or it has no single float object index channel.</exception>
    public static (RenderAnnotationRow Row, byte[]? Png) Annotate(int frame, int width, int height, byte[] exr, byte[] png)
    {
        var image = RenderPngFilter.Filter(png, width, height);
        if (image.Damaged)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.BLENDER_FAILED);

        if (image.Status == RenderAnnotationStatus.SIZE_MISMATCH)
            return (Unread(frame, width, height), null);

        RenderExrIndex index;
        try
        {
            index = RenderExrIndexReader.Read(exr, width, height);
        }
        catch (RenderExrPreflightException)
        {
            // The only refusal that reaches here: windows that are not the task's resolution.
            return (Unread(frame, width, height), null);
        }

        var scan = Scan(index.Values);
        if (!scan.Integral || scan.OutOfRange)
        {
            return (new RenderAnnotationRow
            {
                Frame = frame,
                Width = width,
                Height = height,
                Status = scan.Integral ? RenderAnnotationStatus.INDEX_OUT_OF_RANGE : RenderAnnotationStatus.INDEX_NOT_INTEGRAL,
                Layer = index.Layer,
                Integral = scan.Integral,
                BackgroundPixels = scan.Background
            }, null);
        }

        var failed = image.Status != RenderAnnotationStatus.OK
            ? image.Status
            : scan.Objects > RenderAnnotationsWriter.MAX_OBJECTS
                ? RenderAnnotationStatus.LABELS_TOO_LARGE
                : null;
        if (failed != null)
        {
            return (new RenderAnnotationRow
            {
                Frame = frame,
                Width = width,
                Height = height,
                Status = failed,
                Layer = index.Layer,
                Integral = true,
                Values = scan.Values,
                BackgroundPixels = scan.Background
            }, null);
        }

        var bytes = image.Bytes!;
        return (new RenderAnnotationRow
        {
            Frame = frame,
            Width = width,
            Height = height,
            Status = RenderAnnotationStatus.OK,
            Layer = index.Layer,
            Image = RenderImageArchive.EntryName(frame),
            ImageSha256 = RenderLabelDigest.Hex(SHA256.HashData(bytes)),
            Integral = true,
            Values = scan.Values,
            BackgroundPixels = scan.Background,
            Objects = RenderRle.Encode(index.Values, width, height)
        }, bytes);
    }

    #endregion

    #region Tools

    private static RenderAnnotationRow Unread(int frame, int width, int height)
    {
        return new RenderAnnotationRow
        {
            Frame = frame,
            Width = width,
            Height = height,
            Status = RenderAnnotationStatus.SIZE_MISMATCH,
            Integral = false
        };
    }

    /// <summary>
    /// One pass over the index: whether every value is a finite integer, whether one lies outside
    /// 0..32,767, the background pixels, the distinct values (when all are in range) and how many are not 0.
    /// </summary>
    private static (bool Integral, bool OutOfRange, long Background, List<int> Values, int Objects) Scan(float[] index)
    {
        var integral = true;
        var outOfRange = false;
        long background = 0;
        var present = new bool[RenderRle.MAX_VALUE + 1];
        foreach (var value in index)
        {
            if (!float.IsFinite(value) || value != MathF.Floor(value))
            {
                integral = false;
                continue;
            }

            if (value < 0 || value > RenderRle.MAX_VALUE)
            {
                outOfRange = true;
                continue;
            }

            var label = (int)value;
            if (label == 0)
                background++;
            present[label] = true;
        }

        var values = new List<int>();
        if (integral && !outOfRange)
        {
            for (var label = 0; label < present.Length; label++)
            {
                if (present[label])
                    values.Add(label);
            }
        }

        var objects = values.Count(label => label != 0);
        return (integral, outOfRange, background, values, objects);
    }

    #endregion
}
