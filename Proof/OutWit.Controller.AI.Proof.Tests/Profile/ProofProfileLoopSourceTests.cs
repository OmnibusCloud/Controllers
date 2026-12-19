using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The sources of the read-eval-print loop the assembly carries, held to the commit they are from: git
/// names every file and every folder by the SHA-1 of what it holds, so the names computed from the
/// carried files must be those of the commit's own tree. <c>repl-tree.tsv</c> is the list of the
/// commit's top folder; the name of that folder is the SHA-1 of the list, and the workflow of the
/// profile asks git whether the commit has it.
/// </summary>
[TestFixture]
public sealed class ProofProfileLoopSourceTests
{
    #region Constants

    /// <summary>The name git gives the top folder of the commit (<c>git rev-parse COMMIT^{tree}</c>).</summary>
    public const string TREE = "c716ce31bf49584e6038f83416fe5fee06d401cc";

    private const string FOLDER = "REPL";

    #endregion

    #region Tests

    [Test]
    public void EveryFileIsThatOfTheCommitTest()
    {
        var top = Top();
        var names = ProofProfileLoopSource.Names();

        Assert.Multiple(() =>
        {
            Assert.That(Tree(top.Select(entry => (entry.Mode, entry.Name, entry.Hash))), Is.EqualTo(TREE), "the list is the top folder of the commit");
            foreach (var name in names.Where(name => !name.Contains('/')))
                Assert.That(Blob(ProofProfileLoopSource.Read(name)), Is.EqualTo(top.Single(entry => entry.Name == name).Hash), name);

            Assert.That(TreeOf(FOLDER, names), Is.EqualTo(top.Single(entry => entry.Name == FOLDER).Hash), "every file of the program's folder, and no other");
        });
    }

    [Test]
    public void EverythingTheProgramIsBuiltFromIsCarriedTest()
    {
        // The commit's top folder holds the rest too: its tests, its readme, what editors and build servers read.
        string[] left = [".github", ".gitignore", ".vscode", "README.md", "Test.lean", "test", "test.sh"];
        var carried = ProofProfileLoopSource.Names().Select(name => name.Split('/')[0]).Distinct();

        Assert.Multiple(() =>
        {
            Assert.That(carried, Is.EquivalentTo(Top().Select(entry => entry.Name).Except(left)));
            Assert.That(ProofProfileLoopSource.Names(), Does.Contain("LICENSE").And.Contain("lakefile.toml").And.Contain("lake-manifest.json").And.Contain("REPL/Main.lean"));
            Assert.That(ProofProfileLoopSource.Names(), Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
        });
    }

    [Test]
    public void TheSourcesAreMadeForTheProfilesLeanAndNeedNothingElseTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Text("lean-toolchain").Trim(), Is.EqualTo("leanprover/lean4:v" + ProofProfilePins.LEAN_VERSION));
            Assert.That(Text("lake-manifest.json"), Does.Contain("\"packages\": []"), "no package is fetched");
            Assert.That(Text("lakefile.toml"), Does.Contain($"name = \"{ProofProfileLoopSource.PROGRAM}\""));
        });
    }

    [Test]
    public void TheSourcesAreWrittenAsTheyAreTest()
    {
        using var folder = new ProofProfileFolder();

        ProofProfileLoopSource.Write(folder.Path);

        Assert.That(ProofProfileList.Of(folder.Path, null, CancellationToken.None).Sha256, Is.EqualTo(ProofProfileLoopSource.List.Sha256));
    }

    #endregion

    #region Tools

    private static string Text(string name)
    {
        return Encoding.UTF8.GetString(ProofProfileLoopSource.Read(name));
    }

    /// <summary>The commit's top folder: the mode, the name and the hash of every entry.</summary>
    private static List<(string Mode, string Name, string Hash)> Top()
    {
        return File.ReadAllLines(Path.Combine(ProofTestPaths.TestsFolder(), "Profile", "repl-tree.tsv"))
            .Where(line => line.Length > 0)
            .Select(line => line.Split('\t'))
            .Select(fields => (fields[0], fields[3], fields[2]))
            .ToList();
    }

    /// <summary>The name of a carried folder, from the files below it: plain files and folders alone, as the commit has them.</summary>
    private static string TreeOf(string folder, IReadOnlyList<string> names)
    {
        var entries = new List<(string Mode, string Name, string Hash)>();
        foreach (var part in names.Where(name => name.StartsWith(folder + "/", StringComparison.Ordinal)).Select(name => name[(folder.Length + 1)..]).GroupBy(rest => rest.Split('/')[0]))
        {
            var path = folder + "/" + part.Key;
            entries.Add(names.Contains(path) ? ("100644", part.Key, Blob(ProofProfileLoopSource.Read(path))) : ("040000", part.Key, TreeOf(path, names)));
        }

        return Tree(entries);
    }

    /// <summary>git's name of a folder: its entries in git's order (a folder as if its name ended with a slash), each its mode, its name and its hash.</summary>
    private static string Tree(IEnumerable<(string Mode, string Name, string Hash)> entries)
    {
        using var content = new MemoryStream();
        foreach (var (mode, name, hash) in entries.OrderBy(entry => entry.Mode == "040000" ? entry.Name + "/" : entry.Name, StringComparer.Ordinal))
        {
            content.Write(Encoding.UTF8.GetBytes($"{mode.TrimStart('0')} {name}\0"));
            content.Write(Convert.FromHexString(hash));
        }

        return Named("tree", content.ToArray());
    }

    private static string Blob(byte[] bytes)
    {
        return Named("blob", bytes);
    }

    private static string Named(string kind, byte[] content)
    {
        return Convert.ToHexStringLower(SHA1.HashData([.. Encoding.ASCII.GetBytes($"{kind} {content.Length}\0"), .. content]));
    }

    #endregion
}
