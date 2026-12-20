using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// When a Blender counts as one that has stopped working: silent and idle, both, for the whole limit. An honest
/// render that says nothing for hours computes, and is left alone.
/// </summary>
[TestFixture]
public sealed class BlenderStallWatchTests
{
    #region Constants

    private static readonly TimeSpan LIMIT = TimeSpan.FromMinutes(20);

    private static readonly TimeSpan INTERVAL = TimeSpan.FromSeconds(15);

    private const int TICKS = 80;

    #endregion

    #region Rule Tests

    [TestCase(RenderEngine.Cycles, 20)]
    [TestCase(RenderEngine.Eevee, 60)]
    [TestCase(RenderEngine.GreasePencil, 60)]
    public void AnEngineThatReportsLessIsWaitedForLongerTest(RenderEngine engine, int minutes)
    {
        Assert.That(BlenderStallWatch.For(engine).Limit, Is.EqualTo(TimeSpan.FromMinutes(minutes)));
    }

    [Test]
    public void SilentAndIdleForTheWholeLimitIsAStallTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);
        watch.Look(true, TimeSpan.FromSeconds(100));

        for (var tick = 1; tick < TICKS; tick++)
            Assert.That(watch.Look(false, TimeSpan.FromSeconds(100)), Is.False, $"tick {tick}");

        Assert.That(watch.Look(false, TimeSpan.FromSeconds(100)), Is.True, "the twentieth minute");
    }

    [Test]
    public void ALongSampleIsNoStallHoweverSilentTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);

        // Ten hours without a line, on one core of many.
        for (var tick = 0; tick < 2400; tick++)
            Assert.That(watch.Look(false, INTERVAL * tick), Is.False);
    }

    [Test]
    public void ALineNowAndThenIsNoStallHoweverIdleTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);

        for (var tick = 0; tick < 2400; tick++)
            Assert.That(watch.Look(tick % (TICKS - 1) == 0, TimeSpan.FromSeconds(5)), Is.False);
    }

    [Test]
    public void ABurstOfWorkStartsTheCountAgainTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);
        var used = TimeSpan.Zero;
        watch.Look(true, used);
        for (var tick = 1; tick < TICKS; tick++)
            watch.Look(false, used);

        used += TimeSpan.FromSeconds(1);
        Assert.That(watch.Look(false, used), Is.False, "a second of work in fifteen");
        for (var tick = 1; tick < TICKS; tick++)
            Assert.That(watch.Look(false, used), Is.False);
        Assert.That(watch.Look(false, used), Is.True);
    }

    [Test]
    public void WaitingThreadsAreNoWorkTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);
        var used = TimeSpan.Zero;
        watch.Look(true, used);

        var stalled = false;
        for (var tick = 1; tick <= TICKS; tick++)
            stalled = watch.Look(false, used += TimeSpan.FromMilliseconds(100));

        Assert.That(stalled, Is.True, "a tenth of a second in fifteen seconds");
    }

    [Test]
    public void AProcessorTimeThatCannotBeReadCountsAsWorkTest()
    {
        var watch = new BlenderStallWatch(LIMIT, INTERVAL);

        for (var tick = 0; tick < 4 * TICKS; tick++)
            Assert.That(watch.Look(false, null), Is.False);
    }

    #endregion
}
