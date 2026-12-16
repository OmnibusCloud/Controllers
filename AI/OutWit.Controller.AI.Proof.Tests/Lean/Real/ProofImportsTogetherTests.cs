using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// What it costs that no more processes begin their import of the profile at once than the commit free then holds,
/// measured on the build server: the same short items in fresh processes, all asked for at once, under the
/// admission's rule and under the one before it, which counted what the page files may still grow by as free; each
/// twice, from a machine whose page files have gone back to their size. It prints the wall time, the seconds of a
/// process, how many began together and what the machine ended, and holds the runs of the admission's rule to a
/// verdict for every item. On Linux the two rules are one.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.MEMORY)]
[Order(2)]
[NonParallelizable]
public sealed class ProofImportsTogetherTests
{
    #region Constants

    private const int ITEMS = 9;
    private const string STATEMENT = "theorem wit_together : (2 : Nat) + 2 = 4 := by ";

    /// <summary>How long the page files are waited for, at most.</summary>
    private static readonly TimeSpan SETTLE = TimeSpan.FromMinutes(2);

    #endregion

    #region Measure Tests

    [Test]
    public void WhatImportsThatBeginTogetherCostIsMeasuredTest()
    {
        var setup = ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build);
        Assert.That(build.Built, Is.True, build.Said);
        var folder = Path.Combine(ProofLeanData.Work(), "together");
        var limit = ProofDegreeMachine.Current().CommitLimit;

        var held = new List<ProofCheckResult>();
        foreach (var now in new[] { true, false, true, false })
        {
            Settle(limit);
            var results = Run(setup, folder, now ? "as the commit free now holds" : "as the page files may grow", new ProofDegreeAdmission(now ? ProofDegreeMachine.Current : Grown));
            if (now)
                held.AddRange(results);
        }

        ProofLeanGolden.Remove(folder);
        Assert.That(held.Select(result => result.Verdict), Is.All.EqualTo(ProofCheckVerdict.Accepted), "under the admission's rule every item has its verdict on its first run");
    }

    #endregion

    #region Tools

    private static List<ProofCheckResult> Run(ProofLeanSetup setup, string folder, string rule, ProofDegreeAdmission admission)
    {
        using var end = new CancellationTokenSource();
        var most = 0;
        var limit = 0L;
        var watching = Task.Run(() =>
        {
            while (!end.IsCancellationRequested)
            {
                most = Math.Max(most, admission.Importing);
                limit = Math.Max(limit, ProofDegreeMachine.Current().CommitLimit);
                Thread.Sleep(50);
            }
        });

        var watch = Stopwatch.StartNew();
        var runs = Enumerable.Range(0, ITEMS).Select(index => Task.Factory.StartNew(() => ProofLeanRun.Check(setup, Item(Path.Combine(folder, "item-" + index)), admission: admission),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        Task.WaitAll(runs);
        var seconds = watch.Elapsed.TotalSeconds;
        end.Cancel();
        watching.Wait();

        var results = runs.Select(run => run.Result).ToList();
        var each = results.Select(result => result.Seconds).Order().ToList();
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{ITEMS} items at once, imports begun {rule}: {seconds:F0} s; a process: median {each[each.Count / 2]:F1} s, most {each[^1]:F1} s; ")
            + string.Create(CultureInfo.InvariantCulture, $"at most {most} inside their import, {admission.Budget} processes at once; the commit limit went to {limit / (double)(1L << 30):F1} GiB; ")
            + string.Join(", ", results.GroupBy(result => result.Verdict == ProofCheckVerdict.Accepted ? "accepted" : $"{result.Execution} ({result.Cause})").Select(group => $"{group.Key} {group.Count()}")));
        return results;
    }

    /// <summary>Waits until the page files have gone back to their size, or for a while.</summary>
    private static void Settle(long limit)
    {
        var watch = Stopwatch.StartNew();
        while (ProofDegreeMachine.Current().CommitLimit > limit && watch.Elapsed < SETTLE)
            Thread.Sleep(TimeSpan.FromSeconds(1));
    }

    /// <summary>The machine's figures with what its page files may still grow by counted as their size: what the rule before saw.</summary>
    private static ProofDegreeMachine Grown()
    {
        var machine = ProofDegreeMachine.Current();
        return new ProofDegreeMachine
        {
            Platform = machine.Platform,
            Cores = machine.Cores,
            TotalMemory = machine.TotalMemory,
            AvailableMemory = machine.AvailableMemory,
            CommitLimit = machine.CommitLimit + machine.PageFileGrowth,
            CommitCharge = machine.CommitCharge
        };
    }

    private static ProofLeanItem Item(string folder)
    {
        var challenge = ProofLangSanitizer.Challenge(STATEMENT + "sorry").Value!;
        var solution = ProofLangSanitizer.Solution(challenge, STATEMENT + "norm_num").Value!;
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem
        {
            Folder = folder,
            Assembly = ProofLangAssembler.Assemble(header, solution),
            ImportLines = header.Imports.Count + 1,
            HardCap = ProofLeanData.HardCap()
        };
    }

    #endregion
}
