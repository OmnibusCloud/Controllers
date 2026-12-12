namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>What the COCO files of a run hold of one class, summed over every shard.</summary>
internal sealed class VisionLiveCategoryTotals
{
    #region Constructors

    /// <summary>
    /// Starts a class.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="name">Its name.</param>
    public VisionLiveCategoryTotals(int id, string name)
    {
        Id = id;
        Name = name;
    }

    #endregion

    #region Properties

    /// <summary>The class's id.</summary>
    public int Id { get; }

    /// <summary>The class's name.</summary>
    public string Name { get; }

    /// <summary>Every instance's area (its pixel count).</summary>
    public List<long> Areas { get; } = [];

    /// <summary>The frames that hold at least one instance.</summary>
    public long Frames { get; set; }

    /// <summary>The frames where the class covers more than 90 % of the frame.</summary>
    public long Dominant { get; set; }

    #endregion
}
