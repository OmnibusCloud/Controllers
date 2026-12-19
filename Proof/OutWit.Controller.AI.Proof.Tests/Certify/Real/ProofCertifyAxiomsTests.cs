using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Compiled.Real;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Certify.Real;

/// <summary>
/// The certificate takes the axioms an export uses from the step that decides it: the pre-check's
/// <c>axioms_used</c> in the export form, the statement check's <c>usedAxioms</c> in the compiled form. The two
/// must name the same axioms of the same export, or the two forms of one proof would be certified differently. Each
/// copy of the projects goes through <c>Proof.ExportCompiled</c> as a node runs it, and where the check names its
/// axioms the pre-check names the same; where the check refuses an axiom, the pre-check names it too.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCertifyRig.AXIOMS)]
[NonParallelizable]
public sealed class ProofCertifyAxiomsTests
{
    #region Axioms Tests

    [TestCase("pfr", ProofCompiledKit.HONEST)]
    [TestCase("pfr", "wording")]
    [TestCase("pfr", "shadow")]
    [TestCase("pfr", "axiom")]
    [TestCase("pfr", "sorry")]
    [TestCase("probe", ProofCompiledKit.HONEST)]
    [TestCase("probe", "rejected-root")]
    public async Task ThePrecheckNamesTheAxiomsTheStatementCheckNamesTest(string name, string variant)
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(name, variant);
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, null));
        var precheck = export.Precheck?.AxiomsUsed is { } named ? ProofAxioms.Canonical(named) : null;
        var check = export.AxiomsUsed is { } used ? ProofAxioms.Canonical(used) : null;
        rig.Record($"axioms-{name}-{variant}", new
        {
            project = name, variant, export.FaultCode, export.Execution, export.Refusal, precheck = export.Precheck?.Verdict, check_outcome = export.CheckOutcome,
            export.CheckMessage, precheck_axioms = export.Precheck?.AxiomsUsed, check_axioms = export.AxiomsUsed
        });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution, export.Refusal), Is.EqualTo(("", ProofResultWords.COMPLETED, "")), export.Message);
            Assert.That(precheck, Is.Not.Null, "the pre-check accepted the export and named its axioms");
            if (export.CheckOutcome == ProofRunWords.PASSED)
            {
                Assert.That(check, Is.Not.Null, "a check that passed names the axioms the export uses");
                Assert.That(precheck, Is.EqualTo(check), "the pre-check's axioms_used is the statement check's usedAxioms");
            }
            else if (export.CheckOutcome == ProofResultWords.AXIOMS_REFUSED)
            {
                Assert.That(precheck!.Any(axiom => !ProofAxioms.STANDARD.Contains(axiom)), Is.True, "the pre-check names the axiom the check refused: " + export.CheckMessage);
            }
        });

        if (variant == ProofCompiledKit.HONEST)
            Assert.That(export.CheckOutcome, Is.EqualTo(ProofRunWords.PASSED), "an honest project passes its check, so the two lists were compared");
    }

    #endregion
}
