using System.Text.Json;
using static OutWit.Controller.AI.Vision.Model.Writing.VisionJsonRead;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>A shard of <c>dataset.json</c> as the validator reads it: a member that is missing or of another kind reads as nothing.</summary>
/// <param name="Name">Its name.</param>
/// <param name="FirstFrame">Its first frame.</param>
/// <param name="LastFrame">Its last frame.</param>
/// <param name="Images">The images it holds.</param>
/// <param name="ImagesFile">Its archive's file name.</param>
/// <param name="ImagesBytes">Its archive's bytes.</param>
/// <param name="AnnotationsFile">Its COCO file's name.</param>
internal sealed record VisionDocumentsValidatorShard(string Name, int FirstFrame, int LastFrame, long Images, string ImagesFile, long ImagesBytes, string AnnotationsFile)
{
    #region Functions

    /// <summary>Reads a shard.</summary>
    /// <param name="shard">The shard's value.</param>
    /// <returns>The shard.</returns>
    public static VisionDocumentsValidatorShard Of(JsonElement shard)
    {
        return new VisionDocumentsValidatorShard(Text(shard, "name"), (int)Number(shard, "first_frame"), (int)Number(shard, "last_frame"), Number(shard, "images"),
            Text(shard, "images_file"), Number(shard, "images_bytes"), Text(shard, "annotations_file"));
    }

    #endregion
}
