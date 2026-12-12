namespace OutWit.Controller.AI.Vision.Live.Tests;

/// <summary>
/// The command line, read strictly, and the environment: every option of a verb read to its value, what a verb does not
/// take refused with a sentence, and the key sent only where it may go.
/// </summary>
[TestFixture]
public sealed class VisionLiveArgumentsTests
{
    #region Arguments Tests

    [Test]
    public void ADatasetsOptionsAreReadByTheOptionsDocumentsNamesTest()
    {
        var arguments = VisionLiveArguments.Parse(
            ["dataset", "t.blend", "m.json", "--first", "1", "--last", "10000", "--resolution", "320x240", "--samples", "32", "--denoise", "--rate", "0.25", "--batch", "64",
             "--images", "sample", "--sample", "8"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Null);
            Assert.That(arguments!.Verb, Is.EqualTo(VisionLiveVerb.Dataset));
            Assert.That((arguments.Options.FirstFrame, arguments.Options.LastFrame), Is.EqualTo((1, 10000)));
            Assert.That((arguments.Options.ResolutionX, arguments.Options.ResolutionY, arguments.Options.Samples), Is.EqualTo((320, 240, 32)));
            Assert.That(arguments.Options.Denoise, Is.True);
            Assert.That(arguments.Options.SamplingRate, Is.EqualTo(0.25));
            Assert.That(arguments.Options.BatchSize, Is.EqualTo(64));
            Assert.That(arguments.Images, Is.EqualTo(VisionLiveImages.Sample));
            Assert.That(arguments.Sample, Is.EqualTo(8));
        });
    }

    [Test]
    public void APreviewTakesTheFirst32FramesByDefaultTest()
    {
        var arguments = VisionLiveArguments.Parse(["preview", "t.blend", "m.json"], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Null);
            Assert.That((arguments!.Options.FirstFrame, arguments.Options.LastFrame), Is.EqualTo((1, 32)));
            Assert.That(arguments.Images, Is.EqualTo(VisionLiveImages.All));
        });
    }

    [TestCase(new[] { "dataset", "t.blend", "m.json", "--last", "64" }, "a run needs --first and --last")]
    [TestCase(new[] { "preview", "t.blend", "m.json", "--rate", "0.5" }, "'--rate' is not an option of preview")]
    [TestCase(new[] { "dataset", "t.blend", "m.json", "--first", "1", "--last", "x" }, "--last takes a whole number")]
    [TestCase(new[] { "dataset", "t.blend", "m.json", "--first", "1", "--last", "9", "--resolution", "320" }, "--resolution takes WxH")]
    [TestCase(new[] { "dataset", "t.blend", "m.json", "--first", "1", "--last", "9", "--images", "some" }, "--images takes all, sample or none")]
    [TestCase(new[] { "dataset", "t.blend", "m.json", "--first", "1", "--first", "2" }, "--first is given twice")]
    [TestCase(new[] { "check", "folder", "--expected", "E.json" }, "--expected and --run go together")]
    [TestCase(new[] { "fetch", "not-a-job" }, "is not a job id")]
    [TestCase(new[] { "check" }, "check takes 1 argument(s) besides its options, not 0")]
    [TestCase(new[] { "render" }, "'render' is not a verb of the tool")]
    public void WhatAVerbDoesNotTakeIsRefusedTest(string[] args, string error)
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionLiveArguments.Parse(args, out var refused), Is.Null);
            Assert.That(refused, Does.Contain(error));
        });
    }

    [Test]
    public void HelpIsNoErrorTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionLiveArguments.Parse(["--help"], out var error), Is.Null);
            Assert.That(error, Is.Null);
        });
    }

    #endregion

    #region Environment Tests

    [TestCase("https://test.example", "https://auth.example", true)]
    [TestCase("http://localhost:5000", "http://127.0.0.1:5001", true)]
    [TestCase("http://test.example", "https://auth.example", false)]
    [TestCase("test.example", "https://auth.example", false)]
    public void TheKeyGoesOnlyWhereItMayTest(string server, string identity, bool taken)
    {
        var variables = new Dictionary<string, string>
        {
            [VisionLiveEnvironment.SERVER_VARIABLE] = server, [VisionLiveEnvironment.IDENTITY_VARIABLE] = identity, [VisionLiveEnvironment.KEY_VARIABLE] = "wit_sk_x"
        };

        var environment = VisionLiveEnvironment.Read(name => variables.GetValueOrDefault(name), out var error);

        Assert.Multiple(() =>
        {
            Assert.That(environment != null, Is.EqualTo(taken), error);
            if (!taken)
                Assert.That(error, Does.Not.Contain("wit_sk_x"), "the key is never said");
        });
    }

    [Test]
    public void EveryVariableNotSetIsNamedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionLiveEnvironment.Read(_ => null, out var error), Is.Null);
            Assert.That(error, Does.Contain(VisionLiveEnvironment.SERVER_VARIABLE).And.Contain(VisionLiveEnvironment.IDENTITY_VARIABLE).And.Contain(VisionLiveEnvironment.KEY_VARIABLE));
        });
    }

    #endregion
}
