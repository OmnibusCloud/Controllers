using OutWit.Controller.AI.Proof.Live.Expect;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Live.Tests.Expect;

[TestFixture]
public sealed class ProofLiveExpectTests
{
    #region Constants

    /// <summary>The words the nine rows of the real check run come to.</summary>
    private const string ITEMS = "{\"made-sorry-h-dd609a30-4b81\":\"incomplete\",\"n-h-27efd39c-06fa\":{\"outcome\":\"accepted\",\"counted\":\"verified\"}," +
                                 "\"made-mismatch-k-7971a00b-d82b\":\"statement_mismatch\",\"n-k-a6d68c7c-597e\":[\"accepted\",\"budget\"]," +
                                 "\"made-drop_last-h-50792340-404d\":\"rejected\",\"n-k-ce4e27b3-60a4\":\"challenge_error\",\"n-k-c6e63317-8417\":\"accepted\"," +
                                 "\"n-k-83957c0a-9686\":\"axioms_refused\",\"made-axiom-h-a3d8d7c9-c08c\":\"refused:command_not_allowed\"}";

    #endregion

    #region Fields

    private string m_folder = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_folder = ProofLiveFixtures.Folder();
    }

    [TearDown]
    public void TearDown()
    {
        ProofLiveFixtures.Remove(m_folder);
    }

    #endregion

    #region Check Tests

    [Test]
    public void ARunAsTheKitExpectsItIsOkTest()
    {
        var (code, output) = Expect(ProofLiveFixtures.CHECK, $"{{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"rows\":9,\"items\":{ITEMS},\"accepted_counted\":\"verified\",\"alarms\":[]}}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.OK), output);
        Assert.That(output, Does.Contain("expect   : OK"));
    }

    [TestCase("\"n-k-c6e63317-8417\":\"accepted\"", "\"n-k-c6e63317-8417\":\"rejected\"", "n-k-c6e63317-8417): accepted, where the kit expects rejected")]
    [TestCase("\"refused:command_not_allowed\"", "\"refused:attribute_not_allowed\"", "refused:command_not_allowed, where the kit expects refused:attribute_not_allowed")]
    [TestCase("{\"outcome\":\"accepted\",\"counted\":\"verified\"}", "{\"outcome\":\"accepted\",\"counted\":\"unverified\"}", "counted verified, where the kit expects unverified")]
    [TestCase(",\"n-k-83957c0a-9686\":\"axioms_refused\"", "", "n-k-83957c0a-9686): axioms_refused, an item the kit does not expect")]
    [TestCase("{\"made-sorry", "{\"another-item\":\"accepted\",\"made-sorry", "the kit's item another-item has no row")]
    public void EveryDifferenceFromTheKitIsSaidWithItsPlaceTest(string honest, string changed, string said)
    {
        var items = ITEMS.Replace(honest, changed, StringComparison.Ordinal);
        Assert.That(items, Is.Not.EqualTo(ITEMS));

        var (code, output) = Expect(ProofLiveFixtures.CHECK, $"{{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"items\":{items}}}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.DIFFER));
        Assert.That(output, Does.Contain(ProofLiveGuard.LOUD + "DIFFERS: ").And.Contain(said));
    }

    [TestCase("\"rows\":8", "the results have 9 row(s), where the kit expects 8")]
    [TestCase("\"accepted_counted\":\"unverified\"", "accepted and counted verified, where the kit expects every acceptance counted unverified")]
    [TestCase("\"alarms\":[\"lies\"]", "the alarms: the kit expects [lies], the documents have []")]
    public void ADifferenceOfTheRunAsAWholeIsSaidTest(string expectation, string said)
    {
        var (code, output) = Expect(ProofLiveFixtures.CHECK, $"{{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",{expectation}}}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.DIFFER));
        Assert.That(output, Does.Contain(said));
    }

    [Test]
    public void AnAlarmTheKitStatesIsNoAlarmAndOneItDoesNotStateIsTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, m_folder);
        ProofLiveFixtures.Replace(Path.Combine(copy, "results.jsonl"), "\"message\":\"\"", "\"message\":\"from LAB-BOX-07\"");

        var (code, output) = Expect(copy, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\"}");

        Assert.That(code, Is.Not.EqualTo(ProofLiveExitCodes.OK));
        Assert.That(output, Does.Contain("LEAK").And.Not.Contain("LAB-BOX-07"));
    }

    [Test]
    public void DocumentsThatDoNotAgreeFailAsTheyAreExpectedTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, m_folder);
        ProofLiveFixtures.Replace(Path.Combine(copy, "report.json"), "\"verdicts\":{\"accepted\":3", "\"verdicts\":{\"accepted\":4");

        var (code, _) = Expect(copy, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"rows\":9}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED));
    }

    #endregion

    #region Replay Tests

    [Test]
    public void AReplayAsTheKitExpectsItIsOkTest()
    {
        var (code, output) = Expect(ProofLiveFixtures.REPLAY, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"replay\",\"certificate\":{\"outcome\":\"accepted\",\"execution\":\"completed\"," +
                                                              "\"assurance\":\"complete\",\"refusal\":null,\"kernel_verification\":\"two_kernels\",\"execution_integrity\":\"two_machines\",\"binding\":\"bound\"},\"alarms\":[]}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.OK), output);
    }

    [TestCase("\"outcome\":\"statement_mismatch\"", "the certificate's outcome: the kit expects statement_mismatch, the certificate says accepted")]
    [TestCase("\"refusal\":\"challenge_error\"", "the certificate's refusal: the kit expects challenge_error, the certificate says null")]
    [TestCase("\"kernel_verification\":\"one_kernel\"", "the certificate's kernel_verification: the kit expects one_kernel, the certificate says two_kernels")]
    public void ACertificateOtherThanTheKitExpectsDiffersTest(string expectation, string said)
    {
        var (code, output) = Expect(ProofLiveFixtures.REPLAY, $"{{\"schema\":\"proof-live-expected/1\",\"kind\":\"replay\",\"certificate\":{{{expectation}}}}}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.DIFFER));
        Assert.That(output, Does.Contain(said));
    }

    [Test]
    public void AFolderOfTheOtherKindIsRefusedTest()
    {
        var (code, output) = Expect(ProofLiveFixtures.REPLAY, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\"}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.USAGE));
        Assert.That(output, Does.Contain("holds no run's results"));
    }

    #endregion

    #region Preflight Tests

    [Test]
    public void ASavedPreflightIsHeldToTheKitTest()
    {
        var folder = Path.Combine(m_folder, "preflight");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "preflight.json"), "{\"schema\":\"proof-live-preflight/1\",\"kind\":\"check\",\"value\":{\"runnable\":true,\"optionProblems\":[]," +
                                                                  "\"refusals\":[{\"row\":2,\"id\":\"evil-eval\",\"code\":\"command_not_allowed\"}]}}");

        var held = Expect(folder, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"preflight-check\",\"preflight\":{\"runnable\":true,\"option_problems\":0,\"refusals\":{\"evil-eval\":\"command_not_allowed\"}}}");
        var differs = Expect(folder, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"preflight-check\",\"preflight\":{\"runnable\":false,\"refusals\":{\"run-cmd\":\"command_not_allowed\"}}}");
        var other = Expect(folder, "{\"schema\":\"proof-live-expected/1\",\"kind\":\"preflight-replay\",\"preflight\":{\"challenge_refusals\":[\"command_not_allowed\"]}}");

        Assert.Multiple(() =>
        {
            Assert.That(held.Code, Is.EqualTo(ProofLiveExitCodes.OK), held.Output);
            Assert.That(differs.Code, Is.EqualTo(ProofLiveExitCodes.DIFFER));
            Assert.That(differs.Output, Does.Contain("runnable: the kit expects false").And.Contain("the refusal of run-cmd: the kit expects command_not_allowed, the preflight has none")
                .And.Contain("the refusal of evil-eval (command_not_allowed): the kit expects none"));
            Assert.That(other.Code, Is.EqualTo(ProofLiveExitCodes.DIFFER));
            Assert.That(other.Output, Does.Contain("where the kit expects proof-live-preflight/1 of replay"));
        });
    }

    #endregion

    #region Parse Tests

    [TestCase("[]", "not a JSON object")]
    [TestCase("{\"schema\":\"proof-live-expected/2\",\"kind\":\"check\"}", "its schema is not")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"run\"}", "its kind is none of")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"item\":{}}", "'item' is no member of it")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"items\":{\"a\":3}}", "the item 'a' is neither")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"items\":{\"a\":{\"verdict\":\"accepted\"}}}", "the item 'a' is neither")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"check\",\"rows\":-1}", "rows is not a whole number")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"replay\",\"certificate\":{\"kernels\":\"two\"}}", "certificate is not an object of words")]
    [TestCase("{\"schema\":\"proof-live-expected/1\",\"kind\":\"preflight-check\",\"preflight\":{\"runnable\":\"yes\"}}", "preflight is not an object")]
    [TestCase("not json", "not one JSON value")]
    public void AnExpectationOfAnotherShapeIsRefusedNeverPassedOverTest(string json, string said)
    {
        Assert.That(ProofLiveExpected.Parse(json, out var error), Is.Null);
        Assert.That(error, Does.Contain(said));
    }

    #endregion

    #region Tools

    private (int Code, string Output) Expect(string folder, string expected)
    {
        var path = Path.Combine(m_folder, $"EXPECTED-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, expected);
        var output = new StringWriter();
        var leaks = new ProofLiveLeaks(["LAB-BOX-07"]);
        leaks.Allow(folder);
        var guard = new ProofLiveGuard(output, leaks);
        var code = new ProofLiveExpect(guard, leaks).Run(folder, path);
        guard.Flush();
        return (code == ProofLiveExitCodes.OK && guard.Withheld > 0 ? ProofLiveExitCodes.ALARM : code, output.ToString());
    }

    #endregion
}
