using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Compiled.Real;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A replay profile on Windows where a client keeps it, below the user's own folder, as the workflow names it
/// (<see cref="ProofCompiledRig.TEMP_VARIABLE"/>): Carleson's revision's profile made with Mathlib's own tool, in a scope
/// of the temp storage as the activity takes one; the revision's parts then taken away, and the profile taken by key as a
/// machine takes it that did not make it; and a small project of that revision exported, checked and replayed on it, and
/// one of the <c>check</c> profile's revision beside it. The record states the longest path of the store as it was.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofProfileReal.DEEP)]
[NonParallelizable]
[Platform("Win")]
public sealed class ProofProfileDeepRealTests
{
    #region Constants

    /// <summary>The project whose revision's profile is made.</summary>
    private const string REVISION = "carleson";

    /// <summary>The small project of core Lean on that revision, and on the <c>check</c> profile's (probe.py).</summary>
    private const string SMALL = "probe-" + REVISION;

    private const string SMALL_PINNED = "probe";

    #endregion

    #region Deep Tests

    [Test]
    public async Task AReplayProfileIsMadeTakenAndUsedWhereAClientKeepsItTest()
    {
        using var rig = ProofCompiledRig.Require();
        var store = rig.Node.Store;
        TestContext.Out.WriteLine($"the store's folder has {store.Folder.Length} characters: {store.Folder}");

        var made = await rig.MakeAsync(REVISION);
        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo(("", "")), "the profile is made here");

        // What a machine has that did not make the profile: nothing of its revision.
        var removed = store.Remove(store.Parts().Where(folder => ProofProfileRecord.Read(folder)?.Kind is ProofProfilePartKind.Release or ProofProfilePartKind.Cache));
        Assert.That(removed, Has.Count.EqualTo(2), "the revision's release and its compiled files");

        var taken = await rig.PrepareAsync(made.Profile);
        var longest = Longest(store.Folder);
        var replayed = await ReplayAsync(rig, SMALL, made.Profile);
        var pinned = await rig.PrepareAsync(null);
        var replayedPinned = await ReplayAsync(rig, SMALL_PINNED, null);
        foreach (var line in rig.Log.Lines)
            TestContext.Out.WriteLine(line.Text);

        rig.Record("deep", new
        {
            store = store.Folder.Length, longest = longest.Length, longest_of = longest[(store.Folder.Length + 1)..],
            taken = new { taken.Prepared, taken.FaultCode, taken.FaultMessage, taken.Seconds, taken.FetchedBytes },
            replayed = replayed.ToString(), pinned = new { pinned.Prepared, pinned.FaultMessage, pinned.Seconds }, replayed_pinned = replayedPinned.ToString()
        });

        var whole = new Replayed("", ProofResultWords.COMPLETED, "", ProofRunWords.PASSED, "", ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, 4);
        Assert.Multiple(() =>
        {
            Assert.That((taken.Prepared, taken.FaultMessage), Is.EqualTo((ProofPreparationData.PROFILE, "")), "the profile is taken by key");
            Assert.That(replayed, Is.EqualTo(whole), "the small project of the revision");
            Assert.That((pinned.Prepared, pinned.FaultMessage), Is.EqualTo((ProofPreparationData.PROFILE, "")), "the check profile");
            Assert.That(replayedPinned, Is.EqualTo(whole), "the small project of the check profile's revision");
        });
    }

    #endregion

    #region Tools

    /// <summary>A small project through both activities of the compiled form, each in a scope of the temp storage.</summary>
    private static async Task<Replayed> ReplayAsync(ProofCompiledRig rig, string project, ProofProfileRefData? profile)
    {
        var kit = rig.Kit(project);
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, profile));
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, profile));
        return new Replayed(export.FaultMessage, export.Execution, export.Refusal, export.CheckOutcome, replay.FaultMessage, replay.Execution, replay.Outcome, replay.Accepted);
    }

    /// <summary>The longest path of a file the store holds.</summary>
    private static string Longest(string folder)
    {
        return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).MaxBy(path => path.Length)!;
    }

    private sealed record Replayed(string ExportFault, string Export, string Refusal, string? Check, string ReplayFault, string Replay, string Outcome, int Accepted);

    #endregion
}
