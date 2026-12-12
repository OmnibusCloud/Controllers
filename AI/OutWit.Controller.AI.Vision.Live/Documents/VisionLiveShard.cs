namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>One shard as <c>dataset.json</c> names it.</summary>
/// <param name="Name">Its positional name (<c>shard-00000</c>).</param>
/// <param name="FirstFrame">Its first frame.</param>
/// <param name="LastFrame">Its last frame.</param>
/// <param name="Images">The images of the dataset it holds.</param>
/// <param name="ImagesFile">Its archive's file.</param>
/// <param name="ImagesSha256">Its archive's SHA-256.</param>
/// <param name="ImagesBytes">Its archive's size.</param>
/// <param name="AnnotationsFile">Its COCO file.</param>
/// <param name="AnnotationsSha256">Its COCO file's SHA-256.</param>
internal sealed record VisionLiveShard(
    string Name,
    int FirstFrame,
    int LastFrame,
    long Images,
    string ImagesFile,
    string ImagesSha256,
    long ImagesBytes,
    string AnnotationsFile,
    string AnnotationsSha256);
