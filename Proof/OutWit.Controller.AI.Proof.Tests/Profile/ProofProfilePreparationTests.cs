using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The preparation of a profile, on a small one served from the loopback address, with stand-ins of
/// the toolchain's programs: the first one fetches, unpacks, verifies and builds; every later one
/// takes what is held; two at once prepare once; an end at any point is gone on from; and an older
/// version goes when the new one is there and nobody uses the old.
/// </summary>
[TestFixture]
public sealed class ProofProfilePreparationTests : ProofProfilePreparationTestBase
{
    #region First And Later Tests

    [Test]
    public async Task AProfileIsPreparedFromAnEmptyFolderTest()
    {
        var progress = new ProofProfileProgressLog();

        using var answer = await Preparation().RunAsync(progress, CancellationToken.None);

        Assert.That(answer.Reason, Is.Empty);
        var setup = answer.Setup!;
        var fetched = SAMPLE.ToolchainArchive.Length + SAMPLE.LibraryArchive.Length;
        Assert.Multiple(() =>
        {
            Assert.That(answer.IsReady, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(setup.Bin, "lean")), Is.EqualTo("lean 1"));
            Assert.That(setup.SearchPath, Has.Count.EqualTo(3), "Mathlib's own modules, its package's, and the controller's");
            Assert.That(setup.SearchPath[0], Is.EqualTo(Path.Combine(setup.Profile, ".lake", "build", "lib", "lean")));
            Assert.That(setup.SearchPath[1], Is.EqualTo(Path.Combine(setup.Profile, ".lake", "packages", "batteries", ".lake", "build", "lib", "lean")));
            Assert.That(File.ReadAllBytes(Path.Combine(setup.SearchPath[2], "WitProof.olean")), Is.EqualTo(SAMPLE.Module));
            Assert.That(File.Exists(setup.Repl), Is.True);
            Assert.That(setup.Tools.Select(folder => File.Exists(Path.Combine(folder, ProofProfilePartWhich.Program))), Is.EqualTo(new[] { true }), "what the comparator asks on its path is ours alone");
            Assert.That(ProofProfileList.Of(setup.Profile, null, CancellationToken.None).Entries, Is.EqualTo(SAMPLE.Manifest.Entries), "every file of the manifest and no other: what Lean does not read is gone");

            Assert.That(answer.Report.FetchedBytes, Is.EqualTo(fetched));
            Assert.That(progress.PlannedBytes, Is.EqualTo(fetched));
            Assert.That(m_server.Sent, Is.EqualTo(fetched));
            Assert.That(progress.Steps, Is.EqualTo(new[]
            {
                "Toolchain Look", "Toolchain Fetch", "Toolchain Unpack", "Toolchain Verify", "Library Fetch", "Library Unpack", "Library Verify", "Module Build", "Loop Build", "Which Build"
            }));
            Assert.That(progress.Of("Library Fetch")[^1], Is.EqualTo(((long)SAMPLE.LibraryArchive.Length, (long)SAMPLE.LibraryArchive.Length)));
            Assert.That(progress.Of("Toolchain Unpack").Select(told => told.Done), Is.Ordered.And.Not.Empty);
            Assert.That(progress.Of("Library Verify")[^1].Done, Is.EqualTo(SAMPLE.Manifest.Bytes));
            Assert.That(answer.Report.Said, Is.Empty, "nothing was found or continued");
            Assert.That(m_tools.Unpacks, Is.EqualTo(2), "in batches");
        });
        OnlyTheStore();
        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "fetch")), Is.Empty, "the archives are gone once what they hold is held");
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty);
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(5));
            Assert.That(File.ReadAllText(Path.Combine(Path.GetDirectoryName(setup.Profile)!, "LICENSE")), Is.EqualTo("Mathlib's licence"), "the licence stays beside the library");
        });
    }

    [Test]
    public async Task ASecondPreparationFetchesAndBuildsNothingTest()
    {
        using var first = await Preparation().RunAsync(null, CancellationToken.None);
        var (sent, requests) = (m_server.Sent, m_server.Requests.Count);
        var progress = new ProofProfileProgressLog();

        using var second = await Preparation().RunAsync(progress, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(second.IsReady, Is.True);
            Assert.That(second.Report.Steps, Is.Empty);
            Assert.That(second.Report.FetchedBytes, Is.Zero);
            Assert.That((m_server.Sent, m_server.Requests.Count), Is.EqualTo((sent, requests)));
            Assert.That((m_tools.Unpacks, m_tools.Modules, m_tools.Loops), Is.EqualTo((2, 1, 1)));
            Assert.That(progress.Steps, Is.EqualTo(new[] { "Toolchain Look" }));
            Assert.That(progress.PlannedBytes, Is.Zero);
            Assert.That(second.Setup!.SearchPath, Is.EqualTo(first.Setup!.SearchPath));
        });
    }

    [Test]
    public async Task TwoAtOncePrepareOnceTest()
    {
        var waits = 0;
        var progress = new ProofProfileProgressLog
        {
            OnStep = (_, stage) =>
            {
                if (stage == ProofProfileStage.Wait)
                    Interlocked.Increment(ref waits);
            }
        };

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Preparation().RunAsync(progress, CancellationToken.None)));

        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.Fault), Is.All.EqualTo(ProofProfileFault.None));
            Assert.That(waits, Is.EqualTo(3), "the others waited");
            Assert.That(m_server.Requests, Has.Count.EqualTo(2));
            Assert.That((m_tools.Modules, m_tools.Loops), Is.EqualTo((1, 1)));
            Assert.That(answers.Select(answer => answer.Setup!.Root).Distinct().Count(), Is.EqualTo(1));
        });
        Dispose(answers);
    }

    [Test]
    public async Task AWaitForAnotherPreparationCanBeCancelledTest()
    {
        using var at = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        m_tools.Before = (_, _) =>
        {
            at.Set();
            go.Wait();
            return null;
        };
        var first = Preparation().RunAsync(null, CancellationToken.None);
        Assert.That(at.Wait(TimeSpan.FromMinutes(1)), Is.True, "the first has the store and is at work");
        using var source = new CancellationTokenSource();
        var progress = new ProofProfileProgressLog
        {
            OnStep = (_, stage) =>
            {
                if (stage == ProofProfileStage.Wait)
                    source.Cancel();
            }
        };

        using var second = await Preparation(tools: new ProofProfileToolsFake(SAMPLE)).RunAsync(progress, source.Token);
        go.Set();
        using var whole = await first;

        Assert.Multiple(() =>
        {
            Assert.That(second.Fault, Is.EqualTo(ProofProfileFault.Cancelled));
            Assert.That(whole.IsReady, Is.True, "the first was not touched by it");
        });
    }

    #endregion

    #region Ended In The Middle Tests

    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Fetch))]
    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Unpack))]
    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Verify))]
    [TestCase(nameof(ProofProfilePartKind.Library), nameof(ProofProfileStage.Fetch))]
    [TestCase(nameof(ProofProfilePartKind.Library), nameof(ProofProfileStage.Unpack))]
    [TestCase(nameof(ProofProfilePartKind.Library), nameof(ProofProfileStage.Verify))]
    [TestCase(nameof(ProofProfilePartKind.Module), nameof(ProofProfileStage.Build))]
    [TestCase(nameof(ProofProfilePartKind.Loop), nameof(ProofProfileStage.Build))]
    [TestCase(nameof(ProofProfilePartKind.Which), nameof(ProofProfileStage.Build))]
    public async Task AfterACancelTheNextPreparationGoesOnTest(string partName, string stageName)
    {
        var (part, stage) = (Enum.Parse<ProofProfilePartKind>(partName), Enum.Parse<ProofProfileStage>(stageName));
        using var source = new CancellationTokenSource();
        m_tools.Before = (_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return null;
        };
        var progress = new ProofProfileProgressLog
        {
            OnStep = (at, step) => CancelAt(at == part && step == stage && step is not (ProofProfileStage.Fetch or ProofProfileStage.Unpack)),
            OnBytes = (at, step, done, total) => CancelAt(at == part && step == stage && done >= total / 2)
        };

        using (var ended = await Preparation().RunAsync(progress, source.Token))
        {
            Assert.That(ended.Fault, Is.EqualTo(ProofProfileFault.Cancelled));
            Assert.That(ended.Setup, Is.Null);
        }

        Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty, "what was half made is gone");
        var sent = m_server.Sent;
        using var next = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(next.IsReady, Is.True, next.Reason);
            Assert.That(ProofProfileList.Of(next.Setup!.Profile, null, CancellationToken.None).Sha256, Is.EqualTo(SAMPLE.Manifest.Sha256));
            Assert.That(m_server.Sent, Is.LessThan(sent + SAMPLE.ToolchainArchive.Length + SAMPLE.LibraryArchive.Length), "not from the start");
            if (stage == ProofProfileStage.Fetch)
                Assert.That(next.Report.Said, Has.Exactly(1).StartsWith($"{part}: the fetch went on from the "));
            else if (stage is ProofProfileStage.Unpack or ProofProfileStage.Verify)
                Assert.That(next.Report.Said, Has.Exactly(1).EqualTo($"{part}: the archive was there whole, left by an earlier preparation; it is unpacked again"));
            else
                Assert.That(next.Report.FetchedBytes, Is.Zero);
        });

        void CancelAt(bool here)
        {
            if (here)
                source.Cancel();
        }
    }

    [Test]
    public async Task AnArchiveLeftBesideItsPartIsRemovedTest()
    {
        // A process that ended between the last step of a part and the removal of its archive.
        using var first = await Preparation().RunAsync(null, CancellationToken.None);
        File.WriteAllBytes(m_folder.In("store", "fetch", ProofProfileSample.Digest(SAMPLE.LibraryArchive)[..24]), SAMPLE.LibraryArchive);

        using var second = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(second.IsReady, Is.True);
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "fetch")), Is.Empty);
        });
    }

    #endregion

    #region Uses Tests

    [Test]
    public async Task AConfirmationTakesTheToolchainAloneTest()
    {
        var progress = new ProofProfileProgressLog();

        using var answer = await Preparation().RunAsync(progress, CancellationToken.None, ProofProfileUse.Confirm);

        Assert.That(answer.Reason, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(progress.Steps, Is.EqualTo(new[] { "Toolchain Look", "Toolchain Fetch", "Toolchain Unpack", "Toolchain Verify", "Which Build" }));
            Assert.That(m_server.Sent, Is.EqualTo(SAMPLE.ToolchainArchive.Length), "nothing of the library is fetched");
            Assert.That(progress.PlannedBytes, Is.EqualTo(SAMPLE.ToolchainArchive.Length));
            Assert.That(File.Exists(Path.Combine(answer.Setup!.Tools.Single(), ProofProfilePartWhich.Program)), Is.True);
            Assert.That((answer.Setup.Profile, answer.Setup.Repl, answer.Setup.SearchPath.Count), Is.EqualTo(("", "", 0)));
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(2));
        });

        using var whole = await Preparation().RunAsync(null, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(whole.IsReady, Is.True, whole.Reason);
            Assert.That(whole.Report.FetchedBytes, Is.EqualTo(SAMPLE.LibraryArchive.Length), "the toolchain is there already");
            Assert.That(m_tools.Whiches, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task APreparationForAConfirmationLeavesTheRestOfTheProfileTest()
    {
        using (var whole = await Preparation().RunAsync(null, CancellationToken.None))
            Assert.That(whole.IsReady, Is.True, whole.Reason);

        using (var small = await Preparation().RunAsync(null, CancellationToken.None, ProofProfileUse.Confirm))
        {
            Assert.That(small.Report.Steps, Is.Empty);
            Assert.That(small.Report.Said, Is.Empty, "nothing was removed, though nobody uses the library now");
        }

        using var again = await Preparation().RunAsync(null, CancellationToken.None);
        Assert.That(again.Report.Steps, Is.Empty);
    }

    [Test]
    public async Task APreparationForAConfirmationLeavesTheLibraryHalfFetchedTest()
    {
        using var source = new CancellationTokenSource();
        var progress = new ProofProfileProgressLog
        {
            OnBytes = (part, stage, done, total) =>
            {
                if (part == ProofProfilePartKind.Library && stage == ProofProfileStage.Fetch && done >= total / 2)
                    source.Cancel();
            }
        };
        using (var ended = await Preparation().RunAsync(progress, source.Token))
            Assert.That(ended.Fault, Is.EqualTo(ProofProfileFault.Cancelled));

        using (var small = await Preparation().RunAsync(null, CancellationToken.None, ProofProfileUse.Confirm))
            Assert.That(small.IsReady, Is.True, small.Reason);

        using var whole = await Preparation().RunAsync(null, CancellationToken.None);
        Assert.That(whole.Report.Said, Has.Exactly(1).StartsWith("Library: the fetch went on from the "));
    }

    #endregion

    #region Versions Tests

    [Test]
    public async Task AnOlderVersionGoesWhenTheNewOneIsThereAndNobodyUsesItTest()
    {
        var next = new ProofProfileSample(2, 1 << 16);
        using var old = await Preparation().RunAsync(null, CancellationToken.None);
        var tools = new ProofProfileToolsFake(next) { Before = (program, _) => program == "BuildLoop" ? "it fails" : null };

        using (var failed = await Preparation(next, tools).RunAsync(null, CancellationToken.None))
        {
            Assert.That(failed.Fault, Is.EqualTo(ProofProfileFault.Program));
            Assert.That(Directory.Exists(old.Setup!.Root), Is.True, "the new one is not in place yet");
        }

        tools.Before = null;
        using var first = await Preparation(next, tools).RunAsync(null, CancellationToken.None);
        Assert.That(first.IsReady, Is.True);
        Assert.That(File.Exists(old.Setup!.Repl), Is.True, "the old one is used");

        old.Dispose();
        using var second = await Preparation(next, tools).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(second.Report.FetchedBytes, Is.Zero);
            Assert.That(second.Report.Said, Has.Count.EqualTo(5).And.All.StartsWith("removed what is no longer needed: "));
            Assert.That(Directory.Exists(old.Setup.Root), Is.False);
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(5));
            Assert.That(File.ReadAllText(Path.Combine(second.Setup!.Bin, "lean")), Is.EqualTo("lean 2"));
        });
    }

    #endregion

    #region Tools

    /// <summary>Nothing beside the store was written or removed.</summary>
    private void OnlyTheStore()
    {
        Assert.That(Directory.GetFileSystemEntries(m_folder.Path).Select(Path.GetFileName), Is.EquivalentTo(new[] { "beside", "store" }));
        Assert.That(Directory.GetFileSystemEntries(m_folder.In("beside")), Has.Length.EqualTo(1));
    }

    private static void Dispose(IEnumerable<ProofProfileAnswer> answers)
    {
        foreach (var answer in answers)
            answer.Dispose();
    }

    #endregion
}
