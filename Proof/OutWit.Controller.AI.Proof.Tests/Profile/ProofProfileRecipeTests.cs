using System.Formats.Tar;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The recipe of the asset and the controller agree on what they both write and read: the manifest
/// the recipe's program makes of a folder is the list the controller makes of it, byte for byte, and
/// the archive the recipe packs is one the controller unpacks, the same bytes at every packing.
/// </summary>
[TestFixture]
public sealed class ProofProfileRecipeTests
{
    #region Fields

    private ProofProfileFolder m_folder = null!;
    private string m_python = "";

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_python = ProofHostPrograms.Python() ?? "";
        if (m_python.Length > 0)
            return;

        if (ProofTestPaths.OnBuildServer)
            Assert.Fail("No Python is on the build server's path.");

        Assert.Ignore("No Python is on this machine's path.");
    }

    [TearDown]
    public void TearDown()
    {
        m_folder?.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void TheRecipesManifestIsTheControllersListTest()
    {
        Environment();

        var said = Recipe("manifest.py", "make", m_folder.In("environment"), m_folder.In("manifest.tsv"));

        var manifest = File.ReadAllBytes(m_folder.In("manifest.tsv"));
        var listed = ProofProfileList.Read(manifest)!;
        var all = ProofProfileList.Of(m_folder.In("environment"), null, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.Not.Null, "its bytes are the canonical encoding");
            Assert.That(listed.Entries, Is.EqualTo(all.Entries.Where(entry => entry.Path.Contains(ProofProfileLibrary.MODULES, StringComparison.Ordinal) && !entry.Path.EndsWith(".ilean", StringComparison.Ordinal)
                && !entry.Path.EndsWith(".trace", StringComparison.Ordinal) && !entry.Path.EndsWith(".hash", StringComparison.Ordinal))), "the files Lean reads, as the controller reads them");
            Assert.That(listed.Entries, Has.Count.EqualTo(7));
            Assert.That(said, Does.Contain("MANIFEST_SHA256=" + listed.Sha256).And.Contain($"MANIFEST_FILES={listed.Entries.Count}").And.Contain($"MANIFEST_BYTES={listed.Bytes}")
                .And.Contain($"MANIFEST_LONGEST={listed.Longest}").And.Contain($"UNPACKED_BYTES={all.Bytes}"));
            Assert.That(said, Does.Contain("MANIFEST_OLEAN_SHA256=" + Kind(listed, ".olean")).And.Contain("MANIFEST_OLEAN_PRIVATE_SHA256=" + Kind(listed, ".olean.private"))
                .And.Contain("MANIFEST_OLEAN_SERVER_SHA256=" + Kind(listed, ".olean.server")).And.Contain("MANIFEST_IR_SHA256=" + Kind(listed, ".ir", ".ir.sig")));
        });
    }

    [Test]
    public void TheRecipeHoldsAFolderToAManifestTest()
    {
        Environment();
        Recipe("manifest.py", "make", m_folder.In("environment"), m_folder.In("manifest.tsv"));
        Assert.That(Run("manifest.py", "hold", m_folder.In("environment"), m_folder.In("manifest.tsv")).Exit, Is.Zero);

        m_folder.Write("environment/.lake/build/lib/lean/Mathlib/A.olean", "a changed file");

        var held = Run("manifest.py", "hold", m_folder.In("environment"), m_folder.In("manifest.tsv"));
        Assert.That(held.Exit, Is.Not.Zero);
        Assert.That(held.Output, Does.Contain("Mathlib/A.olean"));
    }

    [Test]
    public void TheRecipesArchiveIsUnpackedAndIsTheSameBytesEveryTimeTest()
    {
        foreach (var (name, text) in new[] { ("b", "second"), ("a", "first"), ("c", new string('c', 2000)) })
            m_folder.Write($"packed/000000000000000{name}.ltar", text);

        m_folder.Write("packed/curl-8.0", "a program the cache tool keeps beside its files");
        m_folder.Write("manifest.tsv", "the manifest");
        m_folder.Write("LICENSE", "the licence");
        m_folder.Write("notices.txt", "the notices");
        string[] arguments = [m_folder.In("packed"), m_folder.In("manifest.tsv"), m_folder.In("LICENSE"), m_folder.In("notices.txt")];

        var said = Recipe("pack.py", [.. arguments, m_folder.In("one.tar")]);
        File.SetLastWriteTimeUtc(m_folder.In("LICENSE"), DateTime.UtcNow.AddYears(-3));
        Recipe("pack.py", [.. arguments, m_folder.In("two.tar")]);

        var archive = File.ReadAllBytes(m_folder.In("one.tar"));
        Directory.CreateDirectory(m_folder.In("out"));
        var unpacker = new ProofProfileUnpacker(m_folder.In("out"), top: false, 6, archive.Length);
        using (var tar = new TarReader(new MemoryStream(archive)))
        {
            while (tar.GetNextEntry() is { } entry)
                unpacker.Take(entry, CancellationToken.None);
        }

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_folder.In("two.tar")), Is.EqualTo(archive));
            Assert.That(said, Does.Contain("ASSET_SHA256=" + ProofProfileSample.Digest(archive)).And.Contain($"ASSET_BYTES={archive.Length}").And.Contain("LTAR_FILES=3").And.Contain("LTAR_BYTES=2011"));
            Assert.That(ProofProfileWalk.Files(m_folder.In("out")).Select(file => file.Path).Order(StringComparer.Ordinal), Is.EqualTo(new[]
            {
                ProofProfileLibrary.LICENCE, ProofProfileLibrary.NOTICES, "ltar/000000000000000a.ltar", "ltar/000000000000000b.ltar", "ltar/000000000000000c.ltar", ProofProfileLibrary.MANIFEST
            }));
            Assert.That(File.ReadAllText(m_folder.In("out", "ltar", "000000000000000c.ltar")), Has.Length.EqualTo(2000));
            Assert.That(File.ReadAllText(m_folder.In("out", "manifest.tsv")), Is.EqualTo("the manifest"));
        });
    }

    #endregion

    #region Tools

    /// <summary>A folder as the packed files unpack: what Lean reads of a module of Mathlib and one of a package, and what it does not.</summary>
    private void Environment()
    {
        foreach (var module in new[] { ".lake/build/lib/lean/Mathlib/A", ".lake/packages/Qq/.lake/build/lib/lean/Qq" })
        {
            foreach (var kind in new[] { ".olean", ".olean.private", ".ilean", ".trace" })
                m_folder.Write("environment/" + module + kind, module + kind);
        }

        m_folder.Write("environment/.lake/build/lib/lean/Mathlib/A.olean.server", "server");
        m_folder.Write("environment/.lake/build/lib/lean/Mathlib/A.ir", "ir");
        m_folder.Write("environment/.lake/build/lib/lean/Mathlib/A.ir.sig", "the signatures of ir");
        m_folder.Write("environment/.lake/build/lib/lean/Mathlib/A.ir.sig.hash", "a hash of Lake's");
        m_folder.Write("environment/.lake/build/ir/Mathlib/A.c", "a C file");
        m_folder.Write("environment/elsewhere/B.olean", "a compiled file that is in no library folder");
    }

    private static string Kind(ProofProfileList manifest, params string[] suffixes)
    {
        return new ProofProfileList(manifest.Entries.Where(entry => entry.Path[entry.Path.LastIndexOf('/')..] is var name && suffixes.Contains(name[name.IndexOf('.')..]))).Sha256;
    }

    private string Recipe(string program, params string[] arguments)
    {
        var (exit, output, error) = Run(program, arguments);
        Assert.That(exit, Is.Zero, error);
        return output;
    }

    private (int Exit, string Output, string Error) Run(string program, params string[] arguments)
    {
        return ProofHostPrograms.Run(m_python, ["-I", Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", "OutWit.Controller.AI.Proof.Assets", "mathlib", program), .. arguments]);
    }

    #endregion
}
