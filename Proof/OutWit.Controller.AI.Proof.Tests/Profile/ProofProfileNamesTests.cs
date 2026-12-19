using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The names an archive may unpack to: every rule with what it refuses, the shapes of Lean's and
/// Mathlib's own names, and where a link may lead. The same on every platform.
/// </summary>
[TestFixture]
public sealed class ProofProfileNamesTests
{
    #region Name Tests

    [TestCase("bin/lean")]
    [TestCase("bin/lean.exe")]
    [TestCase("LICENSE")]
    [TestCase("lib/libc++abi.so.1")]
    [TestCase(".lake/build/lib/lean/Mathlib/Algebra/Group/Basic.olean.private")]
    [TestCase(".lake/packages/Qq/.lake/build/lib/lean/Qq.ir")]
    [TestCase("a name with blanks/and (brackets)")]
    [TestCase("console/comma/nullable/auxiliary.h")]
    [TestCase("com10/lpt.txt")]
    [TestCase("...a/..b/c..d")]
    public void AnHonestNameIsTakenTest(string name)
    {
        Assert.That(ProofProfileNames.Refusal(name), Is.Null);
    }

    [TestCase("", "empty name")]
    [TestCase("/etc/passwd", "absolute")]
    [TestCase("//server/share", "absolute")]
    [TestCase("a//b", "empty part")]
    [TestCase("a/", "empty part")]
    [TestCase("./a", "the part .")]
    [TestCase("a/./b", "the part .")]
    [TestCase("..", "the part ..")]
    [TestCase("../a", "the part ..")]
    [TestCase("a/../../b", "the part ..")]
    [TestCase("a/..", "the part ..")]
    [TestCase("C:/Windows/a", "the character :")]
    [TestCase("a:stream", "the character :")]
    [TestCase("..\\a", "the character \\")]
    [TestCase("\\\\server\\share", "the character \\")]
    [TestCase("a*", "the character *")]
    [TestCase("a?", "the character ?")]
    [TestCase("a|b", "the character |")]
    [TestCase("a<b", "the character <")]
    [TestCase("a>b", "the character >")]
    [TestCase("a\"b", "the character \"")]
    [TestCase("a\nb", "plain ASCII")]
    [TestCase("a\0b", "plain ASCII")]
    [TestCase("a\u007fb", "plain ASCII")]
    [TestCase("a./b", "ends with a dot")]
    [TestCase("a/b ", "ends with a dot or a blank")]
    [TestCase("nul", "a device")]
    [TestCase("a/NUL.txt", "a device")]
    [TestCase("a/aux.h/b", "a device")]
    [TestCase("COM1", "a device")]
    [TestCase("lpt9.tar.gz", "a device")]
    [TestCase("con .txt", "a device")]
    [TestCase("CONIN$", "a device")]
    public void ANameThatLeavesTheFolderOrIsNoFileIsRefusedTest(string name, string why)
    {
        Assert.That(ProofProfileNames.Refusal(name), Does.Contain(why));
    }

    [Test]
    public void ANameBeyondAsciiOrTooLongIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileNames.Refusal("a" + (char)0xE9), Does.Contain("plain ASCII"), "one letter in two spellings is two files on one platform and one on another");
            Assert.That(ProofProfileNames.Refusal("a" + (char)0x202E + "b"), Does.Contain("plain ASCII"));
            Assert.That(ProofProfileNames.Refusal(new string('a', ProofProfileNames.LONGEST)), Is.Null);
            Assert.That(ProofProfileNames.Refusal(new string('a', ProofProfileNames.LONGEST + 1)), Does.Contain("characters"));
        });
    }

    #endregion

    #region Link Tests

    [TestCase("lib/libz.so", "libz.so.1.3", "lib/libz.so.1.3")]
    [TestCase("lib/a/b", "../c", "lib/c")]
    [TestCase("lib/a/b", "../../bin/c", "bin/c")]
    [TestCase("lib/a", "..", "")]
    [TestCase("lib/a", "../", "")]
    [TestCase("a", "b/c", "b/c")]
    public void ALinkInsideLeadsWhereItSaysTest(string link, string target, string leads)
    {
        Assert.That(ProofProfileNames.Target(link, target), Is.EqualTo(leads));
    }

    [TestCase("lib/a", "/etc/passwd")]
    [TestCase("lib/a", "../../etc")]
    [TestCase("a", "..")]
    [TestCase("a", "../b")]
    [TestCase("lib/a", "b/../../../c")]
    [TestCase("lib/a", "b/../c")]
    [TestCase("lib/a", "./c")]
    [TestCase("lib/a", "C:/c")]
    [TestCase("lib/a", "..\\..\\c")]
    [TestCase("lib/a", "")]
    public void ALinkThatLeadsOutOrTurnsOnItsWayIsRefusedTest(string link, string target)
    {
        Assert.That(ProofProfileNames.Target(link, target), Is.Null);
    }

    #endregion
}
