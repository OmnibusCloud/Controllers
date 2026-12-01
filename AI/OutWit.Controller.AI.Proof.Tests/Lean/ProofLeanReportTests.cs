using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The report's form (<c>witproof-report/1</c>), read on the .NET side from fixed texts: the form
/// the controller's Lean module writes is read member for member, and every other shape is no
/// report. The Lean side of the same contract is held on the build server, where Lean writes it.
/// </summary>
[TestFixture]
public sealed class ProofLeanReportTests
{
    #region Read Tests

    [Test]
    public void TheModulesFormIsReadMemberForMemberTest()
    {
        var report = ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members =>
        {
            members["axioms"] = new[] { "propext", "foo._native.native_decide.ax_1_1" };
            members["native_axioms"] = new[] { "foo._native.native_decide.ax_1_1" };
            members["challenge"] = null;
        }));

        Assert.That(report, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(report!.Nonce, Is.EqualTo(ProofLeanFixtures.NONCE));
            Assert.That(report.Lean, Is.EqualTo("4.36.0"));
            Assert.That(report.Name, Is.EqualTo("add_zero_eq"));
            Assert.That(report.Kind, Is.EqualTo(ProofLeanReport.KIND_THEOREM));
            Assert.That(report.ChallengeKind, Is.EqualTo(ProofLeanReport.KIND_THEOREM));
            Assert.That(report.SameType, Is.True);
            Assert.That(report.Axioms, Has.Count.EqualTo(2));
            Assert.That(report.NativeAxioms, Is.EqualTo(new[] { "foo._native.native_decide.ax_1_1" }));
            Assert.That(report.TypeHash, Is.EqualTo(1234567890123456789UL));
            Assert.That(report.ValueHash, Is.EqualTo(ulong.MaxValue));
            Assert.That(report.ChallengeHeartbeats, Is.Null);
            Assert.That(report.SolutionHeartbeats, Is.EqualTo(45678));
            Assert.That(report.SolutionNanos, Is.EqualTo(9_000_000));
        });
    }

    [Test]
    public void TheMembersMayStandInAnyOrderTest()
    {
        var members = ProofLeanFixtures.ReportMembers().Reverse().ToDictionary(pair => pair.Key, pair => pair.Value);

        Assert.That(ProofLeanReport.Parse(System.Text.Json.JsonSerializer.Serialize(members)), Is.Not.Null);
    }

    #endregion

    #region Refusal Tests

    [TestCase("format")]
    [TestCase("nonce")]
    [TestCase("lean")]
    [TestCase("name")]
    [TestCase("kind")]
    [TestCase("challenge_kind")]
    [TestCase("same_type")]
    [TestCase("axioms")]
    [TestCase("native_axioms")]
    [TestCase("type_hash")]
    [TestCase("value_hash")]
    [TestCase("challenge_type_hash")]
    [TestCase("challenge")]
    [TestCase("solution")]
    public void AReportWithoutAMemberIsNoReportTest(string member)
    {
        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members.Remove(member))), Is.Null);
    }

    [Test]
    public void AMemberTheFormDoesNotHaveIsRefusedTest()
    {
        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["verdict"] = "accepted")), Is.Null);
    }

    [Test]
    public void AMemberOfAnotherNameInPlaceOfOneOfTheFormIsRefusedTest()
    {
        var text = ProofLeanFixtures.ReportText(members =>
        {
            members["version"] = members["lean"];
            members.Remove("lean");
        });

        Assert.That(ProofLeanReport.Parse(text), Is.Null);
    }

    [Test]
    public void AMemberGivenTwiceIsRefusedTest()
    {
        var text = ProofLeanFixtures.ReportText();

        Assert.That(ProofLeanReport.Parse(text.Replace("{\"axioms\"", "{\"kind\":\"theorem\",\"axioms\"", StringComparison.Ordinal)), Is.Null);
    }

    [TestCase("witproof-report/2")]
    [TestCase("")]
    [TestCase("WITPROOF-REPORT/1")]
    public void AnotherFormIsRefusedTest(string format)
    {
        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["format"] = format)), Is.Null);
    }

    [TestCase("kind", "lemma")]
    [TestCase("challenge_kind", "")]
    [TestCase("same_type", "true")]
    [TestCase("type_hash", "12")]
    [TestCase("nonce", 12)]
    public void AMemberOfAnotherTypeOrWordIsRefusedTest(string member, object value)
    {
        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members[member] = value)), Is.Null);
    }

    [Test]
    public void ANegativeOrFractionalHashIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["type_hash"] = -1)), Is.Null);
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["value_hash"] = 1.5)), Is.Null);
        });
    }

    [Test]
    public void ANativeAxiomThatIsNoAxiomIsRefusedTest()
    {
        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["native_axioms"] = new[] { "Lean.ofReduceBool" })), Is.Null);
    }

    [Test]
    public void ACostOfAnotherShapeIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["solution"] = new Dictionary<string, long> { ["heartbeats"] = 1 })), Is.Null);
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["solution"] = new Dictionary<string, long> { ["heartbeats"] = 1, ["nanos"] = 2, ["more"] = 3 })), Is.Null);
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["solution"] = new Dictionary<string, long> { ["heartbeats"] = -1, ["nanos"] = 2 })), Is.Null);
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["solution"] = "45678")), Is.Null);
        });
    }

    [TestCase("")]
    [TestCase("accepted")]
    [TestCase("[]")]
    [TestCase("{")]
    [TestCase("{\"format\":\"witproof-report/1\"}")]
    public void ATextThatIsNoObjectOfTheFormIsRefusedTest(string text)
    {
        Assert.That(ProofLeanReport.Parse(text), Is.Null);
    }

    [Test]
    public void AnAxiomListPastItsBoundIsRefusedTest()
    {
        var axioms = Enumerable.Range(0, ProofLeanReport.AXIOM_CAP + 1).Select(index => $"axiom_{index}").ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["axioms"] = axioms[..ProofLeanReport.AXIOM_CAP])), Is.Not.Null);
            Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["axioms"] = axioms)), Is.Null);
        });
    }

    [Test]
    public void DeepNestingIsRefusedWithoutThrowingTest()
    {
        var deep = new string('[', 10_000) + new string(']', 10_000);

        Assert.That(ProofLeanReport.Parse(ProofLeanFixtures.ReportText(members => members["axioms"] = System.Text.Json.Nodes.JsonNode.Parse("[]"))
            .Replace("\"axioms\":[]", "\"axioms\":" + deep, StringComparison.Ordinal)), Is.Null);
    }

    #endregion
}
