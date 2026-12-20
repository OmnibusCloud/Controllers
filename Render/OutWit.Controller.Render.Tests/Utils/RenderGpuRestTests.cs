using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The rest of a GPU that fails render after render: it starts with the third failure in a row, ends by itself, and one
/// more failure starts it again.
/// </summary>
[TestFixture]
public sealed class RenderGpuRestTests
{
    #region Tests

    [Test]
    public void TheThirdFailureInARowStartsARestTest()
    {
        var rest = new RenderGpuRest(new Clock());

        Assert.Multiple(() =>
        {
            Assert.That(rest.Fail(), Is.False);
            Assert.That(rest.Fail(), Is.False);
            Assert.That(rest.IsResting, Is.False, "two may be the scene's");
            Assert.That(rest.Fail(), Is.True);
            Assert.That(rest.IsResting, Is.True);
        });
    }

    [Test]
    public void ASuccessInBetweenStartsTheCountAgainTest()
    {
        var rest = new RenderGpuRest(new Clock());
        rest.Fail();
        rest.Fail();
        rest.End();

        Assert.Multiple(() =>
        {
            Assert.That(rest.Fail(), Is.False);
            Assert.That(rest.Fail(), Is.False);
            Assert.That(rest.IsResting, Is.False);
        });
    }

    [Test]
    public void TheGpuIsTriedAgainAfterTheRestAndAnotherFailureRestsItAgainTest()
    {
        var clock = new Clock();
        var rest = new RenderGpuRest(clock);
        rest.Begin();

        clock.Now += RenderGpuRest.REST - TimeSpan.FromSeconds(1);
        Assert.That(rest.IsResting, Is.True);
        clock.Now += TimeSpan.FromSeconds(1);

        Assert.Multiple(() =>
        {
            Assert.That(rest.IsResting, Is.False, "one render goes to the GPU");
            Assert.That(rest.Fail(), Is.True, "and its failure is enough");
            Assert.That(rest.IsResting, Is.True);
        });
    }

    #endregion

    #region Tools

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long GetTimestamp() => Now.Ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    #endregion
}
