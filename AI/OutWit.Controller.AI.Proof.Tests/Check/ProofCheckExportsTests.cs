using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Check;

/// <summary>
/// What an accepted declaration's export is asked for, in the comparator's order: the quotient's
/// four when <c>Quot.sound</c> is permitted, the theorem, the standard axioms in their order and
/// then the other permitted ones by name, the kernel's primitives; and that only an accepted run
/// that named its theorem is exported, with the item's own run or a run again, also one whose import
/// took longer than the item may, and is exported when its exporter could not read the profile on its
/// first run (the stand-ins of <see cref="ProofExportFake"/>).
/// </summary>
[TestFixture]
public sealed class ProofCheckExportsTests
{
    #region Target Tests

    [Test]
    public void TheTargetsAreTheComparatorsInItsOrderTest()
    {
        var targets = ProofCheckExports.Targets("numina_04217", ProofLeanItem.STANDARD_AXIOMS);

        Assert.Multiple(() =>
        {
            Assert.That(targets.Take(5), Is.EqualTo(new[] { "Quot", "Quot.mk", "Quot.lift", "Quot.ind", "numina_04217" }));
            Assert.That(targets.Skip(5).Take(3), Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice" }));
            Assert.That(targets.Skip(8), Is.EqualTo(ProofCheckExports.PRIMITIVES));
            Assert.That(ProofCheckExports.PRIMITIVES, Has.Count.EqualTo(26));
        });
    }

    [Test]
    public void OtherPermittedAxiomsFollowTheStandardOnesByNameTest()
    {
        var permitted = new HashSet<string>(StringComparer.Ordinal) { "propext", "Lean.ofReduceBool", "Classical.choice", "Quot.sound", "Lean.trustCompiler" };

        var targets = ProofCheckExports.Targets("t", permitted);

        Assert.That(targets.Skip(5).Take(5), Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice", "Lean.ofReduceBool", "Lean.trustCompiler" }));
    }

    [Test]
    public void WithoutQuotSoundTheQuotientIsNotAskedForTest()
    {
        var targets = ProofCheckExports.Targets("t", new HashSet<string>(StringComparer.Ordinal) { "propext" });

        Assert.Multiple(() =>
        {
            Assert.That(targets[0], Is.EqualTo("t"));
            Assert.That(targets[1], Is.EqualTo("propext"));
            Assert.That(targets, Does.Not.Contain("Quot"));
            Assert.That(ProofCheckExports.Targets("t", new HashSet<string>()).Skip(1), Is.EqualTo(ProofCheckExports.PRIMITIVES), "no axiom at all");
        });
    }

    #endregion

    #region Export Tests

    [Test]
    public void AnAcceptedRunIsExportedFromItsModuleTest()
    {
        using var fake = new ProofExportFake();
        var item = fake.Item("sum_true");
        fake.Orders(fake.Payload(), exit: 0);

        var export = ProofCheckExports.Written(fake.Setup, item, Accepted("sum_true"), ProofDegreeFake.Roomy());

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Exported), export.Reason);
            Assert.That(fake.Arguments(), Is.EqualTo(new[] { ProofLeanRun.MODULE, "--" }.Concat(ProofCheckExports.Targets("sum_true", item.PermittedAxioms))));
        });
    }

    [Test]
    public void AnAcceptedRunWhoseExporterCouldNotReadTheProfileOnceIsExportedTest()
    {
        using var fake = new ProofExportFake();
        var item = fake.Item("sum_true");
        fake.OrdersAfterAFirstRun(1, "uncaught exception: failed to read file '/profile/Mathlib/Order/Basic.olean'", fake.Payload(), exit: 0);

        var export = ProofCheckExports.Written(fake.Setup, item, Accepted("sum_true"), ProofDegreeFake.Roomy());

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Exported), export.Reason);
            Assert.That(fake.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public void ARunAgainWhoseImportOutlastsTheHardCapIsExportedTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);
        File.Delete(Path.Combine(fake.ItemFolder, ProofLeanRun.COMPILED));
        var item = fake.Item("sum_true", "import 7000", hardCap: TimeSpan.FromSeconds(1));

        var export = ProofCheckExports.Again(fake.Setup, item, ProofDegreeFake.Roomy());

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Exported), export.Reason);
            Assert.That(export.Check?.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(export.Check?.Seconds, Is.GreaterThan(item.WallCap.TotalSeconds), "the import is under a cap of its own, as a pooled process's is");
            Assert.That(item.ImportCap, Is.EqualTo(ProofPoolOptions.DEFAULT_IMPORT_CAP));
        });
    }

    [Test]
    public void ARunThatDidNotAcceptIsNotExportedTest()
    {
        using var fake = new ProofExportFake();
        var item = fake.Item("sum_true");
        fake.Orders(fake.Payload(), exit: 0);

        var rejected = ProofCheckExports.Written(fake.Setup, item, new ProofCheckResult { Verdict = ProofCheckVerdict.Rejected, Execution = ProofCheckExecution.Completed, Name = "sum_true" });
        var nameless = ProofCheckExports.Written(fake.Setup, item, Accepted(""), ProofDegreeFake.Roomy());
        var cancelled = ProofCheckExports.Written(fake.Setup, item, new ProofCheckResult { Verdict = ProofCheckVerdict.Undetermined, Execution = ProofCheckExecution.Cancelled });

        Assert.Multiple(() =>
        {
            Assert.That(rejected.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(rejected.Reason, Does.Contain("did not accept the item: rejected"));
            Assert.That(nameless.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(cancelled.Outcome, Is.EqualTo(ProofLeanExportOutcome.Cancelled));
            Assert.That(fake.Ran, Is.False, "the exporter never ran");
        });
    }

    #endregion

    #region Tools

    private static ProofCheckResult Accepted(string name)
    {
        return new ProofCheckResult { Verdict = ProofCheckVerdict.Accepted, Execution = ProofCheckExecution.Completed, Name = name, Lean = "4.36.0" };
    }

    #endregion
}
