namespace OutWit.Controller.AI.Vision.Live;

/// <summary>Which images archives of a run the tool downloads (<c>--images</c>).</summary>
internal enum VisionLiveImages
{
    /// <summary>Every shard's archive: the dataset, whole, on this machine; every archive's headers are checked.</summary>
    All,

    /// <summary>Only the archives of the sample whose images are checked: the rest of the dataset stays on the server.</summary>
    Sample,

    /// <summary>No archive: the documents and the COCO files only.</summary>
    None
}
