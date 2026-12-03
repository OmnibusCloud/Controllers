using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What a preparation does with what is broken and with what fails: a part that is not whole is made
/// again, once, and never removed under its user; nothing that is not what is pinned is held; and every
/// failure is a sentence without a folder of the machine, after which the next preparation goes on.
/// </summary>
[TestFixture]
public sealed class ProofProfilePreparationFaultTests : ProofProfilePreparationTestBase
{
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
    [TestCase("BuildWhich", "the program the comparator asks could not be built: it fails")]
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
}
