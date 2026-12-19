using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The export by the exporter, without Lean (the stand-in of <see cref="ProofExportFake"/>): what
/// it writes is the export, byte for byte with its SHA-256, and the pre-check accepts it; it runs
/// in the module's folder with that folder on its search path and the toolchain's root named; an
/// export the pre-check refuses is a refusal with the rule's code, not a verdict; an exporter that
/// ended on its own with an exit other than 0 (as one that could not read a compiled file of the
/// profile on a machine short of memory does) is run once more, and gives the export then; one that
/// ends so twice, an export past its bound, a module that is not there, a cancel and a machine that
/// can never hold the exporter give no export, and what the exporter said is kept without a folder
/// of the machine.
/// </summary>
[TestFixture]
public sealed class ProofLeanExportTests
{
    #region Export Tests

    [Test]
    public void TheExportIsWhatTheExporterWroteAndPassesThePrecheckTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);
        var payload = File.ReadAllBytes(Path.Combine(fake.ItemFolder, "payload.ndjson"));

        var export = Run(fake, Request(fake, "sum_true", lean: "4.36.0"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Exported), export.Reason);
            Assert.That(export.Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(payload))));
            Assert.That(export.Bytes, Is.EqualTo(payload.LongLength));
            Assert.That(File.ReadAllBytes(export.Path), Is.EqualTo(payload));
            Assert.That(export.Precheck!.IsAccepted, Is.True);
            Assert.That(export.Precheck.Sha256, Is.EqualTo(export.Sha256));
            Assert.That(export.Reason, Is.Empty);
        });
    }

    [Test]
    public void TheExporterRunsWithTheModulesFolderOnItsSearchPathTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);

        Run(fake, Request(fake, "sum_true"));
        var environment = fake.Environment();

        Assert.Multiple(() =>
        {
            Assert.That(fake.Arguments(), Is.EqualTo(new[] { "item", "--", "sum_true", "propext" }));
            Assert.That(environment[ProofLeanEnvironment.LEAN_SYSROOT], Is.EqualTo(fake.Setup.Root));
            Assert.That(environment[ProofLeanEnvironment.LEAN_PATH].Split(Path.PathSeparator), Is.EqualTo(new[] { fake.Setup.SearchPath[0], fake.ItemFolder }));
            Assert.That(environment, Does.Not.ContainKey(ProofLeanEnvironment.NONCE));
        });
    }

    [Test]
    public void AnExportWithoutTheTheoremIsRefusedWithTheRulesCodeTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);

        var export = Run(fake, Request(fake, "not_there"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Refused));
            Assert.That(export.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.THEOREM_MISSING));
            Assert.That(export.Reason, Does.StartWith("the pre-check refused the export: theorem_missing"));
            Assert.That(export.Sha256, Is.Not.Empty, "a refused export still has its digest");
            Assert.That(fake.Runs, Is.EqualTo(1), "an export the pre-check refuses is not made again");
        });
    }

    [Test]
    public void AnExportOfAnotherLeanIsRefusedTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);

        var export = Run(fake, Request(fake, "sum_true", lean: "4.37.0"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Refused));
            Assert.That(export.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.META_INVALID));
        });
    }

    [Test]
    public void AnExporterThatFailsGivesNoExportAndItsWordsWithoutFoldersTest()
    {
        using var fake = new ProofExportFake();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        fake.Orders(fake.Payload(), exit: 1, stderr: $"PANIC at {fake.ItemFolder}/item.olean and {home}/x and /opt/other/secret/y.lean");

        var export = Run(fake, Request(fake, "sum_true"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(export.Reason, Does.StartWith("the exporter ended with 1; it said: PANIC at <item>/item.olean and <home>/x and y.lean"));
            Assert.That(export.Path, Is.Empty);
            Assert.That(File.Exists(Path.Combine(fake.ItemFolder, ProofLeanExportRequest.DEFAULT_FILE)), Is.False, "a part of an export is not left");
            Assert.That(fake.Runs, Is.EqualTo(2), "an exporter that ends so once more is not run a third time");
        });
    }

    [Test]
    public void AnExporterThatCouldNotReadTheProfileIsRunOnceMoreTest()
    {
        using var fake = new ProofExportFake();
        fake.OrdersAfterAFirstRun(1, "uncaught exception: failed to read file '/profile/Mathlib/Order/Basic.olean.private'", fake.Payload(), exit: 0);
        var payload = File.ReadAllBytes(Path.Combine(fake.ItemFolder, "payload.ndjson"));

        var export = Run(fake, Request(fake, "sum_true"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Exported), export.Reason);
            Assert.That(export.Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(payload))));
            Assert.That(export.Precheck!.IsAccepted, Is.True);
            Assert.That(fake.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public void AnExportPastItsBoundIsNoExportTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);

        var export = Run(fake, new ProofLeanExportRequest { Folder = fake.ItemFolder, Module = "item", Targets = ["sum_true"], Theorem = "sum_true", Cap = 100 });

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(export.Reason, Does.StartWith("the export is larger than 100 bytes"));
            Assert.That(fake.Runs, Is.EqualTo(1), "an export past its bound is not made again");
        });
    }

    [Test]
    public void NoModuleNoExportTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);
        File.Delete(Path.Combine(fake.ItemFolder, ProofLeanRun.COMPILED));

        var export = Run(fake, Request(fake, "sum_true"));

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(export.Reason, Is.EqualTo("there is no compiled module item to export from"));
            Assert.That(fake.Ran, Is.False);
        });
    }

    [Test]
    public void ACancelledExportIsCancelledTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        var export = ProofLeanExport.Run(fake.Setup, Request(fake, "sum_true"), ProofDegreeFake.Roomy(), cancel.Token);

        Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Cancelled));
    }

    [Test]
    public void AMachineThatCanNeverHoldTheExporterGivesNoExportTest()
    {
        using var fake = new ProofExportFake();
        fake.Orders(fake.Payload(), exit: 0);
        var small = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4)).Admission();

        var export = ProofLeanExport.Run(fake.Setup, Request(fake, "sum_true"), small);

        Assert.Multiple(() =>
        {
            Assert.That(export.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed));
            Assert.That(export.Reason, Does.StartWith("the machine cannot hold the exporter: this machine cannot run check"));
            Assert.That(fake.Ran, Is.False);
        });
    }

    #endregion

    #region Tools

    private static ProofLeanExportRequest Request(ProofExportFake fake, string theorem, string? lean = null)
    {
        return new ProofLeanExportRequest { Folder = fake.ItemFolder, Module = "item", Targets = [theorem, "propext"], Theorem = theorem, Lean = lean };
    }

    private static ProofLeanExportResult Run(ProofExportFake fake, ProofLeanExportRequest request)
    {
        return ProofLeanExport.Run(fake.Setup, request, ProofDegreeFake.Roomy());
    }

    #endregion
}
