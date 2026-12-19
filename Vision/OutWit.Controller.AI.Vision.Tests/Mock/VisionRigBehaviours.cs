namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>What a node of the rig does with a chunk it is given.</summary>
internal static class VisionRigBehaviours
{
    #region Constants

    /// <summary>Renders the chunk's frames of its platform.</summary>
    public const string HONEST = "honest";

    /// <summary>Moves the object of pass index 1 one pixel on every fourth frame, its rows recomputed so that they hold.</summary>
    public const string SHIFTED = "shifted";

    /// <summary>Returns rows without an object for every frame of the chunk, as if nothing were in the scene: a frame without objects is legitimate, so no structural check sees it.</summary>
    public const string EMPTY = "empty";

    /// <summary>Returns the rows and images of the next chunk's frames under its own chunk's name.</summary>
    public const string FOREIGN_ROWS = "foreign_rows";

    /// <summary>Returns an answer that names the next chunk, with that chunk's rows, for its own chunk's task.</summary>
    public const string FOREIGN_NAME = "foreign_name";

    /// <summary>Returns an archive whose entries carry an extra field, which Render never writes.</summary>
    public const string BROKEN_ARCHIVE = "broken_archive";

    /// <summary>Says it could not render the chunk: <c>blender_failed</c>, and no blob.</summary>
    public const string FAULT = "fault";

    /// <summary>Renders the chunk, and its answer is lost on the way back.</summary>
    public const string LOST = "lost";

    /// <summary>Answers the second chunk of its share with a second answer of the first.</summary>
    public const string TWICE = "twice";

    #endregion
}
