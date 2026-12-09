using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// A compiled form's archive taken apart as a node takes it: only the files its manifest lists, each at its module's
/// path and of the SHA-256 the manifest names, nothing outside the folder. Every rule with its refusal, and the honest
/// archive that passes them all.
/// </summary>
[TestFixture]
public sealed class ProofCompiledArchiveTests
{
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

    #region Archive Tests

    [Test]
    public void AnHonestArchiveIsTakenWholeTest()
    {
        var (files, digests) = Files(("Pro", "olean"), ("Pro.Main", "olean"), ("Pro.Main", "olean_server"), ("Pro.Main", "olean_private"), ("Pro.Main", "ir"));
        var zip = Zip(digests.Select(entry => (entry.Key, Content(entry.Key))));

        var (count, bytes) = ProofCompiledArchive.Unpack(zip, files, Target(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(count, Is.EqualTo(5));
            Assert.That(bytes, Is.EqualTo(digests.Keys.Sum(name => Content(name).Length)));
            Assert.That(File.ReadAllBytes(Path.Combine(Target(), "Pro", "Main.olean.server")), Is.EqualTo(Content("Pro/Main.olean.server")));
            Assert.That(Directory.GetFiles(Target(), "*", SearchOption.AllDirectories), Has.Length.EqualTo(5));
        });
    }

    [Test]
    public void AFoldersOwnEntryIsPassedOverTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"));
        var zip = Zip([("Pro/", []), .. digests.Select(entry => (entry.Key, Content(entry.Key)))]);

        Assert.That(ProofCompiledArchive.Unpack(zip, files, Target(), CancellationToken.None).Files, Is.EqualTo(1));
    }

    [TestCase("../Pro/Main.olean", ProofCompiledWords.COMPILED_INVALID, "the part ..")]
    [TestCase("Pro/../../Main.olean", ProofCompiledWords.COMPILED_INVALID, "the part ..")]
    [TestCase("/Pro/Main.olean", ProofCompiledWords.COMPILED_INVALID, "an absolute path")]
    [TestCase("Pro\\Main.olean", ProofCompiledWords.COMPILED_INVALID, "the character \\")]
    [TestCase("C:/Pro/Main.olean", ProofCompiledWords.COMPILED_INVALID, "the character :")]
    [TestCase("Pro/Other.olean", ProofCompiledWords.COMPILED_MISMATCH, "which the manifest does not list")]
    [TestCase("Pro/Main.ilean", ProofCompiledWords.COMPILED_MISMATCH, "which the manifest does not list")]
    public void AnEntryOfAnotherNameIsRefusedTest(string name, string code, string words)
    {
        var (files, digests) = Files(("Pro.Main", "olean"));
        var zip = Zip([.. digests.Select(entry => (entry.Key, Content(entry.Key))), (name, Content("Pro/Main.olean"))]);

        var refusal = Refusal(zip, files);

        Assert.That(refusal.Code, Is.EqualTo(code));
        Assert.That(refusal.Message, Does.Contain(words));
        Assert.That(File.Exists(Path.Combine(m_folder.Path, "Main.olean")), Is.False, "nothing is written outside the folder");
    }

    [Test]
    public void AListedFileUnderOtherCaseIsRefusedTest()
    {
        var (files, _) = Files(("Pro.Main", "olean"));

        var refusal = Refusal(Zip([("pro/Main.olean", Content("Pro/Main.olean"))]), files);

        Assert.That((refusal.Code, refusal.Message.Contains("under other case", StringComparison.Ordinal)), Is.EqualTo((ProofCompiledWords.COMPILED_MISMATCH, true)));
    }

    [Test]
    public void ALinkIsRefusedTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"));
        var zip = Zip(digests.Select(entry => (entry.Key, Encoding.ASCII.GetBytes("/etc/passwd"))), link: "Pro/Main.olean");

        var refusal = Refusal(zip, files);

        Assert.That((refusal.Code, refusal.Message.Contains("is a link", StringComparison.Ordinal)), Is.EqualTo((ProofCompiledWords.COMPILED_INVALID, true)));
    }

    [Test]
    public void AnEntryTwiceIsRefusedTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"));
        var entry = digests.Single();

        var refusal = Refusal(Zip([(entry.Key, Content(entry.Key)), (entry.Key, Content(entry.Key))]), files);

        Assert.That((refusal.Code, refusal.Message.Contains("twice", StringComparison.Ordinal)), Is.EqualTo((ProofCompiledWords.COMPILED_INVALID, true)));
    }

    [Test]
    public void AListedFileTheArchiveLacksIsRefusedTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"), ("Pro.Other", "olean"));

        var refusal = Refusal(Zip(digests.Where(entry => entry.Key != "Pro/Other.olean").Select(entry => (entry.Key, Content(entry.Key)))), files);

        Assert.That((refusal.Code, refusal.Message), Is.EqualTo((ProofCompiledWords.COMPILED_MISMATCH, "the archive does not hold Pro/Other.olean, which the manifest lists")));
    }

    [Test]
    public void AFileOfAnotherDigestIsRefusedAndRemovedTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"));

        var refusal = Refusal(Zip(digests.Select(entry => (entry.Key, Content("another")))), files);

        Assert.Multiple(() =>
        {
            Assert.That((refusal.Code, refusal.Message.Contains("is not the file the manifest names", StringComparison.Ordinal)), Is.EqualTo((ProofCompiledWords.COMPILED_MISMATCH, true)));
            Assert.That(File.Exists(Path.Combine(Target(), "Pro", "Main.olean")), Is.False, "a file of another digest is not left for Lean to read");
        });
    }

    [Test]
    public void FilesPastTheBytesOfACompiledFormAreRefusedTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"), ("Pro.Other", "olean"));
        var zip = Zip(digests.Select(entry => (entry.Key, Content(entry.Key))));
        var most = Content("Pro/Main.olean").Length + Content("Pro/Other.olean").Length;

        Assert.That(ProofCompiledArchive.Unpack(zip, files, Target(), CancellationToken.None, mostBytes: most).Files, Is.EqualTo(2), "at the bound");
        var refusal = Assert.Throws<ProofCompiledRefusal>(() => ProofCompiledArchive.Unpack(zip, files, Target("again"), CancellationToken.None, mostBytes: most - 1))!;
        Assert.That(refusal.Code, Is.EqualTo(ProofCompiledWords.COMPILED_INVALID));
    }

    [Test]
    public void EntriesPastTheirBoundAreRefusedBeforeAnyIsWrittenTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"), ("Pro.Other", "olean"));
        var zip = Zip(digests.Select(entry => (entry.Key, Content(entry.Key))));

        var refusal = Assert.Throws<ProofCompiledRefusal>(() => ProofCompiledArchive.Unpack(zip, files, Target(), CancellationToken.None, mostEntries: 1))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Code, Is.EqualTo(ProofCompiledWords.COMPILED_INVALID));
            Assert.That(Directory.GetFiles(Target(), "*", SearchOption.AllDirectories), Is.Empty);
        });
    }

    [Test]
    public void AFileThatIsNoZipIsRefusedTest()
    {
        var (files, _) = Files(("Pro.Main", "olean"));
        var path = m_folder.In("not.zip");
        File.WriteAllBytes(path, Encoding.ASCII.GetBytes("this is no archive"));

        Assert.That(Refusal(path, files).Code, Is.EqualTo(ProofCompiledWords.COMPILED_INVALID));
    }

    [Test]
    public void ARefusalNamesNoMoreOfAnEntryThanItsBoundTest()
    {
        var (files, digests) = Files(("Pro.Main", "olean"));
        var name = "Pro/" + new string('x', 300) + ".olean";

        var refusal = Refusal(Zip([.. digests.Select(entry => (entry.Key, Content(entry.Key))), (name, Content("x"))]), files);

        Assert.That(refusal.Message.Length, Is.LessThan(ProofCompiledRefusal.NAME_SHOWN + 100));
    }

    #endregion

    #region Tools

    private string Target(string name = "files")
    {
        var path = m_folder.In(name);
        Directory.CreateDirectory(path);
        return path;
    }

    private ProofCompiledRefusal Refusal(string zip, ProofCompiledFiles files)
    {
        return Assert.Throws<ProofCompiledRefusal>(() => ProofCompiledArchive.Unpack(zip, files, Target(), CancellationToken.None))!;
    }

    /// <summary>The files of modules, each of the content its name makes, and their digests by path.</summary>
    private static (ProofCompiledFiles Files, Dictionary<string, string> Digests) Files(params (string Module, string Field)[] entries)
    {
        var modules = new Dictionary<string, ProofReplayManifestModuleData>(StringComparer.Ordinal);
        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (module, field) in entries)
        {
            var data = modules.TryGetValue(module, out var known) ? known : modules[module] = new ProofReplayManifestModuleData { Module = module };
            var ending = ProofCompiledFiles.ENDINGS.Single(kind => kind.Field == field).Ending;
            var path = module.Replace('.', '/') + ending;
            var digest = Convert.ToHexStringLower(SHA256.HashData(Content(path)));
            digests[path] = digest;
            switch (field)
            {
                case "olean": data.Olean = digest; break;
                case "olean_server": data.OleanServer = digest; break;
                case "olean_private": data.OleanPrivate = digest; break;
                default: data.Ir = digest; break;
            }
        }

        foreach (var data in modules.Values)
            data.Olean ??= Convert.ToHexStringLower(SHA256.HashData(Content(data.Module.Replace('.', '/') + ".olean")));

        return (ProofCompiledFiles.Of([.. modules.Values], out _)!, digests);
    }

    private static byte[] Content(string name)
    {
        return Encoding.UTF8.GetBytes("compiled " + name);
    }

    private string Zip(IEnumerable<(string Name, byte[] Content)> entries, string? link = null)
    {
        var path = m_folder.In($"archive-{Guid.NewGuid():N}.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (var (name, content) in entries)
            {
                var entry = zip.CreateEntry(name);
                if (name == link)
                    entry.ExternalAttributes = unchecked((int)(0xA1FFu << 16));

                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return path;
    }

    #endregion
}
