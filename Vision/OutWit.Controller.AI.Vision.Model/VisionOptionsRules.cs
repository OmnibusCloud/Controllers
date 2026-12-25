namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The defaults and the ranges of a run's options (<see cref="VisionOptionsData"/>), and what is
/// done with them: saying which are out of range, each with its word, and resolving them as a run uses
/// them. An option is named as the job document names it (<c>batchSize</c>, ...).
/// </summary>
public static class VisionOptionsRules
{
    #region Constants

    /// <summary>
    /// The most frames a run. A server sends a machine its whole share in one message and refuses one above 16 MiB; a frame
    /// takes about 110 bytes of it, and on an uneven fleet one machine's share may be almost every frame. Below
    /// Render's own split limit of 200,000.
    /// </summary>
    public const int MAX_FRAMES = 100_000;

    /// <summary>The most pixels a frame, any aspect: 64 RGB frames stay within a 256 MiB shard whatever their content.</summary>
    public const int MAX_PIXELS = 1_048_576;

    /// <summary>The most Cycles samples.</summary>
    public const int MAX_SAMPLES = 4_096;

    /// <summary>The least sampling rate a dataset may ask for: 2 %.</summary>
    public const double MIN_SAMPLING_RATE = 0.02;

    /// <summary>The greatest sampling rate: every chunk rendered twice.</summary>
    public const double MAX_SAMPLING_RATE = 1;

    /// <summary>The sampling rate of a new instance of the options: one chunk in twenty rendered twice (one at least).</summary>
    public const double DEFAULT_SAMPLING_RATE = 0.05;

    /// <summary>The least frames a chunk of a dataset.</summary>
    public const int MIN_BATCH_SIZE = 32;

    /// <summary>The most frames a chunk of a dataset.</summary>
    public const int MAX_BATCH_SIZE = 64;

    /// <summary>The frames from which a run's chunks are <see cref="MAX_BATCH_SIZE"/> by default.</summary>
    public const int LARGE_RUN_FRAMES = 6_400;

    /// <summary>
    /// The most frames times labelled objects a run. The host keeps the index and the pixels of every object of every
    /// frame until the documents are written, about 14 bytes each in one blob, and a blob is written from one array,
    /// which holds 2 GiB: a run above this would fail after everything was rendered.
    /// </summary>
    public const long MAX_FRAME_OBJECTS = 140_000_000;

    /// <summary>The frames a preview renders, from the first of the range.</summary>
    public const int PREVIEW_FRAMES = 32;

    /// <summary>The frames a chunk of a preview.</summary>
    public const int PREVIEW_BATCH_SIZE = 8;

    /// <summary>The resolution the bound of a preflight's bytes takes when the options leave it to the scene and the inventory does not say the scene's (a Render before 1.24.0): the most a frame may have.</summary>
    public const int UNKNOWN_SIDE = 1024;

    // The platform's own allowance for a share that is a whole number of chunks but for rounding.
    private const double SHARE_ROUNDING_TOLERANCE = 1E-09;

    #endregion

    #region Functions

    /// <summary>
    /// Says which options are out of range: one refusal an option, its word and a sentence. Options that are not a
    /// preview's (<see cref="VisionOptionsData.Preview"/> off) are a dataset's: a sampling rate of 0.02..1, and chunks
    /// of 32..64 frames, never the preview's 8. A preview's are held to the shape <see cref="Preview"/> gives them: 1
    /// to 32 frames, chunks of 8, a sampling rate of 0.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The refusals, in the order of <see cref="VisionPreflightWords.REFUSALS"/>; none when every option is in range.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static IReadOnlyList<VisionRefusalData> Check(VisionOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var refusals = new List<VisionRefusalData>();
        var frames = (long)options.LastFrame - options.FirstFrame + 1;
        if (options.FirstFrame < 1 || options.LastFrame < options.FirstFrame || frames > MAX_FRAMES)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.FRAMES, $"'firstFrame' and 'lastFrame' must name 1 to {MAX_FRAMES} frames from frame 1 on"));
        else if (options.Preview && frames > PREVIEW_FRAMES)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.FRAMES, $"a preview renders 1 to {PREVIEW_FRAMES} frames"));

        var unset = options.ResolutionX == 0 && options.ResolutionY == 0;
        if (!unset && (options.ResolutionX <= 0 || options.ResolutionY <= 0 || (long)options.ResolutionX * options.ResolutionY > MAX_PIXELS))
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.RESOLUTION, $"'resolutionX' and 'resolutionY' must be set together, at most {MAX_PIXELS} pixels"));

        if (options.Samples is < 0 or > MAX_SAMPLES)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.SAMPLES, $"'samples' must be between 1 and {MAX_SAMPLES}"));

        if (options.Preview)
        {
            // Written so that a value that is no number at all is not 0 either.
            if (!(options.SamplingRate == 0))
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.SAMPLING_RATE, "a preview renders no copies: its 'samplingRate' is 0"));

            if (options.BatchSize != PREVIEW_BATCH_SIZE)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.BATCH_SIZE, $"a preview's chunks are {PREVIEW_BATCH_SIZE} frames: its 'batchSize' is {PREVIEW_BATCH_SIZE}"));

            return refusals;
        }

        // Written so that a value that is no number at all is out of range too.
        if (!(options.SamplingRate >= MIN_SAMPLING_RATE && options.SamplingRate <= MAX_SAMPLING_RATE))
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.SAMPLING_RATE, $"'samplingRate' must be between {MIN_SAMPLING_RATE} and {MAX_SAMPLING_RATE}"));

        if (options.BatchSize != 0 && options.BatchSize is < MIN_BATCH_SIZE or > MAX_BATCH_SIZE)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.BATCH_SIZE, $"'batchSize' must be between {MIN_BATCH_SIZE} and {MAX_BATCH_SIZE}"));

        return refusals;
    }

    /// <summary>
    /// The options as a run uses them: a dataset's batch size filled in (64 for a run of 6,400 frames or more,
    /// else 32); a preview's as they are (<see cref="Preview"/> made them). A resolution and samples left at 0
    /// stay there: the scene's, which Render reads on the node (the preflight resolves them from the template's
    /// inventory, <see cref="VisionPreflightRules"/>). Nothing is checked here (<see cref="Check"/> does that).
    /// </summary>
    /// <param name="options">The options as given.</param>
    /// <returns>A copy with the defaults in place of what was not set.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static VisionOptionsData Resolve(VisionOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var resolved = options.Clone();
        if (!resolved.Preview && resolved.BatchSize == 0)
            resolved.BatchSize = Frames(resolved) >= LARGE_RUN_FRAMES ? MAX_BATCH_SIZE : MIN_BATCH_SIZE;

        return resolved;
    }

    /// <summary>
    /// The options of a preview of a run, as <c>Vision.Preview</c> makes them: the first <see cref="PREVIEW_FRAMES"/>
    /// frames of the run's range in chunks of <see cref="PREVIEW_BATCH_SIZE"/>, a sampling rate of 0 (no copies), and
    /// <see cref="VisionOptionsData.Preview"/> set; the resolution, the samples and the denoiser are the run's. A range
    /// that names no run is left as it is, for <see cref="Check"/> to refuse. Nothing is checked here.
    /// </summary>
    /// <param name="options">The run's options.</param>
    /// <returns>A copy shaped as a preview.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static VisionOptionsData Preview(VisionOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var preview = options.Clone();
        var frames = (long)preview.LastFrame - preview.FirstFrame + 1;
        if (preview.FirstFrame >= 1 && frames >= 1 && frames <= MAX_FRAMES)
            preview.LastFrame = (int)Math.Min(preview.LastFrame, (long)preview.FirstFrame + PREVIEW_FRAMES - 1);

        preview.BatchSize = PREVIEW_BATCH_SIZE;
        preview.SamplingRate = 0;
        preview.Preview = true;
        return preview;
    }

    /// <summary>
    /// The frames of a range; 0 when the range is empty.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The frames.</returns>
    public static int Frames(VisionOptionsData options)
    {
        var frames = (long)options.LastFrame - options.FirstFrame + 1;
        return options.FirstFrame < 1 || frames <= 0 ? 0 : (int)Math.Min(frames, int.MaxValue);
    }

    /// <summary>
    /// The chunks a run's frames are cut into: Render's split, chunks of the batch size and a last one of
    /// the rest. A chunk is a shard.
    /// </summary>
    /// <param name="frames">The frames.</param>
    /// <param name="batchSize">The frames a chunk.</param>
    /// <returns>The chunks.</returns>
    public static int Chunks(int frames, int batchSize)
    {
        return frames <= 0 || batchSize <= 0 ? 0 : (int)(((long)frames + batchSize - 1) / batchSize);
    }

    /// <summary>
    /// How many chunks a rate asks to be rendered twice: the share rounded up to a whole chunk, one at
    /// least for any rate above 0 (the rule <c>Grid.Replicas</c> selects by).
    /// </summary>
    /// <param name="chunks">The chunks.</param>
    /// <param name="rate">The sampling rate.</param>
    /// <returns>The chunks asked for twice; 0 for a rate of 0 or no chunks.</returns>
    public static int Copied(int chunks, double rate)
    {
        if (chunks <= 0 || !(rate > 0))
            return 0;

        var selected = (int)Math.Ceiling(chunks * Math.Min(rate, 1.0) - SHARE_ROUNDING_TOLERANCE);
        return Math.Clamp(selected, 1, chunks);
    }

    /// <summary>
    /// The upper bound of what a run's images take on the server: <see cref="BytesUpperBound"/> with the chunks the
    /// sampling rate asks to be rendered twice. A repair, a recheck or a dispute round adds to it.
    /// </summary>
    /// <param name="options">The options as resolved.</param>
    /// <returns>The bound; 0 when the range is empty.</returns>
    public static long StorageUpperBound(VisionOptionsData options)
    {
        var chunks = Chunks(Frames(options), Math.Max(options.BatchSize, 1));
        return chunks == 0 ? 0 : (long)Math.Ceiling((double)BytesUpperBound(options) * (chunks + Copied(chunks, options.SamplingRate)) / chunks);
    }

    /// <summary>
    /// The upper bound of a run's images in bytes: every frame's PNG with its pixels stored uncompressed
    /// (a deflate stream of stored blocks, as a deflater writes at its worst), in 8 KiB image data
    /// chunks, with the header, the end and the four colour chunks Render keeps, each in an archive entry
    /// with a ten-digit name, and an end record a chunk. A bound, never an estimate: Blender compresses.
    /// A resolution still left to the scene (0: the inventory did not say the scene's) is taken at the
    /// most a frame may have.
    /// </summary>
    /// <param name="options">The options as resolved.</param>
    /// <returns>The bound; 0 when the range is empty.</returns>
    public static long BytesUpperBound(VisionOptionsData options)
    {
        var frames = Frames(options);
        if (frames == 0)
            return 0;

        var width = options.ResolutionX > 0 ? options.ResolutionX : UNKNOWN_SIDE;
        var height = options.ResolutionY > 0 ? options.ResolutionY : UNKNOWN_SIDE;
        var raw = (long)height * ((long)width * 3 + 1);
        var deflate = raw + 5 * ((raw + 65534) / 65535) + 6;
        var data = deflate + 12 * ((deflate + 8191) / 8192);
        var png = 8 + 25 + data + 12 + 13 + 16 + 44 + 21;
        var entry = png + 30 + 46 + 2 * 27;
        var chunks = Chunks(frames, Math.Max(options.BatchSize, 1));
        return frames * entry + chunks * 22L;
    }

    #endregion
}
