using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The controller's own Lean module, as the assembly carries it, held to the .NET side it is a
/// contract with: the commands the assembler writes are the ones it defines, the form of its report
/// is the one the reader takes, the nonce comes from the variable the run sets, and the module is
/// a text every platform builds to the same bytes (ASCII, line feeds). That Lean builds it and
/// says what it is said to say is held on the build server.
/// </summary>
[TestFixture]
public sealed class ProofLeanPreludeTests
{
    #region Source Tests

    [Test]
    public void TheAssemblyCarriesTheModulesSourceTest()
    {
        var source = ProofLeanPrelude.Source();
        var file = File.ReadAllText(Path.Combine(Mock.ProofTestPaths.SolutionRoot(), "Proof", "OutWit.Controller.AI.Proof", "Lean", ProofLangPrelude.MODULE + ".lean"));

        Assert.That(source, Is.EqualTo(file.ReplaceLineEndings("\n")));
    }

    [Test]
    public void TheSourceIsAsciiWithLineFeedsTest()
    {
        var source = ProofLeanPrelude.Source();

        Assert.Multiple(() =>
        {
            Assert.That(source.All(character => character is '\n' or (>= ' ' and <= '~')), Is.True, "only printable ASCII and line feeds");
            Assert.That(source, Does.Not.Contain("\r"));
        });
    }

    [Test]
    public void TheModuleDefinesTheCommandsTheAssemblerWritesTest()
    {
        var source = ProofLeanPrelude.Source();

        Assert.Multiple(() =>
        {
            Assert.That(source, Does.Contain($"elab \"{ProofLangPrelude.MEASURE} \" label:str \" in \" cmd:command : command"));
            Assert.That(source, Does.Contain($"elab \"{ProofLangPrelude.REPORT} \" sol:ident chal:ident : command"));
            Assert.That(source, Does.Contain($"costOf marks \"{ProofLangPrelude.CHALLENGE}\""));
            Assert.That(source, Does.Contain($"costOf marks \"{ProofLangPrelude.SOLUTION}\""));
            Assert.That(source, Does.Contain("import Lean\n"), "it imports Lean alone");
            Assert.That(Regex.Matches(source, "^import ", RegexOptions.Multiline), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void TheModuleWritesTheFormTheReaderTakesTest()
    {
        var source = ProofLeanPrelude.Source();
        var members = Regex.Matches(source, "^    \\(\"([a-z_]+)\", ", RegexOptions.Multiline).Select(match => match.Groups[1].Value).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(source, Does.Contain($"def reportFormat : String := \"{ProofLeanReport.FORMAT}\""));
            Assert.That(source, Does.Contain($"def nonceVariable : String := \"{ProofLeanEnvironment.NONCE}\""));
            Assert.That(source, Does.Contain($"def nonceFileVariable : String := \"{ProofLeanEnvironment.NONCE_FILE}\""));
            Assert.That(members, Is.EquivalentTo(new[]
            {
                "format", "nonce", "lean", "name", "kind", "challenge_kind", "same_type", "axioms", "native_axioms",
                "type_hash", "value_hash", "challenge_type_hash", "challenge", "solution"
            }));
            Assert.That(ProofLeanReport.Parse(Mock.ProofLeanFixtures.ReportText()), Is.Not.Null, "the fixture is of the same form");
        });
    }

    [Test]
    public void TheMeasuringCommandSaysNothingTest()
    {
        // Only the report speaks: a solution's messages can then never be mistaken for a measure.
        var source = ProofLeanPrelude.Source();
        var measure = source[source.IndexOf("elab \"#wit_proof_measure", StringComparison.Ordinal)..source.IndexOf("elab \"#wit_proof_report", StringComparison.Ordinal)];

        Assert.That(measure, Does.Not.Contain("log"));
    }

    [Test]
    public void TheReportReadsOnlyTheRecordsOfItsOwnNonceTest()
    {
        // A process that reads one text after another: what a text measured whose report never ran
        // must not reach the report of the next text, which has another nonce.
        var source = ProofLeanPrelude.Source();
        var measure = source[source.IndexOf("elab \"#wit_proof_measure", StringComparison.Ordinal)..source.IndexOf("elab \"#wit_proof_report", StringComparison.Ordinal)];
        var report = source[source.IndexOf("elab \"#wit_proof_report", StringComparison.Ordinal)..];

        Assert.Multiple(() =>
        {
            Assert.That(measure, Does.Contain("let nonce <- currentNonce"));
            Assert.That(measure, Does.Contain("if entry.1 == nonce then (entry.1, entry.2.push mark) else (nonce, #[mark])"));
            Assert.That(report, Does.Contain("let marks := if entry.1 == nonce then entry.2 else #[]"));
            Assert.That(report, Does.Contain("(\"nonce\", Json.str nonce)"));
        });
    }

    #endregion
}
