using System.Diagnostics;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The preparation of a profile, on a small one served from the loopback address, with stand-ins of
/// the toolchain's programs: the first one fetches, unpacks, verifies and builds; every later one
/// takes what is held; two at once prepare once; an end at any point is gone on from; what is broken
/// is made again, once; and every failure is a sentence without a folder of the machine.
/// </summary>
[TestFixture]
public sealed class ProofProfilePreparationTests
{
    #region Fields

    private static readonly ProofProfileSample SAMPLE = new();

    private ProofProfileFolder m_folder = null!;
    private ProofProfileServer m_server = null!;
    private ProofProfileFetcher m_fetcher = null!;
    private ProofProfileToolsFake m_tools = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_folder.Write("beside/file", "not the store's");
        m_server = new ProofProfileServer();
        m_fetcher = new ProofProfileFetcher(new ProofProfileFetchPolicy { Barren = 3, Delay = TimeSpan.FromMilliseconds(1), Stall = TimeSpan.FromSeconds(10) });
        m_tools = new ProofProfileToolsFake(SAMPLE);
    }

    [TearDown]
    public void TearDown()
    {
        m_fetcher.Dispose();
        m_server.Dispose();
        m_folder.Dispose();
    }

    #endregion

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
            Assert.That(ProofProfileList.Of(setup.Profile, null, CancellationToken.None).Entries, Is.EqualTo(SAMPLE.Manifest.Entries), "every file of the manifest and no other: what Lean does not read is gone");

            Assert.That(answer.Report.FetchedBytes, Is.EqualTo(fetched));
            Assert.That(progress.PlannedBytes, Is.EqualTo(fetched));
            Assert.That(m_server.Sent, Is.EqualTo(fetched));
            Assert.That(progress.Steps, Is.EqualTo(new[]
            {
                "Toolchain Look", "Toolchain Fetch", "Toolchain Unpack", "Toolchain Verify", "Library Fetch", "Library Unpack", "Library Verify", "Module Build", "Loop Build"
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
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(4));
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

    #region Repair Tests

    [TestCase("bin/lean", nameof(ProofProfilePartKind.Toolchain))]
    [TestCase(".lake/build/lib/lean/Mathlib/M1.olean", nameof(ProofProfilePartKind.Library))]
    public async Task AFileCutShortIsFoundAndThePartIsMadeAgainOnceTest(string name, string kindName)
    {
        var kind = Enum.Parse<ProofProfilePartKind>(kindName);
        using (var first = await Preparation().RunAsync(null, CancellationToken.None))
        {
            var file = ProofProfilePaths.Of(kind == ProofProfilePartKind.Toolchain ? first.Setup!.Root : first.Setup!.Profile, name);
            using var stream = new FileStream(file, FileMode.Open);
            stream.SetLength(stream.Length - 1);
        }

        var sent = m_server.Sent;
        using var repaired = await Preparation().RunAsync(null, CancellationToken.None);
        using var after = await Preparation().RunAsync(null, CancellationToken.None);

        var archive = kind == ProofProfilePartKind.Toolchain ? SAMPLE.ToolchainArchive.Length : SAMPLE.LibraryArchive.Length;
        Assert.Multiple(() =>
        {
            Assert.That(repaired.IsReady, Is.True, repaired.Reason);
            Assert.That(repaired.Report.Said[0], Does.StartWith($"{kind}: what the store held of it is not whole").And.Contain(name).And.EndWith("it is made again"));
            Assert.That(repaired.Report.Said, Has.Some.StartsWith("removed what is no longer needed: "), "the broken one");
            Assert.That(m_server.Sent - sent, Is.EqualTo(archive), "that part, once");
            Assert.That(after.Report.Steps, Is.Empty);
            Assert.That(after.Report.Said, Is.Empty);
        });
    }

    [Test]
    public async Task ABrokenPartGivesItsDiskBackBeforeItIsMadeAgainTest()
    {
        string held;
        using (var first = await Preparation().RunAsync(null, CancellationToken.None))
        {
            held = first.Setup!.Profile;
            File.Delete(Path.Combine(first.Setup.SearchPath[0], "Mathlib", "M1.olean"));
        }

        var there = true;
        using var repaired = await Preparation(free: _ =>
        {
            there = Directory.Exists(held);
            return 1L << 40;
        }).RunAsync(null, CancellationToken.None);

        Assert.That(repaired.IsReady, Is.True, repaired.Reason);
        Assert.That(there, Is.False, "it was gone when the free disk was asked for");
    }

    [Test]
    public async Task ABuiltFileWithOtherContentsIsBuiltAgainTest()
    {
        using (var first = await Preparation().RunAsync(null, CancellationToken.None))
        {
            var program = File.ReadAllBytes(first.Setup!.Repl);
            program[0] ^= 1;
            File.WriteAllBytes(first.Setup.Repl, program);
            var module = Path.Combine(first.Setup.SearchPath[^1], "WitProof.olean");
            File.WriteAllBytes(module, new byte[SAMPLE.Module.Length]);
        }

        using var repaired = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(repaired.IsReady, Is.True);
            Assert.That((m_tools.Modules, m_tools.Loops), Is.EqualTo((2, 2)), "small files are read whole, not by their size alone");
            Assert.That(File.ReadAllBytes(Path.Combine(repaired.Setup!.SearchPath[^1], "WitProof.olean")), Is.EqualTo(SAMPLE.Module));
            Assert.That(repaired.Report.FetchedBytes, Is.Zero);
        });
    }

    [Test]
    public async Task ABrokenPartInUseIsNotRemovedUnderItsUserTest()
    {
        using var user = await Preparation().RunAsync(null, CancellationToken.None);
        var held = user.Setup!.Root;
        File.Delete(Path.Combine(held, "LICENSE"));

        using var other = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(other.IsReady, Is.True);
            Assert.That(other.Setup!.Root, Is.Not.EqualTo(held), "made again beside it");
            Assert.That(File.Exists(Path.Combine(held, "bin", "lean")), Is.True, "and what is used stays");
        });

        user.Dispose();
        using var later = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.That(Directory.Exists(held), Is.False, "until nobody uses it");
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
            Assert.That(second.Report.Said, Has.Count.EqualTo(4).And.All.StartsWith("removed what is no longer needed: "));
            Assert.That(Directory.Exists(old.Setup.Root), Is.False);
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(4));
            Assert.That(File.ReadAllText(Path.Combine(second.Setup!.Bin, "lean")), Is.EqualTo("lean 2"));
        });
    }

    #endregion

    #region Failure Tests

    [Test]
    public async Task TooLittleDiskIsRefusedWithTheNumbersBeforeAnythingIsFetchedTest()
    {
        using var answer = await Preparation(free: _ => 1 << 30).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Disk));
            Assert.That(answer.Reason, Does.StartWith($"the store's volume has {1 << 30} bytes free, and the profile needs ")
                .And.Contain($"{SAMPLE.ToolchainArchive.Length + SAMPLE.LibraryArchive.Length} to fetch").And.Contain($"with {1 << 30} left free"));
            Assert.That(m_server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task AHeldProfileAsksForNoDiskTest()
    {
        using var first = await Preparation().RunAsync(null, CancellationToken.None);
        using var second = await Preparation(free: _ => 0).RunAsync(null, CancellationToken.None);

        Assert.That(second.IsReady, Is.True);
    }

    [Test]
    public async Task AWrongArchiveIsNotUnpackedTest()
    {
        var set = SAMPLE.Served(m_server);
        var wrong = (byte[])SAMPLE.ToolchainArchive.Clone();
        wrong[^1] ^= 1;
        m_server.Serve("toolchain-1", new ProofProfileServerFile(wrong));

        using var answer = await Preparation(set).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Digest));
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "parts")), Is.Empty);
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "fetch")), Is.Empty);
        });
    }

    [Test]
    public async Task AnArchiveWithOtherFilesThanPinnedIsNotHeldTest()
    {
        // The archive is the pinned one, and what it unpacks to is not what is pinned of it.
        var set = SAMPLE.Served(m_server);
        var tree = set.Toolchain.Tree;
        var other = new ProofProfileSet
        {
            Toolchain = new ProofProfileToolchain
            {
                Version = "1", Archive = set.Toolchain.Archive,
                Tree = new ProofProfileTree { Files = tree.Files, Bytes = tree.Bytes, Longest = tree.Longest, Sha256 = new string('0', 64) }
            },
            Library = set.Library, ModuleSha256 = set.ModuleSha256, ModuleBytes = set.ModuleBytes
        };

        using var answer = await Preparation(other).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Contents));
            Assert.That(answer.Reason, Does.Contain(tree.Sha256).And.Contain("is not the pinned one"));
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "parts")), Is.Empty);
        });
    }

    [Test]
    public async Task AFileThatUnpacksOtherwiseIsNotHeldTest()
    {
        m_tools.Before = (program, _) =>
        {
            // A file beside the manifest's goes, and one of the manifest's is another.
            if (program == "Unpack" && m_tools.Unpacks == 2)
                File.WriteAllText(Directory.GetFiles(m_folder.In("store", "staging"), "M1.olean", SearchOption.AllDirectories).Single(), "another");

            return null;
        };

        using var answer = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Contents));
            Assert.That(answer.Reason, Does.Contain($"0 of its {SAMPLE.Manifest.Entries.Count} files are missing and 1 are others (the first: .lake/build/lib/lean/Mathlib/M1.olean)"));
        });
    }

    [TestCase("Unpack", "the library could not be unpacked: it fails")]
    [TestCase("BuildModule", "the controller's Lean module could not be built: it fails")]
    [TestCase("BuildLoop", "the read-eval-print loop could not be built: it fails")]
    public async Task AFailingProgramIsAFailureInWordsAndIsTriedAgainByTheNextTest(string program, string words)
    {
        m_tools.Before = (running, _) => running == program ? "it fails" : null;
        using (var answer = await Preparation().RunAsync(null, CancellationToken.None))
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Program));
            Assert.That(answer.Reason, Is.EqualTo(words));
        }

        m_tools.Before = null;
        using var next = await Preparation().RunAsync(null, CancellationToken.None);
        Assert.That(next.IsReady, Is.True);
        Assert.That(next.Report.FetchedBytes, Is.Zero, "nothing is fetched twice");
    }

    [Test]
    public async Task AnotherModuleThanThePinnedOneIsNotHeldTest()
    {
        using var answer = await Preparation(tools: new ProofProfileToolsFake(new ProofProfileSample(3, 1024))).RunAsync(null, CancellationToken.None);

        Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Contents));
        Assert.That(answer.Reason, Does.StartWith("the controller's Lean module as built here is not the pinned one"));
    }

    [Test]
    public async Task AMachineWithoutAToolchainIsToldSoTest()
    {
        var store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));

        using var answer = await new ProofProfilePreparation(null, store, m_fetcher, m_tools).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Platform));
            Assert.That(answer.Reason, Is.EqualTo($"no Lean toolchain is pinned for {ProofProfilePlatforms.Current}"));
        });
    }

    [Test]
    public async Task AStoreTooDeepForLeanOnWindowsIsRefusedBeforeAnythingIsFetchedTest()
    {
        var deep = m_folder.In(new string('d', 100), new string('e', 100));
        var store = new ProofProfileStore(new ProofProfileRootFixed(deep));

        using var answer = await new ProofProfilePreparation(SAMPLE.Served(m_server), store, m_fetcher, m_tools).RunAsync(null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(OperatingSystem.IsWindows() ? ProofProfileFault.PathTooLong : ProofProfileFault.None));
            if (OperatingSystem.IsWindows())
            {
                Assert.That(answer.Reason, Does.Contain($"its own path has {deep.Length} characters").And.Contain($"none past {ProofProfilePreparation.WINDOWS_LONGEST}").And.Not.Contain("ddd"));
                Assert.That(m_server.Requests, Is.Empty);
            }
        });
    }

    #endregion

    #region Tools

    private ProofProfilePreparation Preparation(ProofProfileSet? set = null, ProofProfileToolsFake? tools = null, Func<string, long>? free = null)
    {
        return new ProofProfilePreparation(set ?? SAMPLE.Served(m_server), new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store"))), m_fetcher, tools ?? m_tools, free ?? (_ => 1L << 40));
    }

    private ProofProfilePreparation Preparation(ProofProfileSample sample, ProofProfileToolsFake tools)
    {
        return Preparation(sample.Served(m_server), tools);
    }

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
