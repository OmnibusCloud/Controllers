using System.Text;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The names a packed file of Mathlib's cache unpacks to, read from its head: the bytes are laid out as those the cache
/// serves are (the form, a hash, the trace's path, the hashes it keeps, a comment, then each part's path before its data).
/// </summary>
[TestFixture]
public sealed class ProofProfilePackedTests
{
    #region Constants

    private const string MODULE = ".lake/build/lib/lean/Mathlib/Logic/Basic";

    #endregion

    #region Head Tests

    [TestCase("LTR3", true, ".olean.private")]
    [TestCase("LTR3", false, ".olean")]
    [TestCase("LTAR", false, ".olean")]
    public void TheLongestFileLeanReadsIsKnownFromTheHeadTest(string form, bool whole, string longest)
    {
        Assert.That(ProofProfilePacked.Longest(Head("./" + MODULE, form, whole)), Is.EqualTo((MODULE + longest).Length), "without the ./ the unpacker's names begin with");
    }

    [Test]
    public void AnotherModulesPrivatePartIsNotItsOwnTest()
    {
        var head = Head("./" + MODULE, whole: false).Concat(Encoding.ASCII.GetBytes("./.lake/build/lib/lean/Mathlib/Logic/Other.olean.private\0")).ToArray();

        Assert.That(ProofProfilePacked.Longest(head), Is.EqualTo((MODULE + ".olean").Length));
    }

    [TestCase("")]
    [TestCase("LTR3")]
    [TestCase("LTR3\u0001\u0001\u0001\u0001\u0001\u0001\u0001\u0001./a.trace")]
    [TestCase("LTR3\u0001\u0001\u0001\u0001\u0001\u0001\u0001\u0001./a.olean\0")]
    [TestCase("{\"a file of another form\":\"./a.trace\"}\0")]
    public void AHeadOfAnotherFormSaysNothingTest(string text)
    {
        Assert.That(ProofProfilePacked.Longest(Encoding.ASCII.GetBytes(text)), Is.Zero);
    }

    [Test]
    public void AFileIsReadByItsHeadAloneTest()
    {
        using var folder = new ProofProfileFolder();
        var file = folder.In("one.ltar");
        File.WriteAllBytes(file, [.. Head("./" + MODULE), .. new byte[1 << 20]]);

        Assert.That(ProofProfilePacked.Longest(file), Is.EqualTo((MODULE + ".olean.private").Length));
    }

    #endregion

    #region Tools

    /// <summary>The first bytes of a packed file of one module.</summary>
    /// <param name="module">The module's files without their endings, as the packed file names them.</param>
    /// <param name="form">The form's four bytes.</param>
    /// <param name="whole">Whether the module has its further parts (<c>.olean.server</c>, <c>.olean.private</c>).</param>
    /// <returns>The bytes.</returns>
    internal static byte[] Head(string module, string form = "LTR3", bool whole = true)
    {
        var hash = Enumerable.Repeat((byte)0xC5, 8).ToArray();
        var text = new List<byte>([.. Encoding.ASCII.GetBytes(form), .. hash, .. Encoding.ASCII.GetBytes(module + ".trace\0"), 4, .. hash, .. hash]);
        text.AddRange(Encoding.ASCII.GetBytes("git=mathlib4@0123456789abcdef0123456789abcdef01234567\0\0" + module + ".olean\0"));
        if (whole)
            text.AddRange(Encoding.ASCII.GetBytes($"\u0005\0{module}.olean.server\0\0{module}.olean.private\0"));

        return [.. text, 0x23, 0x97, 1, 0, 0, 0, 0, 0];
    }

    #endregion
}
