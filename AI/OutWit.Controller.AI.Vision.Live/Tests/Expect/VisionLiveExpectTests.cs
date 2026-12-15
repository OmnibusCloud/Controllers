using OutWit.Controller.AI.Vision.Live.Expect;
using OutWit.Controller.AI.Vision.Live.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Live.Tests.Expect;

/// <summary>
/// The expectations of a kit: the form read strictly, every expectation compared, and the exit code they give a run.
/// </summary>
[TestFixture]
public sealed class VisionLiveExpectTests
{
    #region Constants

    private const string CLEAN = """
                                 {"schema": "vision-live-expected/1", "kit": "golden", "runs": {
                                   "clean": {"options": {"firstFrame": 1, "lastFrame": 64, "batchSize": 32, "samplingRate": 0.05},
                                             "images": 64, "shards": 2,
                                             "by_status": {"ok": 64, "structural": 0, "disputed": 0, "no_result": 0},
                                             "by_assurance": {"agreed": {"min": 32, "max": 64}, "one_copy": {"min": 0, "max": 32}},
                                             "without_objects": 4,
                                             "categories": {"mug": {"instances": 108, "frames": 60}, "bowl": {"instances": 51, "frames": 51}},
                                             "structural": 0,
                                             "integrity": {"lies": 0, "disputes": 0, "binding": "bound", "sampling": "as_asked", "compared": 1},
                                             "alarms": []},
                                   "drill": {"integrity": {"lies": {"min": 1, "max": 100}, "disputes_resolved": {"min": 1, "max": 100}},
                                             "alarms_include": ["lies"], "alarms_exclude": ["disputed"],
                                             "frames_that_differ": {"modulus": 4, "remainder": 1}}}}
                                 """;

    #endregion

    #region Form Tests

    [TestCase("""{"schema": "vision-live-expected/1", "runs": {"a": {"imagez": 3}}}""", "'imagez' is no expectation")]
    [TestCase("""{"schema": "vision-live-expected/1", "runs": {"a": {"images": {"min": 5, "max": 3}}}}""", "'images' is not of the form's shape")]
    [TestCase("""{"schema": "vision-live-expected/1", "runs": {"a": {"categories": {"mug": {"instances": 1, "pixels": 2}}}}}""", "'categories' is not of the form's shape")]
    [TestCase("""{"schema": "vision-live-expected/2", "runs": {}}""", "its schema is not")]
    [TestCase("""{"schema": "vision-live-expected/1", "runs": {"a": {}}, "extra": 1}""", "a member the form does not have")]
    public void AFormThatIsNotTheFormsIsRefusedTest(string json, string why)
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionLiveExpected.Parse(json, "a", out var error), Is.Null);
            Assert.That(error, Does.Contain(why));
        });
    }

    [Test]
    public void ARunTheFileDoesNotHaveIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionLiveExpected.Parse(CLEAN, "10k", out var error), Is.Null);
            Assert.That(error, Does.Contain("no run '10k' (it has clean, drill)"));
        });
    }

    #endregion

    #region Compare Tests

    [Test]
    public async Task ARunAsTheKitExpectsItIsOkTest()
    {
        var (code, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("clean"), "--expected", Expected(), "--run", "clean"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0));
            Assert.That(output, Does.Contain("is as the kit's run 'clean' expects"));
        });
    }

    [Test]
    public async Task EveryDifferenceIsSaidTest()
    {
        var (code, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("structural"), "--expected", Expected(), "--run", "clean"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(4));
            Assert.That(output, Does.Contain("DIFFERS: dataset.json's images: 59, where the kit expects 64"));
            Assert.That(output, Does.Contain("DIFFERS: frames by status: ok 59, where the kit expects 64"));
            Assert.That(output, Does.Contain("DIFFERS: the structural failures: the kit expects 0, the report counts 5"));
            Assert.That(output, Does.Contain("DIFFERS: the alarms: [structural_over_limit, category_absent], where the kit expects []"));
        });
    }

    [Test]
    public async Task ADrillCaughtAndSettledIsAsTheKitExpectsTest()
    {
        var (code, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("dispute-resolved"), "--expected", Expected(), "--run", "drill"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0), "the lies are the kit's: no alarm beyond what it states");
            Assert.That(output, Does.Contain("lies caught (2) and settled by disputes (1 resolved, 0 standing): held"));
        });
    }

    [Test]
    public async Task ADisputeThatStandsIsNotADrillSettledTest()
    {
        var (code, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("dispute-no-majority"), "--expected", Expected(), "--run", "drill"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(4));
            Assert.That(output, Does.Contain("DIFFERS: integrity's lies: 0, where the kit expects 1..100"));
            Assert.That(output, Does.Contain("DIFFERS: the alarm disputed is raised, where the kit expects it not to be"));
        });
    }

    [Test]
    public async Task FramesBeyondTheToleranceOutsideTheShareAreADifferenceTest()
    {
        var folder = VisionLiveFixtures.Run("dispute-resolved");
        VisionLiveFixtures.Change(folder, "integrity.json", integrity =>
        {
            integrity["disputes"]![0]!["frames_that_differ"]![1] = 6;
            integrity["disputes"]![0]!["frames_beyond_tolerance"]![1] = 6;
        });

        var (code, output) = await VisionLiveConsole.RunAsync(["check", folder, "--expected", Expected(), "--run", "drill"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(4));
            Assert.That(output, Does.Contain("the disputes list 1 frame(s) beyond the tolerance that are not 1 modulo 4 (the first: 6)"));
        });
    }

    [Test]
    public async Task AnHonestFrameWithinTheToleranceIsNoDifferenceTest()
    {
        // The test fleet's shift drill: an honest macOS copy and an honest Windows copy of frame 499 differ by one boundary
        // pixel, so the frame differs by digest and stays within the tolerance.
        var folder = VisionLiveFixtures.Run("dispute-resolved");
        VisionLiveFixtures.Change(folder, "integrity.json", integrity => integrity["disputes"]![0]!["frames_that_differ"]!.AsArray().Add(6));

        var (code, output) = await VisionLiveConsole.RunAsync(["check", folder, "--expected", Expected(), "--run", "drill"]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0), output);
            Assert.That(output, Does.Not.Contain("modulo"));
        });
    }

    #endregion

    #region Tools

    private static string Expected()
    {
        var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"EXPECTED-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, CLEAN);
        return file;
    }

    #endregion
}
