using MemoryPack;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Model;

/// <summary>
/// The options of a run: their ranges, each out-of-range option refused with its word; their
/// resolution (the batch size by the frames); a preview's, told by its flag and held to its shape (32
/// frames at most, in chunks of 8, with no copies), and a dataset's, which never take the preview's batch;
/// the chunks, the copies a rate asks for (Grid's rule) and the upper bound of the images' bytes.
/// </summary>
[TestFixture]
public sealed class VisionOptionsRulesTests
{
    #region Check Tests

    [Test]
    public void OptionsInRangeAreNotRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionOptionsRules.Check(Options()), Is.Empty);
            Assert.That(VisionOptionsRules.Check(Options(options => { options.ResolutionX = 1024; options.ResolutionY = 1024; options.Samples = 4096; options.BatchSize = 64; options.SamplingRate = 1; })), Is.Empty);
            Assert.That(VisionOptionsRules.Check(Options(options => options.LastFrame = 100_000)), Is.Empty, "100,000 frames");
            Assert.That(new VisionOptionsData().SamplingRate, Is.EqualTo(0.05), "a new instance holds the default rate");
        });
    }

    [Test]
    public void EachOptionOutOfRangeHasItsWordTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(new VisionOptionsData()), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "no range");
            Assert.That(Words(Options(options => options.FirstFrame = 0)), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }));
            Assert.That(Words(Options(options => options.LastFrame = 100_001)), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "100,001 frames");
            Assert.That(Words(Options(options => { options.FirstFrame = 10; options.LastFrame = 9; })), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }));
            Assert.That(Words(Options(options => options.ResolutionX = 640)), Is.EqualTo(new[] { VisionPreflightWords.RESOLUTION }), "one side only");
            Assert.That(Words(Options(options => { options.ResolutionX = 1025; options.ResolutionY = 1024; })), Is.EqualTo(new[] { VisionPreflightWords.RESOLUTION }));
            Assert.That(Words(Options(options => options.Samples = 4097)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLES }));
            Assert.That(Words(Options(options => options.SamplingRate = 0.01)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLING_RATE }));
            Assert.That(Words(Options(options => options.SamplingRate = double.NaN)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLING_RATE }));
            Assert.That(Words(Options(options => options.BatchSize = 16)), Is.EqualTo(new[] { VisionPreflightWords.BATCH_SIZE }));
            Assert.That(VisionOptionsRules.Check(VisionOptionsRules.Preview(Options(options => { options.BatchSize = 16; options.SamplingRate = 0.01; }))), Is.Empty,
                "a preview's batch and rate are its own");
        });
    }

    #endregion

    #region Resolve Tests

    [Test]
    public void TheBatchSizeFollowsTheFramesTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionOptionsRules.Resolve(Options(options => options.LastFrame = 6_399)).BatchSize, Is.EqualTo(32));
            Assert.That(VisionOptionsRules.Resolve(Options(options => options.LastFrame = 6_400)).BatchSize, Is.EqualTo(64));
            Assert.That(VisionOptionsRules.Resolve(Options(options => options.BatchSize = 48)).BatchSize, Is.EqualTo(48), "as asked");
            Assert.That(VisionOptionsRules.Resolve(Options()).ResolutionX, Is.Zero, "the scene's, read on the node");
        });
    }

    [Test]
    public void APreviewIsThirtyTwoFramesInChunksOfEightWithoutCopiesTest()
    {
        var run = Options(options => { options.FirstFrame = 101; options.LastFrame = 5_000; options.ResolutionX = 64; options.ResolutionY = 48; options.Samples = 16; });
        var preview = VisionOptionsRules.Preview(run);

        Assert.Multiple(() =>
        {
            Assert.That(preview.Preview, Is.True, "flagged as a preview's");
            Assert.That(run.Preview, Is.False, "the run's own options are left as they are");
            Assert.That((preview.FirstFrame, preview.LastFrame), Is.EqualTo((101, 132)));
            Assert.That(preview.BatchSize, Is.EqualTo(8));
            Assert.That(preview.SamplingRate, Is.Zero);
            Assert.That((preview.ResolutionX, preview.ResolutionY, preview.Samples), Is.EqualTo((64, 48, 16)), "the run's");
            Assert.That(VisionOptionsRules.Chunks(VisionOptionsRules.Frames(preview), preview.BatchSize), Is.EqualTo(4));
            Assert.That(VisionOptionsRules.Check(preview), Is.Empty);
            Assert.That(VisionOptionsRules.Resolve(preview).Is(preview), Is.True, "a preview's options resolve to themselves");
            Assert.That(VisionOptionsRules.Preview(preview).Is(preview), Is.True, "the preview of a preview is the preview");
        });
    }

    [Test]
    public void APreviewIsToldByItsFlagNotByItsShapeTest()
    {
        var shaped = Options(options => { options.LastFrame = 32; options.BatchSize = 8; options.SamplingRate = 0; });

        Assert.Multiple(() =>
        {
            Assert.That(Words(shaped), Is.EqualTo(new[] { VisionPreflightWords.SAMPLING_RATE, VisionPreflightWords.BATCH_SIZE }),
                "options of a preview's shape without the flag are a dataset's, and a dataset never takes the preview's batch of 8");
            Assert.That(Words(Options(options => options.BatchSize = 8)), Is.EqualTo(new[] { VisionPreflightWords.BATCH_SIZE }));
            Assert.That(VisionOptionsRules.Resolve(shaped).Preview, Is.False);
            Assert.That(Words(Options(options => { options.LastFrame = 32; options.BatchSize = 8; options.SamplingRate = 0; options.Preview = true; })), Is.Empty);
        });
    }

    [Test]
    public void APreviewIsHeldToItsShapeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(Preview(options => options.BatchSize = 16)), Is.EqualTo(new[] { VisionPreflightWords.BATCH_SIZE }));
            Assert.That(Words(Preview(options => options.BatchSize = 0)), Is.EqualTo(new[] { VisionPreflightWords.BATCH_SIZE }), "no default batch for a preview");
            Assert.That(Words(Preview(options => options.SamplingRate = 0.05)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLING_RATE }), "a preview renders no copies");
            Assert.That(Words(Preview(options => options.SamplingRate = double.NaN)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLING_RATE }));
            Assert.That(Words(Preview(options => options.LastFrame = 33)), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "33 frames");
            Assert.That(Words(Preview(options => options.FirstFrame = 0)), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }));
            Assert.That(Words(Preview(options => options.Samples = 4097)), Is.EqualTo(new[] { VisionPreflightWords.SAMPLES }), "the run's ranges hold too");
            Assert.That(VisionOptionsRules.Resolve(Preview(options => options.BatchSize = 0)).BatchSize, Is.Zero, "a preview's batch is never filled in");
        });
    }

    [Test]
    public void ThePreviewOfARangeThatNamesNoRunIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(VisionOptionsRules.Preview(Options(options => options.LastFrame = 100_001))), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "100,001 frames");
            Assert.That(Words(VisionOptionsRules.Preview(Options(options => { options.FirstFrame = 10; options.LastFrame = 9; }))), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }));
            Assert.That(Words(VisionOptionsRules.Preview(new VisionOptionsData())), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "no range");
        });
    }

    [Test]
    public void ChunksCopiesAndTheBoundAreCountedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionOptionsRules.Chunks(100, 32), Is.EqualTo(4));
            Assert.That(VisionOptionsRules.Chunks(100_000, 64), Is.EqualTo(1_563));
            Assert.That(VisionOptionsRules.Copied(1_563, 0.05), Is.EqualTo(79), "chunks x rate, rounded up");
            Assert.That(VisionOptionsRules.Copied(2, 0.05), Is.EqualTo(1), "one at least");
            Assert.That(VisionOptionsRules.Copied(20, 0.05), Is.EqualTo(1), "a whole number stays whole");
            Assert.That(VisionOptionsRules.Copied(4, 0), Is.Zero);
            var bound = VisionOptionsRules.BytesUpperBound(Options(options => { options.ResolutionX = 1024; options.ResolutionY = 1024; options.BatchSize = 64; options.LastFrame = 64; }));
            Assert.That(bound, Is.GreaterThan(64L * 1024 * 1024 * 3), "more than the pixels");
            Assert.That(bound, Is.LessThan(256L * 1024 * 1024), "64 frames of 1,048,576 pixels stay within a 256 MiB shard");
        });
    }

    [Test]
    public void TheLongestRunFitsTheMessageOfOneMachineTest()
    {
        // A server sends a machine its whole share in one message and refuses one above 16 MiB. On a fleet with one machine
        // much faster than the rest that share is nearly the run. A quarter is left for what the server puts around the chunks.
        const int FRAMES = VisionOptionsRules.MAX_FRAMES;
        const int BATCH = 32;
        var scene = Guid.NewGuid();
        var share = Enumerable.Range(0, VisionOptionsRules.Chunks(FRAMES, BATCH))
            .Select(chunk => VisionRigAnswers.Chunk(scene, 1, [.. Enumerable.Range(1 + chunk * BATCH, Math.Min(BATCH, FRAMES - chunk * BATCH))]))
            .ToList();

        var bytes = MemoryPackSerializer.Serialize(share).LongLength;
        TestContext.Out.WriteLine($"{FRAMES} frames in {share.Count} chunks: {bytes} bytes, {(double)bytes / FRAMES:0.0} a frame");

        Assert.That(share.Sum(chunk => chunk.Tasks.Count), Is.EqualTo(FRAMES));
        Assert.That(bytes, Is.LessThan(12L * 1024 * 1024));
    }

    #endregion

    #region Tools

    private static VisionOptionsData Options(Action<VisionOptionsData>? change = null)
    {
        var options = new VisionOptionsData { FirstFrame = 1, LastFrame = 100 };
        change?.Invoke(options);
        return options;
    }

    /// <summary>A preview's options of frames 1 to 32, as Vision.Preview makes them, changed.</summary>
    private static VisionOptionsData Preview(Action<VisionOptionsData> change)
    {
        var options = VisionOptionsRules.Preview(Options());
        change(options);
        return options;
    }

    private static List<string> Words(VisionOptionsData options)
    {
        return [.. VisionOptionsRules.Check(options).Select(refusal => refusal.Code)];
    }

    #endregion
}
