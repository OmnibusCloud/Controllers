using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Live.Tests.Leaks;

[TestFixture]
public sealed class ProofLiveLeaksTests
{
    #region Constants

    private const string MACHINE = "LAB-BOX-07";
    private const string NODE = "6f1c2b3a-9d8e-4f70-a1b2-c3d4e5f60718";

    #endregion

    #region Line Tests

    [TestCase("the answer came from LAB-BOX-07", ProofLiveLeaks.NAME)]
    [TestCase("the answer came from lab-box-07.", ProofLiveLeaks.NAME)]
    [TestCase("node " + NODE + " answered", ProofLiveLeaks.NODE_ID)]
    [TestCase("node 6F1C2B3A9D8E4F70A1B2C3D4E5F60718 answered", ProofLiveLeaks.NODE_ID)]
    [TestCase("lean failed in C:\\Users\\someone\\proof\\item.lean", ProofLiveLeaks.PATH)]
    [TestCase("lean failed in /home/someone/proof/item.lean", ProofLiveLeaks.PATH)]
    [TestCase("lean failed in \\\\share\\proof\\item.lean", ProofLiveLeaks.PATH)]
    [TestCase("see file:///tmp/proof/item.lean", ProofLiveLeaks.PATH)]
    public void ALineThatNamesAMachineANodeOrAPathIsFoundTest(string line, string kind)
    {
        Assert.That(Leaks().Find(line), Is.EqualTo(kind));
    }

    [TestCase("accepted 3, rejected 1, budget 2")]
    [TestCase("export sha256 35cbfb2fd2ca1a743d46287099cb26fb238ced8e656a912808b039484f150c02")]
    [TestCase("lean 4.36.0 (611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9)")]
    [TestCase("a formula's 1/2 and x / y, <profile>/Mathlib/Order/Basic.olean")]
    [TestCase("https://github.com/leanprover/lean4/releases/download/v4.36.0/lean-4.36.0-linux.tar.zst")]
    [TestCase("LAB-BOX-070 and XLAB-BOX-07 are other names")]
    [TestCase("")]
    public void AnHonestLineHoldsNothingTest(string line)
    {
        Assert.That(Leaks().Find(line), Is.Null);
    }

    [Test]
    public void WhatTheToolPrintsOfItsOwnIsAllowedTest()
    {
        var leaks = Leaks();
        var job = Guid.Parse(NODE);
        leaks.Allow(job);
        leaks.Allow("C:\\Work\\kits\\golden");

        Assert.Multiple(() =>
        {
            Assert.That(leaks.Find($"ProofRun submitted: job {NODE}"), Is.Null);
            Assert.That(leaks.Find($"proof-live fetch {job:N} --out C:\\Work\\kits\\golden"), Is.Null);
            Assert.That(leaks.Find("documents: C:\\Work\\other"), Is.EqualTo(ProofLiveLeaks.PATH));
        });
    }

    [Test]
    public void ANameShorterThanThreeCharactersIsNotLookedForTest()
    {
        Assert.That(new ProofLiveLeaks(["ab", " "]).Find("ab is a word"), Is.Null);
    }

    #endregion

    #region Document Tests

    [Test]
    public void TheDocumentsOfRealRunsHoldNothingTest()
    {
        var leaks = Leaks();

        Assert.Multiple(() =>
        {
            foreach (var file in Directory.GetFiles(ProofLiveFixtures.CHECK).Concat(Directory.GetFiles(ProofLiveFixtures.REPLAY)).Concat(Directory.GetFiles(ProofLiveFixtures.EXAMPLES)))
            {
                if (file.EndsWith(".json", StringComparison.Ordinal) || file.EndsWith(".jsonl", StringComparison.Ordinal))
                    Assert.That(leaks.FindInFile(file, file.EndsWith(".jsonl", StringComparison.Ordinal)), Is.Empty, Path.GetFileName(file));
            }
        });
    }

    [TestCase("\"message\":\"\"", "\"message\":\"cannot open C:\\\\Users\\\\x\\\\a.lean\"", ProofLiveLeaks.PATH)]
    [TestCase("\"message\":\"\"", "\"message\":\"answered by LAB-BOX-07\"", ProofLiveLeaks.NAME)]
    [TestCase("\"message\":\"\"", "\"message\":\"node " + NODE + "\"", ProofLiveLeaks.NODE_ID)]
    public void AValueOfARowThatNamesAMachineIsFoundByItsPlaceTest(string honest, string leaking, string kind)
    {
        var folder = ProofLiveFixtures.Folder();
        try
        {
            var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, folder);
            var results = Path.Combine(copy, "results.jsonl");
            ProofLiveFixtures.Replace(results, honest, leaking);

            var found = Leaks().FindInFile(results, true);

            Assert.That(found, Has.Count.EqualTo(1));
            Assert.That(found[0], Does.StartWith("results.jsonl line 1 $.message").And.EndWith(kind));
            Assert.That(found[0], Does.Not.Contain("LAB-BOX").And.Not.Contain(NODE).And.Not.Contain("Users"));
        }
        finally
        {
            ProofLiveFixtures.Remove(folder);
        }
    }

    [Test]
    public void AMembersNameIsHeldTooTest()
    {
        using var document = JsonDocument.Parse($"{{\"counts\":{{\"{MACHINE}\":3}}}}");

        Assert.That(Leaks().Find(document.RootElement, "integrity.json"), Has.One.Contains("a member's name holds"));
    }

    [Test]
    public void TheOwnersLeanTextIsNotHeldToTheRuleOfPathsButToTheNamesTest()
    {
        var path = "{\"claim\":{\"challenge\":{\"modules\":[{\"text\":\"-- see `/Mathlib/Order/Basic` for the rest\"}]}}}";
        var name = "{\"claim\":{\"challenge\":{\"modules\":[{\"text\":\"-- written on LAB-BOX-07\"}]}}}";
        var elsewhere = "{\"messages\":[\"see `/Mathlib/Order/Basic` for the rest\"]}";

        Assert.Multiple(() =>
        {
            Assert.That(Leaks().Find(JsonDocument.Parse(path).RootElement, "certificate.json"), Is.Empty);
            Assert.That(Leaks().Find(JsonDocument.Parse(name).RootElement, "certificate.json"), Has.Count.EqualTo(1));
            Assert.That(Leaks().Find(JsonDocument.Parse(elsewhere).RootElement, "certificate.json"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void ADeepDocumentIsReadWithoutRecursionAndItsFindingsAreBoundedTest()
    {
        var deep = string.Concat(Enumerable.Repeat("[", 60)) + "\"/home/x/y\"" + string.Concat(Enumerable.Repeat("]", 60));
        var wide = "[" + string.Join(",", Enumerable.Repeat($"\"{NODE}\"", 500)) + "]";

        Assert.Multiple(() =>
        {
            Assert.That(Leaks().Find(JsonDocument.Parse(deep).RootElement, "x"), Has.Count.EqualTo(1));
            Assert.That(Leaks().Find(JsonDocument.Parse(wide).RootElement, "x"), Has.Count.EqualTo(ProofLiveLeaks.MAX_FINDINGS));
        });
    }

    #endregion

    #region Tools

    private static ProofLiveLeaks Leaks()
    {
        return new ProofLiveLeaks([MACHINE]);
    }

    #endregion
}
