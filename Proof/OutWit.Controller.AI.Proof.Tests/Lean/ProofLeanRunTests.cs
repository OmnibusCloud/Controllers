using System.Diagnostics;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// An item in a fresh process, without Lean (the stand-in of <see cref="ProofPoolFake"/>): the profile's import and the
/// item have a cap each. An item whose import takes longer than its own cap gets its verdict; one that never ends is
/// ended by its own cap after the import, not by the two together; an import that never ends, or fails, leaves the
/// item without a verdict for want of the profile. The share of the machine is one of an import's until the process
/// has said that the import ended.
/// </summary>
[TestFixture]
public sealed class ProofLeanRunTests
{
    #region Constants

    private static readonly TimeSpan SECOND = TimeSpan.FromSeconds(1);

    #endregion

    #region Fields

    private string m_folder = null!;
    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-lean-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
        m_setup = ProofPoolFake.RequireSetup(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(m_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Cap Tests

    [Test]
    public void AnItemWhoseImportOutlastsItsHardCapGetsItsVerdictTest()
    {
        // The import alone takes longer than the hard cap of a second and its five.
        var item = ProofPoolFake.Item("wit_run_slow_import", "import 8000", m_folder, hardCap: SECOND);

        var result = Check(item);

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.Seconds, Is.GreaterThan(item.WallCap.TotalSeconds), "the time of its import is not the item's");
        });
    }

    [Test]
    public void AnItemThatNeverEndsIsEndedByItsOwnCapAfterItsImportTest()
    {
        var item = ProofPoolFake.Item("wit_run_hang", "import 3000 fake:hang", m_folder, hardCap: SECOND);

        var result = Check(item);

        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Execution, result.Cause), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout, ProofCheckCause.None)));
            Assert.That(result.Seconds, Is.GreaterThan(3 + item.WallCap.TotalSeconds - 0.5), "its whole cap, from the end of the import");
            Assert.That(result.Seconds, Is.LessThan(60), "and not the ten minutes an import may take");
        });
    }

    [Test]
    public void AnImportThatNeverEndsIsTheMachinesWantTest()
    {
        var item = ProofPoolFake.Item("wit_run_mute", "mute", m_folder, hardCap: TimeSpan.FromMinutes(5), importCap: TimeSpan.FromSeconds(2));

        var result = Check(item);

        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Cause), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckCause.ProfileNotLoaded)));
            Assert.That(ProofCheckRows.IsUnavailable(result), Is.True, "the row says that Lean could not be had, not that the item ran out of its time");
            Assert.That(ProofLeanRetry.IsEndedByMachine(result), Is.False, "an import that had its minutes is not run again");
            Assert.That(result.Seconds, Is.LessThan(60));
        });
    }

    [Test]
    public void AnImportThatFailsIsAProfileThatDidNotLoadTest()
    {
        var result = Check(ProofPoolFake.Item("wit_run_broken", "broken", m_folder));

        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Execution, result.Cause), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, ProofCheckCause.ProfileNotLoaded)));
            Assert.That(ProofLeanRetry.IsEndedByMachine(result), Is.True, "and is run once more");
        });
    }

    #endregion

    #region Report Tests

    [Test]
    public void AnItemWithMoreErrorsThanLeansOwnLimitKeepsItsReportTest()
    {
        var result = Check(ProofPoolFake.Item("wit_run_many_errors", "errors 150", m_folder));

        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Execution), Is.EqualTo((ProofCheckVerdict.Rejected, ProofCheckExecution.Completed)));
            Assert.That(result.SolutionErrors, Is.EqualTo(150), "every error was reported, and none that says Lean stopped");
            Assert.That(result.SolutionHeartbeats, Is.EqualTo(30), "the report came behind them, as it does from a pooled process");
        });
    }

    #endregion

    #region Share Tests

    [Test]
    public void TheShareIsOneOfAnImportUntilTheProcessSpeaksTest()
    {
        var admission = ProofDegreeFake.Roomy();
        var item = ProofPoolFake.Item("wit_run_share", "import 2000 fake:work 3000", m_folder);

        var run = Task.Run(() => ProofLeanRun.Check(m_setup, item, admission: admission));
        Assert.That(SpinWait.SpinUntil(() => admission.Importing == 1, TimeSpan.FromSeconds(20)), Is.True, "the process imports");
        var after = SpinWait.SpinUntil(() => admission.Importing == 0, TimeSpan.FromSeconds(20)) ? admission.Held : -1;

        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(1), "its import ended, and it runs on with its share");
            Assert.That(run.Result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(admission.Held, Is.Zero);
        });
    }

    #endregion

    #region Tools

    private ProofCheckResult Check(ProofLeanItem item)
    {
        var watch = Stopwatch.StartNew();
        var result = ProofLeanRun.Check(m_setup, item, admission: ProofDegreeFake.Roomy());
        TestContext.Out.WriteLine($"{ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}, {result.Cause} in {result.Seconds:F1} s of {watch.Elapsed.TotalSeconds:F1} s: {result.FirstError}");
        return result;
    }

    #endregion
}
