using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// One shard of a dataset (<c>vision-dataset/1</c>): a chunk's frames minus the excluded ones, its
/// images archive (node-made, never repacked) and its COCO file (host-made). Its name is positional.
/// A host-side value: it never travels.
/// </summary>
public sealed class VisionShardData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionShardData other)
            return false;

        return Name.Is(other.Name)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && Images.Is(other.Images)
               && ImagesFile.Is(other.ImagesFile)
               && ImagesSha256.Is(other.ImagesSha256)
               && ImagesBytes.Is(other.ImagesBytes)
               && AnnotationsFile.Is(other.AnnotationsFile)
               && AnnotationsSha256.Is(other.AnnotationsSha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionShardData Clone()
    {
        return new VisionShardData
        {
            Name = Name,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            Images = Images,
            ImagesFile = ImagesFile,
            ImagesSha256 = ImagesSha256,
            ImagesBytes = ImagesBytes,
            AnnotationsFile = AnnotationsFile,
            AnnotationsSha256 = AnnotationsSha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: <c>shard-</c> and the chunk's index in five digits.</summary>
    [ToString]
    public string Name { get; init; } = "";

    /// <summary><c>first_frame</c>: the chunk's first frame.</summary>
    [ToString]
    public int FirstFrame { get; init; }

    /// <summary><c>last_frame</c>: the chunk's last frame.</summary>
    [ToString]
    public int LastFrame { get; init; }

    /// <summary><c>images</c>: the shard's frames, the images its COCO file lists.</summary>
    [ToString]
    public int Images { get; init; }

    /// <summary><c>images_file</c>: the archive's file name in the dataset.</summary>
    public string ImagesFile { get; init; } = "";

    /// <summary><c>images_sha256</c>: the archive's SHA-256.</summary>
    public string ImagesSha256 { get; init; } = "";

    /// <summary><c>images_bytes</c>: the archive's size.</summary>
    public long ImagesBytes { get; init; }

    /// <summary><c>annotations_file</c>: the COCO file's name in the dataset.</summary>
    public string AnnotationsFile { get; init; } = "";

    /// <summary><c>annotations_sha256</c>: the COCO file's SHA-256.</summary>
    public string AnnotationsSha256 { get; init; } = "";

    #endregion
}
