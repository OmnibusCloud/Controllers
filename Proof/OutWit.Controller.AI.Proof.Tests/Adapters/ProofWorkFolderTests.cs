using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// The folder of a call goes when the call ends, with whatever is left in it: also with files that are marked read-only, as
/// git marks those of its packs, and which Windows does not remove as they are.
/// </summary>
[TestFixture]
public sealed class ProofWorkFolderTests
{
    #region Tests

    [TestCase(true, TestName = "{m}(a scope of the host's)")]
    [TestCase(false, TestName = "{m}(a folder of its own)")]
    public void NothingIsLeftOfAFolderWithReadOnlyFilesTest(bool storage)
    {
        using var root = new ProofProfileFolder();
        var services = storage ? new ProofTestServices((typeof(IWitTempStorage), new ProofTestTempStorage(root.In("temp")))) : null;
        string path;
        using (var folder = new ProofWorkFolder(services, "a-call"))
        {
            path = folder.Path;
            var packs = Directory.CreateDirectory(Path.Combine(path, "mathlib", ".git", "objects", "pack")).FullName;
            foreach (var name in new[] { "pack-1.pack", "pack-1.idx" })
            {
                File.WriteAllText(Path.Combine(packs, name), "a pack");
                new FileInfo(Path.Combine(packs, name)).IsReadOnly = true;
            }
        }

        Assert.That(Directory.Exists(path), Is.False);
    }

    #endregion
}
