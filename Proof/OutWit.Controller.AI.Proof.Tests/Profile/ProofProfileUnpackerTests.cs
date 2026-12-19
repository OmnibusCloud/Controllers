using System.Formats.Tar;
using System.Runtime.Versioning;
using System.Text;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The unpacking of an archive: the honest shapes come out as they are in it, and every way an
/// entry could leave the folder, write over another or pass the pinned figures is refused, with
/// nothing written outside the folder.
/// </summary>
[TestFixture]
public sealed class ProofProfileUnpackerTests
{
    #region Constants

    private const UnixFileMode PLAIN = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private const UnixFileMode PROGRAM = PLAIN | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private string m_target = "";

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_folder.Write("outside/secret", "not the archive's");
        m_target = m_folder.In("inside", "target");
        Directory.CreateDirectory(m_target);
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Honest Tests

    [Test]
    public void TheFilesComeOutWithoutTheTopFolderTest()
    {
        var unpacker = Unpack(top: true, Folder("lean/"), Folder("lean/bin/"), File("lean/bin/lean", "a program", PROGRAM), File("lean/lib/deep/er/x.olean", "olean"), File("lean/empty", ""));

        Assert.Multiple(() =>
        {
            Assert.That(System.IO.File.ReadAllText(In("bin", "lean")), Is.EqualTo("a program"));
            Assert.That(System.IO.File.ReadAllText(In("lib", "deep", "er", "x.olean")), Is.EqualTo("olean"), "the folders above a file are made without entries of their own");
            Assert.That(new FileInfo(In("empty")).Length, Is.Zero);
            Assert.That(unpacker.Files, Is.EqualTo(3));
            Assert.That(unpacker.Bytes, Is.EqualTo(14));
        });
    }

    [Test]
    public void ANameLongerThanTheHeaderComesOutWholeTest()
    {
        var name = string.Join('/', Enumerable.Repeat("a-folder-of-a-long-name", 6)) + "/file.olean.private";

        Unpack(top: false, new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream([1, 2, 3]) });

        Assert.That(System.IO.File.ReadAllBytes(In(name.Split('/'))), Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void AHardLinkIsTheFileItNamesOnceMoreTest()
    {
        Unpack(top: true, File("lean/bin/a", "shared", PROGRAM), new UstarTarEntry(TarEntryType.HardLink, "lean/bin/b") { LinkName = "lean/bin/a" });

        System.IO.File.WriteAllText(In("bin", "a"), "changed");
        Assert.That(System.IO.File.ReadAllText(In("bin", "b")), Is.EqualTo("shared"), "a copy of its own");
    }

    [Test]
    [Platform(Exclude = "Win")]
    [UnsupportedOSPlatform("windows")]
    public void TheModesAndTheLinksAreKeptTest()
    {
        const UnixFileMode WIDE = PROGRAM | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite | UnixFileMode.SetUser;
        Unpack(top: true,
            File("lean/lib/libz.so.1.3", "a library"), Link("lean/lib/libz.so.1", "libz.so.1.3"), Link("lean/lib/libz.so", "libz.so.1"), Link("lean/lib/up", "../bin"),
            File("lean/bin/lean", "a program", PROGRAM), File("lean/bin/wide", "", WIDE), File("lean/bin/closed", "", UnixFileMode.None));

        Assert.Multiple(() =>
        {
            Assert.That(System.IO.File.GetUnixFileMode(In("lib", "libz.so.1.3")), Is.EqualTo(PLAIN));
            Assert.That(System.IO.File.GetUnixFileMode(In("bin", "lean")), Is.EqualTo(PROGRAM));
            Assert.That(System.IO.File.GetUnixFileMode(In("bin", "wide")), Is.EqualTo(PROGRAM), "not for others to write, and not run as another user");
            Assert.That(System.IO.File.GetUnixFileMode(In("bin", "closed")), Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite), "its owner can always read it and remove it");
            Assert.That(new FileInfo(In("lib", "libz.so")).LinkTarget, Is.EqualTo("libz.so.1"), "a link by its own text");
            Assert.That(System.IO.File.ReadAllText(In("lib", "libz.so")), Is.EqualTo("a library"), "through the links");
            Assert.That(System.IO.File.ReadAllText(In("lib", "up", "lean")), Is.EqualTo("a program"));
        });
    }

    #endregion

    #region Refusal Tests

    [TestCase("../outside/new")]
    [TestCase("/outside/new")]
    [TestCase("a/../../../outside/new")]
    [TestCase("C:/new")]
    [TestCase("..\\..\\outside\\new")]
    [TestCase("nul")]
    [TestCase("a/com1.txt")]
    public void AnEntryThatLeavesTheFolderIsRefusedTest(string name)
    {
        Refused(false, "the archive holds an entry with", File(name, "x"));
    }

    [Test]
    public void TwoEntriesOfOneNameAreRefusedTest()
    {
        Refused(false, "its name is there already", File("a/b", "one"), File("a/b", "two"));
        Assert.That(System.IO.File.ReadAllText(In("a", "b")), Is.EqualTo("one"), "the first was not written over");
    }

    [Test]
    [Platform(Exclude = "Linux")]
    public void TwoNamesThatDifferByCaseAreOneNameWhereTheFileSystemSaysSoTest()
    {
        Refused(false, "its name is there already", File("a/b", "one"), File("A/B", "two"));
    }

    [Test]
    public void AFileInAFoldersPlaceIsRefusedTest()
    {
        Refused(false, "in a folder's place", File("a", "one"), File("a/b", "two"));
    }

    [Test]
    public void AFolderInAFilesPlaceIsRefusedTest()
    {
        Refused(false, "its name is there already", Folder("a/"), File("a", "two"));
    }

    [Test]
    public void AFileBesideTheTopFolderIsRefusedTest()
    {
        Refused(true, "beside the archive's one top folder", File("lean/a", "x"), File("other/b", "y"));
        Refused(true, "beside the archive's one top folder", File("alone", "x"));
    }

    [TestCase("/etc")]
    [TestCase("../../outside")]
    [TestCase("a/../../../outside")]
    public void ALinkOutOfTheFolderIsRefusedTest(string target)
    {
        Refused(false, OperatingSystem.IsWindows() ? "not unpacked on Windows" : "leads out of the archive's own folder", Link("lib/link", target));
        Assert.That(Path.Exists(In("lib", "link")), Is.False);
    }

    [Test]
    [Platform(Exclude = "Win")]
    public void AnEntryBelowALinkIsRefusedTest()
    {
        Refused(false, "in a folder's place", Folder("real/"), Link("link", "real"), File("link/x", "through the link"));
        Assert.That(Path.Exists(In("real", "x")), Is.False);
    }

    [Test]
    [Platform(Exclude = "Win")]
    public void ALinkThroughALinkIsRefusedTest()
    {
        // By the text of its target the second link stays inside: "deep/up" is the top, so its target is one
        // level above it as the file system follows it.
        Refused(false, "leads through another link", Link("deep/up", ".."), Link("two/out", "../deep/up/outside"));
        Assert.That(() => Unpack(top: false, new UstarTarEntry(TarEntryType.SymbolicLink, "fine") { LinkName = "deep2/file" }, File("deep2/file", "x")), Throws.Nothing, "a way through folders alone");
    }

    [Test]
    public void AHardLinkToNothingBeforeItIsRefusedTest()
    {
        Refused(false, "hard link to no file before it", new UstarTarEntry(TarEntryType.HardLink, "a") { LinkName = "b" }, File("b", "x"));
        Refused(false, "with the part ..", new UstarTarEntry(TarEntryType.HardLink, "a") { LinkName = "../../outside/secret" });
    }

    [TestCase(TarEntryType.Fifo)]
    [TestCase(TarEntryType.CharacterDevice)]
    [TestCase(TarEntryType.BlockDevice)]
    public void AnyOtherKindOfEntryIsRefusedTest(TarEntryType type)
    {
        Refused(false, $"of the kind {type}", new UstarTarEntry(type, "a"));
    }

    [Test]
    public void MoreFilesThanPinnedAreRefusedTest()
    {
        Assert.That(Unpack(top: false, 2, 100, File("a", "x"), File("b", "y")).Files, Is.EqualTo(2), "as many as pinned");
        RefusedWithin(2, 100, "more than its 2 files", File("c", "x"), File("d", "y"), File("e", "z"));
        Assert.That(Path.Exists(In("e")), Is.False);
    }

    [Test]
    public void MoreBytesThanPinnedAreRefusedBeforeTheyAreWrittenTest()
    {
        Assert.That(Unpack(top: false, 10, 8, File("a", "12345"), File("b", "678")).Bytes, Is.EqualTo(8), "as many as pinned");
        RefusedWithin(10, 8, "of 8 bytes", File("c", "12345"), File("d", "6789"));
        Assert.That(Path.Exists(In("d")), Is.False);
    }

    [Test]
    public void HardLinksCountWithTheBytesTheyCopyTest()
    {
        RefusedWithin(10, 8, "of 8 bytes", File("a", "12345"), new UstarTarEntry(TarEntryType.HardLink, "b") { LinkName = "a" });
    }

    #endregion

    #region Tools

    private ProofProfileUnpacker Unpack(bool top, params TarEntry[] entries)
    {
        return Unpack(top, 100, 1 << 20, entries);
    }

    private ProofProfileUnpacker Unpack(bool top, long files, long bytes, params TarEntry[] entries)
    {
        using var stream = new MemoryStream();
        using (var writer = new TarWriter(stream, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var entry in entries)
                writer.WriteEntry(entry);
        }

        stream.Position = 0;
        var unpacker = new ProofProfileUnpacker(m_target, top, files, bytes);
        using var tar = new TarReader(stream);
        while (tar.GetNextEntry() is { } entry)
            unpacker.Take(entry, CancellationToken.None);

        unpacker.Finish();
        return unpacker;
    }

    private void Refused(bool top, string why, params TarEntry[] entries)
    {
        Refused(() => Unpack(top, entries), why);
    }

    private void RefusedWithin(long files, long bytes, string why, params TarEntry[] entries)
    {
        Refused(() => Unpack(false, files, bytes, entries), why);
    }

    private void Refused(Action unpack, string why)
    {
        var failure = Assert.Throws<ProofProfileException>(() => unpack());

        Assert.Multiple(() =>
        {
            Assert.That(failure!.Fault, Is.EqualTo(ProofProfileFault.Archive));
            Assert.That(failure.Message, Does.Contain(why));
            Assert.That(failure.Message, Does.Not.Contain(m_folder.Path), "no folder of the machine in the words");
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("outside")), Is.EqualTo(new[] { m_folder.In("outside", "secret") }), "nothing beside the folder");
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("inside")), Is.EqualTo(new[] { m_target }));
        });
    }

    private string In(params string[] parts)
    {
        return Path.Combine([m_target, .. parts]);
    }

    private static UstarTarEntry File(string name, string text, UnixFileMode mode = PLAIN)
    {
        return new UstarTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)), Mode = mode };
    }

    private static UstarTarEntry Folder(string name)
    {
        return new UstarTarEntry(TarEntryType.Directory, name) { Mode = PROGRAM };
    }

    private static UstarTarEntry Link(string name, string target)
    {
        return new UstarTarEntry(TarEntryType.SymbolicLink, name) { LinkName = target, Mode = PROGRAM };
    }

    #endregion
}
