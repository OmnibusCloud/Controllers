namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The words a preflight refuses a run with, each a rule of the template, the manifest
/// or the options, and the words it warns with. A run that a preflight refuses is not runnable.
/// </summary>
public static class VisionPreflightWords
{
    #region Constants

    /// <summary>The scene's engine is not Cycles, or the inventory does not say (a Render older than 1.24.0).</summary>
    public const string ENGINE_NOT_CYCLES = "engine_not_cycles";

    /// <summary>The scene does not render exactly one view layer.</summary>
    public const string VIEW_LAYERS = "view_layers";

    /// <summary>An object carries a non-zero <c>pass_index</c> the manifest's instances do not list.</summary>
    public const string INDEX_UNMAPPED = VisionRunWords.INDEX_UNMAPPED;

    /// <summary>An instance of the manifest no object carries, or a category no instance names.</summary>
    public const string CATEGORY_UNUSED = "category_unused";

    /// <summary>A driver that is not a simple expression: without autoexec it would silently fail on the node.</summary>
    public const string SCRIPTED_DRIVER = "scripted_driver";

    /// <summary>The resolution is set for one side only, or is over 1,048,576 pixels; or the options leave it to the scene and the scene's, as the inventory says it, is.</summary>
    public const string RESOLUTION = "resolution";

    /// <summary>The frame range is not set, starts before frame 1, ends before it starts, or is over 200,000 frames.</summary>
    public const string FRAMES = "frames";

    /// <summary>The batch size is not 32..64.</summary>
    public const string BATCH_SIZE = "batch_size";

    /// <summary>The samples are not 1..4,096; or the options leave them to the scene and the scene's, as the inventory says them, are not.</summary>
    public const string SAMPLES = "samples";

    /// <summary>The sampling rate is not 0.02..1.</summary>
    public const string SAMPLING_RATE = "sampling_rate";

    /// <summary>The manifest is not a <c>vision-manifest/1</c> (its word: <see cref="VisionManifestWords"/>).</summary>
    public const string MANIFEST_INVALID = "manifest_invalid";

    /// <summary>A warning: two or more objects that are not hidden from renders carry one <c>pass_index</c>, so the dataset labels them as one instance.</summary>
    public const string INDEX_SHARED = "index_shared";

    /// <summary>
    /// A warning: the frames the run renders leave the scene's frame range, as the inventory says it (a rig often
    /// breaks past the range it was built for). Not given when the inventory does not say the range (a Render
    /// before 1.24.0).
    /// </summary>
    public const string FRAMES_OUTSIDE_SCENE = "frames_outside_scene";

    /// <summary>Every refusal, in the order a preflight checks them.</summary>
    public static readonly IReadOnlyList<string> REFUSALS =
    [
        ENGINE_NOT_CYCLES, VIEW_LAYERS, SCRIPTED_DRIVER, MANIFEST_INVALID, INDEX_UNMAPPED, CATEGORY_UNUSED, FRAMES, RESOLUTION, SAMPLES, SAMPLING_RATE,
        BATCH_SIZE
    ];

    /// <summary>Every warning.</summary>
    public static readonly IReadOnlyList<string> WARNINGS = [INDEX_SHARED, FRAMES_OUTSIDE_SCENE];

    #endregion
}
