namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>What the check of a run's folder came to.</summary>
internal sealed class VisionLiveFolderVerdict
{
    #region Properties

    /// <summary>The documents of the run that are not in the folder.</summary>
    public List<string> Missing { get; } = [];

    /// <summary>The files that do not hold to their schemas.</summary>
    public List<string> Invalid { get; } = [];

    /// <summary>What the documents, the COCO files and the archives do not hold to, each with its rule.</summary>
    public List<VisionLiveViolation> Violations { get; } = [];

    /// <summary>The places where a document or an archive holds a name, a node's id, a path or a time of a machine.</summary>
    public List<string> Leaks { get; } = [];

    /// <summary>What the Python step found; empty when it found nothing or was not run.</summary>
    public List<string> PythonFailures { get; } = [];

    /// <summary>Whether the Python step ran.</summary>
    public bool PythonRan { get; set; }

    /// <summary>The COCO files pycocotools loaded and their annotations.</summary>
    public (long Files, long Annotations) Python { get; set; }

    /// <summary>The COCO files read and their annotations.</summary>
    public (int Files, long Annotations) Coco { get; set; }

    /// <summary>The archives in the folder, the shards in all, the archives checked whole, and their bytes.</summary>
    public (int Present, int Shards, int Whole, long Bytes) Archives { get; set; }

    /// <summary>Whether every document is there, holds to its schema and to the others, and every COCO file and archive holds.</summary>
    public bool Holds => Missing.Count == 0 && Invalid.Count == 0 && Violations.Count == 0 && PythonFailures.Count == 0;

    #endregion
}
