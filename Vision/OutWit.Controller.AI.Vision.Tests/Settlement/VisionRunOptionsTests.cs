using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Settlement;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// The options every activity of a script goes by: a preview is told by its flag, which <c>Vision.Preview</c> sets,
/// never by its shape. Options of a preview's shape without the flag are a dataset's and are refused (a dataset never
/// takes the preview's chunks of 8); a preview's options are held to the preview's shape and go to Render as they are.
/// </summary>
[TestFixture]
public sealed class VisionRunOptionsTests
{
    #region Tests

    [Test]
    public void VisionPreviewFlagsThePreviewsOptionsTest()
    {
        var preview = VisionRunOptions.Preview(Run());

        Assert.Multiple(() =>
        {
            Assert.That(preview.Preview, Is.True);
            Assert.That((preview.FirstFrame, preview.LastFrame, preview.BatchSize, preview.SamplingRate), Is.EqualTo((1, 32, 8, 0.0)));
            Assert.That(VisionRunOptions.Runnable(preview).Is(preview), Is.True, "every later activity takes the preview's options as they are");
            Assert.That(VisionRunOptions.RenderOptionsOf(VisionRunOptions.Runnable(preview)).BatchSize, Is.EqualTo(VisionOptionsRules.PREVIEW_BATCH_SIZE));
        });
    }

    [Test]
    public void OptionsOfAPreviewsShapeWithoutTheFlagAreRefusedTest()
    {
        var shaped = Run(options => { options.LastFrame = 32; options.BatchSize = VisionOptionsRules.PREVIEW_BATCH_SIZE; options.SamplingRate = 0; });

        var refused = Assert.Throws<InvalidOperationException>(() => VisionRunOptions.Runnable(shaped))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain(VisionPreflightWords.BATCH_SIZE));
            Assert.That(refused.Message, Does.Contain(VisionPreflightWords.SAMPLING_RATE));
        });
    }

    [Test]
    public void AFlaggedPreviewOutOfItsShapeIsRefusedTest()
    {
        var preview = VisionRunOptions.Preview(Run());
        preview.SamplingRate = 0.05;

        var refused = Assert.Throws<InvalidOperationException>(() => VisionRunOptions.Runnable(preview))!;

        Assert.That(refused.Message, Does.Contain(VisionPreflightWords.SAMPLING_RATE));
    }

    [Test]
    public void ADatasetsOptionsAreNoPreviewsTest()
    {
        var resolved = VisionRunOptions.Runnable(Run());

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Preview, Is.False);
            Assert.That(resolved.BatchSize, Is.EqualTo(VisionOptionsRules.MIN_BATCH_SIZE));
        });
    }

    #endregion

    #region Tools

    private static VisionOptionsData Run(Action<VisionOptionsData>? change = null)
    {
        var options = new VisionOptionsData { FirstFrame = 1, LastFrame = 640, ResolutionX = 64, ResolutionY = 64, Samples = 16 };
        change?.Invoke(options);
        return options;
    }

    #endregion
}
