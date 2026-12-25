using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Check;

/// <summary>
/// The normalisation of a kept message, on messages that hold each kind of path of each
/// platform: the item's folder, the profile's, the toolchain's and the homes replaced by their
/// tokens in any spelling (either separator, any case of a drive letter, doubled backslashes,
/// <c>\\?\</c>, a <c>file:</c> address with its escapes); any other absolute path (Linux, macOS,
/// a drive, a share, a device path, an address) cut to its last part; a formula's slash, a
/// relative path and a web address left alone; then the cut to 1,024 characters, never inside a
/// surrogate pair, after the normalisation. Normalising twice changes nothing, and no user name
/// survives.
/// </summary>
[TestFixture]
public sealed class ProofCheckMessagesTests
{
    #region Constants

    private static readonly ProofCheckRoots LINUX = ProofCheckRoots.Of("/home/runner/work/_temp/lean-work/golden/n-h-0bb338af",
        ["/home/runner/work/_temp/lean/mathlib", "/home/runner/work/_temp/lean/mathlib/.lake/build/lib/lean"], "/home/runner/work/_temp/lean/lean-4.36.0", ["/home/runner"]);

    private static readonly ProofCheckRoots WINDOWS = ProofCheckRoots.Of(@"D:\a\_temp\lean-work\golden\n-h-0bb338af",
        [@"D:\a\_temp\lean\mathlib"], @"D:\a\_temp\lean\lean-4.36.0", [@"C:\Users\runneradmin", @"C:\Users\John Doe"]);

    private static readonly ProofCheckRoots MAC = ProofCheckRoots.Of("/private/var/folders/xy/T/lean-work/n-1",
        ["/Users/runner/lean/mathlib"], "/Users/runner/lean/lean-4.36.0", ["/Users/runner"]);

    #endregion

    #region Root Tests

    [TestCase("error at /home/runner/work/_temp/lean-work/golden/n-h-0bb338af/item.lean:3:4", "error at <item>/item.lean:3:4")]
    [TestCase("object file /home/runner/work/_temp/lean/mathlib/.lake/build/lib/lean/Mathlib/Order/Basic.olean does not exist",
        "object file <profile>/Mathlib/Order/Basic.olean does not exist")]
    [TestCase("search path: /home/runner/work/_temp/lean/lean-4.36.0/lib/lean", "search path: <toolchain>/lib/lean")]
    [TestCase("no file /home/runner/.cache/x.olean", "no file <home>/.cache/x.olean")]
    [TestCase("at '/home/runner/work/_temp/lean/mathlib/Mathlib/Data/Nat.lean'", "at '<profile>/Mathlib/Data/Nat.lean'")]
    public void TheRootsOfALinuxMachineHaveTheirTokensTest(string message, string kept)
    {
        Assert.That(ProofCheckMessages.Normalise(message, LINUX), Is.EqualTo(kept));
    }

    [TestCase(@"error at D:\a\_temp\lean-work\golden\n-h-0bb338af\item.lean:3:4", @"error at <item>\item.lean:3:4")]
    [TestCase("error at D:/a/_temp/lean-work/golden/n-h-0bb338af/item.lean:3:4", "error at <item>/item.lean:3:4")]
    [TestCase(@"error at d:\A\_TEMP\lean-work\golden\n-h-0bb338af\item.lean", @"error at <item>\item.lean")]
    [TestCase(@"in ""D:\\a\\_temp\\lean\\mathlib\\Mathlib\\Order.lean""", @"in ""<profile>\\Mathlib\\Order.lean""")]
    [TestCase(@"\\?\D:\a\_temp\lean\lean-4.36.0\bin\lean.exe failed", @"<toolchain>\bin\lean.exe failed")]
    [TestCase("see file:///D:/a/_temp/lean/mathlib/Mathlib/X.lean", "see <profile>/Mathlib/X.lean")]
    [TestCase(@"home C:\Users\runneradmin\AppData\Local\Temp\x", @"home <home>\AppData\Local\Temp\x")]
    [TestCase(@"home C:\Users\John Doe\proj\x.lean", @"home <home>\proj\x.lean")]
    [TestCase("file:///C:/Users/John%20Doe/proj/x.lean", "<home>/proj/x.lean")]
    public void TheRootsOfAWindowsMachineHaveTheirTokensInEverySpellingTest(string message, string kept)
    {
        Assert.That(ProofCheckMessages.Normalise(message, WINDOWS), Is.EqualTo(kept));
    }

    [TestCase("module at /private/var/folders/xy/T/lean-work/n-1/item.lean", "module at <item>/item.lean")]
    [TestCase("file://localhost/Users/runner/lean/mathlib/Mathlib.olean", "<profile>/Mathlib.olean")]
    [TestCase("cannot read /Users/runner/.elan/settings", "cannot read <home>/.elan/settings")]
    public void TheRootsOfAMacHaveTheirTokensTest(string message, string kept)
    {
        Assert.That(ProofCheckMessages.Normalise(message, MAC), Is.EqualTo(kept));
    }

    [Test]
    public void AFolderInsideAnotherGetsItsOwnTokenTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckMessages.Normalise("/home/runner/work/_temp/lean/mathlib/.lake/build/lib/lean/Mathlib.olean", LINUX), Is.EqualTo("<profile>/Mathlib.olean"));
            Assert.That(ProofCheckMessages.Normalise("/home/runner/work/_temp/lean-work/golden/n-h-0bb338af/x", LINUX), Is.EqualTo("<item>/x"), "the item, not the home it is in");
        });
    }

    [Test]
    public void ARootIsOnlyAWholeFolderTest()
    {
        var roots = ProofCheckRoots.Of("", [], "", ["/home/run"]);

        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckMessages.Normalise("at /home/runner/x.lean", roots), Is.EqualTo("at x.lean"), "another folder's path is cut, not taken for the root");
            Assert.That(ProofCheckMessages.Normalise("at /home/run/x.lean", roots), Is.EqualTo("at <home>/x.lean"));
        });
    }

    [Test]
    public void AFolderThatIsNoRootIsLeftOutTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckRoots.Of("/", [@"C:\", "relative/folder", ""], "", ["  "]).Spellings, Is.Empty);
            Assert.That(ProofCheckRoots.Of("/tmp/x/", [], "", []).Spellings.Select(spelling => spelling.Spelling), Has.Member("/tmp/x"), "the separator at its end goes");
        });
    }

    [Test]
    public void TheMachinesOwnFoldersAreSpelledAsItSpellsThemTest()
    {
        var temp = Path.GetFullPath(Path.GetTempPath());
        var roots = ProofCheckRoots.For(new Proof.Lean.ProofLeanSetup { Root = "" }, temp, "");

        // Each spelling of the machine (its links resolved, a short name) stands for the same folder.
        foreach (var (spelling, token) in roots.Spellings.Where(entry => entry.Token == ProofCheckRoots.ITEM))
        {
            TestContext.Out.WriteLine($"{token}: {spelling.Length} characters");
            Assert.That(ProofCheckMessages.Normalise("at " + spelling + "/x.lean", roots), Is.EqualTo("at <item>/x.lean"));
        }

        Assert.That(ProofCheckMessages.Normalise(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/y", roots), Is.EqualTo("<home>/y"));
    }

    #endregion

    #region Path Tests

    [TestCase("cannot open /opt/other/lib/x.olean here", "cannot open x.olean here")]
    [TestCase(@"cannot open C:\Program\x.dll", "cannot open x.dll")]
    [TestCase(@"from \\server\share\dir\f.txt", "from f.txt")]
    [TestCase(@"from \\?\E:\x\y\z.lean:1:2", "from z.lean:1:2")]
    [TestCase(@"from \\?\UNC\server\share\w.lean", "from w.lean")]
    [TestCase("see file:///srv/z/w.lean", "see w.lean")]
    [TestCase("see file:///E:/z/w.lean", "see w.lean")]
    [TestCase("(at /usr/lib/x.so)", "(at x.so)")]
    [TestCase("path=/var/tmp/q/", "path=q")]
    [TestCase("/home/other/secret.lean", "secret.lean")]
    public void AnyOtherAbsolutePathIsCutToItsLastPartTest(string message, string kept)
    {
        Assert.That(ProofCheckMessages.Normalise(message, LINUX), Is.EqualTo(kept));
    }

    [TestCase("a / b = (1/2) * c")]
    [TestCase("n /2 + 3")]
    [TestCase("{x // p x}")]
    [TestCase("Mathlib/Order/Basic.lean is relative")]
    [TestCase("see https://lean-lang.org/doc/reference/latest")]
    [TestCase("x \u2208 Set.Icc 0 1 \u22a2 x / y \u2264 1")]
    [TestCase("type mismatch\n  h\nhas type\n  a = b : Prop")]
    public void AFormulaARelativePathAndAnAddressAreLeftAloneTest(string message)
    {
        Assert.That(ProofCheckMessages.Normalise(message, LINUX), Is.EqualTo(message));
    }

    #endregion

    #region Cut Tests

    [Test]
    public void TheMessageIsCutAfterItWasNormalisedTest()
    {
        var path = "/home/runner/work/_temp/lean/mathlib/" + new string('d', 900) + "/x.lean";
        var message = "at " + path + " " + new string('w', 2000);

        var kept = ProofCheckMessages.Normalise(message, LINUX);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Has.Length.EqualTo(ProofCheckMessages.CAP));
            Assert.That(kept, Does.StartWith("at <profile>/ddd"));
            Assert.That(kept, Does.Not.Contain("runner"));
        });
    }

    [Test]
    public void APathAcrossTheCutIsCutWholeFirstTest()
    {
        // The raw text puts the unknown path across the 1,024th character; cut first, its start would survive.
        var message = new string('a', 1000) + " /opt/" + new string('p', 100) + "/name.lean";

        var kept = ProofCheckMessages.Normalise(message, LINUX);

        Assert.That(kept, Is.EqualTo(new string('a', 1000) + " name.lean"));
    }

    [Test]
    public void TheCutNeverSplitsASurrogatePairTest()
    {
        var pair = char.ConvertFromUtf32(0x1D400);
        var message = new string('a', ProofCheckMessages.CAP - 1) + pair + "tail";

        var kept = ProofCheckMessages.Normalise(message, LINUX);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(new string('a', ProofCheckMessages.CAP - 1)));
            Assert.That(ProofCheckMessages.Cut(message), Is.EqualTo(new string('a', ProofCheckMessages.CAP - 1)));
            Assert.That(ProofCheckMessages.Cut(new string('a', ProofCheckMessages.CAP - 2) + pair + "x"), Has.Length.EqualTo(ProofCheckMessages.CAP), "a pair that fits stays");
        });
    }

    #endregion

    #region Property Tests

    [Test]
    public void NormalisingTwiceChangesNothingTest()
    {
        var messages = new[]
        {
            "error at /home/runner/work/_temp/lean-work/golden/n-h-0bb338af/item.lean:3:4",
            "object file /home/runner/work/_temp/lean/mathlib/.lake/build/lib/lean/Mathlib/X.olean and /opt/a/b.olean",
            @"\\?\D:\x\y and file:///srv/z/w.lean and C:\Users\other\q",
            "a / b and {x // p x} and https://example.org/a/b"
        };

        foreach (var message in messages)
        {
            var once = ProofCheckMessages.Normalise(message, LINUX);
            Assert.That(ProofCheckMessages.Normalise(once, LINUX), Is.EqualTo(once), message);
        }
    }

    // What is left of a path reads as a path again: the text is gone through until nothing of it changes.
    [TestCase("\"/mnt/c:/x\" : String", "\"x\" : String")]
    [TestCase("\"//C:/x\"", "\"x\"")]
    [TestCase("\"file://c:/x\"", "\"x\"")]
    [TestCase("\"//file:///srv/q\"", "\"q\"")]
    [TestCase("/a/b:/c/d:/e/f", "b:d:f")]
    public void WhatACutLeavesIsNoPathEitherTest(string message, string kept)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckMessages.Normalise(message, LINUX), Is.EqualTo(kept));
            Assert.That(ProofRowTexts.IsMessage(ProofCheckMessages.Normalise(message, LINUX)), Is.True, "the host takes what a node keeps");
        });
    }

    [Test]
    public void TheHostTakesEveryMessageANodeKeepsTest()
    {
        // Texts put together of what paths are made of, as a string of a proof may hold them.
        string[] parts = ["/", "//", "\\", "\\\\", ":", "c:", "C:/", "file:", "file://", "FILE:///", "localhost", "?", ".", "\\\\?\\", "UNC", "mnt", "x", "home", "runner", "/home/runner", "<profile>", " ", "\"", "'", "(", "|", ",", "=", "\n",
            "\u211d", char.ConvertFromUtf32(0x1D538)];
        var random = new Random(20_261_220);
        for (var text = 0; text < 20_000; text++)
        {
            var message = string.Concat(Enumerable.Range(0, random.Next(1, 24)).Select(_ => parts[random.Next(parts.Length)]));
            var kept = ProofCheckMessages.Normalise(message, random.Next(2) == 0 ? LINUX : WINDOWS);
            if (!ProofRowTexts.IsMessage(kept))
                Assert.Fail($"[{message}] is kept as [{kept}], which the host does not take");
        }
    }

    [Test]
    public void ATextOfNothingButPathsEndsTest()
    {
        var kept = ProofCheckMessages.Normalise(string.Concat(Enumerable.Repeat("//c:", 2_000)) + "/x", LINUX);

        Assert.That(ProofRowTexts.IsMessage(kept), Is.True, kept);
    }

    [Test]
    public void NoUserNameSurvivesTest()
    {
        var messages = new[]
        {
            "/home/runner/.elan/toolchains/x", "file:///home/runner/x.lean", @"C:\Users\runneradmin\x", "C:/Users/runneradmin/x", @"\\?\C:\Users\runneradmin\x",
            "C:\\\\Users\\\\runneradmin\\\\x", "/Users/runner/x", "file://localhost/Users/runner/x"
        };
        var roots = ProofCheckRoots.Of("", [], "", ["/home/runner", @"C:\Users\runneradmin", "/Users/runner"]);

        foreach (var message in messages)
            Assert.That(ProofCheckMessages.Normalise(message, roots), Does.Not.Contain("runner"), message);
    }

    [Test]
    public void AnEmptyMessageStaysEmptyTest()
    {
        Assert.That(ProofCheckMessages.Normalise("", LINUX), Is.Empty);
    }

    #endregion
}
