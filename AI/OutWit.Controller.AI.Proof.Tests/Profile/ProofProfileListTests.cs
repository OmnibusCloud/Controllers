using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The list of a folder's files: its canonical encoding, that nothing but the canonical encoding is
/// read, that the folder's own files make it, and what a look at the sizes finds.
/// </summary>
[TestFixture]
public sealed class ProofProfileListTests
{
    #region Constants

    private const string DIGEST = "2c26b46b68ffc68ff99b453c1d30413413422d706483bfa0f98a5e886266e7ae";

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Encoding Tests

    [Test]
    public void TheEncodingIsOneLineAFileSortedByPathTest()
    {
        var list = new ProofProfileList(
        [
            new ProofProfileEntry("b/c", 3, DIGEST),
            new ProofProfileEntry("a", 12, DIGEST),
            new ProofProfileEntry("b.c", 0, DIGEST),
            new ProofProfileEntry("B", 1, DIGEST)
        ]);
        var expected = $"B\t1\t{DIGEST}\na\t12\t{DIGEST}\nb.c\t0\t{DIGEST}\nb/c\t3\t{DIGEST}\n";

        Assert.Multiple(() =>
        {
            Assert.That(Encoding.UTF8.GetString(list.Encode()), Is.EqualTo(expected), "by the codes of the characters, not by a language");
            Assert.That(list.Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(expected)))));
            Assert.That(list.Bytes, Is.EqualTo(16));
            Assert.That(list.Longest, Is.EqualTo(3));
        });
    }

    [Test]
    public void AListIsReadBackFromItsEncodingTest()
    {
        var list = new ProofProfileList(
        [
            new ProofProfileEntry("bin/lean", 3, DIGEST, ProofProfileMark.Program),
            new ProofProfileEntry("lib/libz.so", 9, DIGEST, ProofProfileMark.Link),
            new ProofProfileEntry("lib/libz.so.1", 1L << 40, DIGEST)
        ]);

        var read = ProofProfileList.Read(list.Encode());

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.Not.Null);
            Assert.That(read!.Entries, Is.EqualTo(list.Entries));
            Assert.That(read.Sha256, Is.EqualTo(list.Sha256));
        });
    }

    [TestCase("", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(empty)")]
    [TestCase("a\t1\tD", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(no last line feed)")]
    [TestCase("a\t1\tD\r\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(carriage return)")]
    [TestCase("b\t1\tD\na\t1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(not sorted)")]
    [TestCase("a\t1\tD\na\t1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a path twice)")]
    [TestCase("a\t01\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a zero before the size)")]
    [TestCase("a\t-1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a size below zero)")]
    [TestCase("a\t 1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a blank before the size)")]
    [TestCase("a\t99999999999999999999\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a size past 64 bits)")]
    [TestCase("a\t1\tE\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(upper-case digits)")]
    [TestCase("a\t1\tabcd\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a short digest)")]
    [TestCase("a\t1\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(two fields)")]
    [TestCase("a\t1\tD\t\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(an empty mark)")]
    [TestCase("a\t1\tD\tz\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(an unknown mark)")]
    [TestCase("a\t1\tD\tx\tx\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(five fields)")]
    [TestCase("../a\t1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(a path out of the folder)")]
    [TestCase("/a\t1\tD\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(an absolute path)")]
    [TestCase("\n", TestName = "AnEncodingThatIsNotCanonicalIsNotReadTest(an empty line)")]
    public void AnEncodingThatIsNotCanonicalIsNotReadTest(string text)
    {
        var encoded = Encoding.UTF8.GetBytes(text.Replace("D", DIGEST, StringComparison.Ordinal).Replace("E", DIGEST.ToUpperInvariant(), StringComparison.Ordinal));

        Assert.That(ProofProfileList.Read(encoded), Is.Null);
    }

    [Test]
    public void BytesThatAreNoTextAreNotReadTest()
    {
        var line = Encoding.UTF8.GetBytes($"a\t1\t{DIGEST}\n");

        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileList.Read([0xEF, 0xBB, 0xBF, .. line]), Is.Null, "a mark of the encoding before it");
            Assert.That(ProofProfileList.Read([0xFF, .. line]), Is.Null, "no UTF-8");
            Assert.That(ProofProfileList.Read(line), Is.Not.Null, "the line itself");
        });
    }

    #endregion

    #region Folder Tests

    [Test]
    public void TheFilesOfAFolderMakeItsListTest()
    {
        m_folder.Write("a/b/c.olean", "foo");
        m_folder.Write("a.txt", "");
        m_folder.Write("z", new string('z', 3 << 20));
        Directory.CreateDirectory(m_folder.In("an empty folder"));
        var read = 0L;

        var list = ProofProfileList.Of(m_folder.Path, bytes => Interlocked.Exchange(ref read, Math.Max(read, bytes)), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(list.Entries.Select(entry => entry.Path), Is.EqualTo(new[] { "a.txt", "a/b/c.olean", "z" }));
            Assert.That(list.Entries[1], Is.EqualTo(new ProofProfileEntry("a/b/c.olean", 3, DIGEST)));
            Assert.That(list.Entries[0].Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData([]))));
            Assert.That(list.Bytes, Is.EqualTo(3 + (3 << 20)));
            Assert.That(read, Is.EqualTo(list.Bytes), "every byte was told of");
        });
    }

    [Test]
    [Platform(Exclude = "Win")]
    [UnsupportedOSPlatform("windows")]
    public void AProgramAndALinkAreMarkedTest()
    {
        var program = m_folder.Write("bin/lean", "foo");
        File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.CreateSymbolicLink(m_folder.In("bin", "link"), "lean");

        var list = ProofProfileList.Of(m_folder.Path, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(list.Entries[0], Is.EqualTo(new ProofProfileEntry("bin/lean", 3, DIGEST, ProofProfileMark.Program)));
            Assert.That(list.Entries[1].Mark, Is.EqualTo(ProofProfileMark.Link));
            Assert.That(list.Entries[1].Size, Is.EqualTo(4), "the length of its target");
            Assert.That(list.Lacks(m_folder.Path), Is.Null);

            File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            Assert.That(list.Lacks(m_folder.Path), Does.Contain("bin/lean"), "a program nobody may run");
            File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            File.Delete(m_folder.In("bin", "link"));
            File.CreateSymbolicLink(m_folder.In("bin", "link"), "elsewhere");
            Assert.That(list.Lacks(m_folder.Path), Does.Contain("bin/link"), "a link that leads elsewhere");
        });
    }

    [Test]
    public void ALookAtTheSizesFindsWhatIsMissingOrOfAnotherSizeTest()
    {
        m_folder.Write("a/one", "one");
        m_folder.Write("a/two", "two");
        m_folder.Write("three", "three");
        var list = ProofProfileList.Of(m_folder.Path, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(list.Lacks(m_folder.Path), Is.Null);

            m_folder.Write("beside", "a file the list does not have");
            Assert.That(list.Lacks(m_folder.Path), Is.Null, "a file beside the list is not looked at");

            File.WriteAllText(m_folder.In("a", "two"), "tw");
            Assert.That(list.Lacks(m_folder.Path), Is.EqualTo("of its 3 files 0 are missing and 1 are not of their size or kind (the first: a/two)"));

            File.Delete(m_folder.In("a", "one"));
            Assert.That(list.Lacks(m_folder.Path), Is.EqualTo("of its 3 files 1 are missing and 1 are not of their size or kind (the first: a/one)"));
            Assert.That(list.Lacks(m_folder.In("nothing here")), Does.StartWith("of its 3 files 3 are missing"));
        });
    }

    [Test]
    public void ACancelEndsTheReadingTest()
    {
        m_folder.Write("a", "one");
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.That(() => ProofProfileList.Of(m_folder.Path, null, source.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    #endregion
}
