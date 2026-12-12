namespace OutWit.Controller.AI.Vision.Live;

/// <summary>What the tool is asked to do: the first word of its command line.</summary>
internal enum VisionLiveVerb
{
    /// <summary>Uploads a template and a manifest and runs <c>VisionPreflight</c>.</summary>
    Preflight,

    /// <summary>Uploads a kit, runs <c>VisionPreview</c>, fetches and checks what it made.</summary>
    Preview,

    /// <summary>Uploads a kit, runs <c>VisionDataset</c>, fetches and checks what it made.</summary>
    Dataset,

    /// <summary>What a preview or a dataset submitted earlier made, by its job's id.</summary>
    Fetch,

    /// <summary>Holds a folder of fetched documents to their schemas, to each other, to a kit's expectations.</summary>
    Check,

    /// <summary>Holds a folder's documents and archives to the rule that nothing of a machine is named.</summary>
    Leaks
}
