using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The line of a POSIX shell a step of a reader's recipe is printed as: every value a shell would read otherwise is
/// quoted, so that the shell reads each word back as the step holds it; a step's folder, variables, output, checked
/// files and platforms take the line's fixed forms; and a step whose platform or variable no line can name has none.
/// </summary>
[TestFixture]
public sealed class ProofCertificateCommandTests
{
    #region Constants

    /// <summary>Values a shell gives a meaning to, or splits, unless they are quoted.</summary>
    private static readonly string[] QUOTED =
    [
        "", " ", "a b", "it's", "''", "$HOME", "${x}", "`id`", "$(id)", "a;b", "a|b", "a&&b", "a>b", "<a", "(a)", "*", "a?", "[a]", "~", "~/x", "#x", "a #b", "{a,b}", "!x",
        "a\nb", "a\tb", "back\\slash", "\"dq\"", "caf" + (char)0xE9, "%s", "\\", "'\\''"
    ];

    /// <summary>Values a shell reads as they are: plain words.</summary>
    private static readonly string[] PLAIN = ["-flag", "x=y", "=x", "--", "a/../b", "a,b+c@d:e", "Marton.pfr_conjecture"];

    #endregion

    #region Quoting Tests

    [Test]
    public void EveryValueIsReadBackAsItIsTest()
    {
        var step = new ProofCertificateRecipeStepData { Program = "prog", Arguments = [.. QUOTED, .. PLAIN] };

        Assert.That(ProofShellWords.Split(ProofCertificateCommand.Line(step)), Is.EqualTo(new[] { "prog" }.Concat(QUOTED).Concat(PLAIN)), "the shell splits the line into the step's own words");
    }

    [TestCaseSource(nameof(QUOTED))]
    public void AValueAShellReadsOtherwiseIsQuotedTest(string value)
    {
        var quoted = ProofCertificateCommand.Quoted(value);

        Assert.Multiple(() =>
        {
            Assert.That(ProofShellWords.Split(quoted), Is.EqualTo(new[] { value }), "one word, as it was");
            Assert.That(quoted, Does.StartWith("'").And.EndWith("'"), "between single quotes");
        });
    }

    [TestCase("lean-4.36.0/bin/lake")]
    [TestCase("--strip-components=1")]
    [TestCase("Marton.pfr_conjecture")]
    [TestCase("https://github.com/leanprover/lean4/releases/download/v4.36.0/lean-4.36.0-linux.tar.zst")]
    [TestCase("a,b+c@d:e")]
    public void APlainWordStaysAsItIsTest(string value)
    {
        Assert.That(ProofCertificateCommand.Quoted(value), Is.EqualTo(value));
    }

    #endregion

    #region Form Tests

    [Test]
    public void AStepOfAFolderRunsInASubshellWithItsVariablesAndItsOutputTest()
    {
        var step = new ProofCertificateRecipeStepData
        {
            Program = "../lean-4.36.0/bin/lake",
            Folder = "challenge",
            Environment = [new ProofCertificateVariableData { Name = "LEAN_PATH", Value = "." }, new ProofCertificateVariableData { Name = "X_1", Value = "a b" }],
            Arguments = ["-d", "../mathlib4", "env", "leanexport", "A.B", "--", "Nat"],
            Output = "../challenge.ndjson"
        };

        Assert.That(ProofCertificateCommand.Line(step),
            Is.EqualTo("( cd challenge && LEAN_PATH=. X_1='a b' ../lean-4.36.0/bin/lake -d ../mathlib4 env leanexport A.B -- Nat > ../challenge.ndjson )"));
    }

    [Test]
    public void TheCheckedFilesAreGivenOnTheStandardInputTest()
    {
        var step = new ProofCertificateRecipeStepData
        {
            Program = "sha256sum",
            Arguments = ["-c"],
            Checks = [new ProofCertificateCheckData { Path = "a.zst", Sha256 = "ab" }, new ProofCertificateCheckData { Path = "dir/b c.lean", Sha256 = "cd" }]
        };

        Assert.That(ProofCertificateCommand.Line(step), Is.EqualTo("printf '%s  %s\\n' ab a.zst cd 'dir/b c.lean' | sha256sum -c"));
    }

    [Test]
    public void AStepForSomePlatformsRunsWhereUnameNamesOneTest()
    {
        var step = new ProofCertificateRecipeStepData { Program = "lake", Arguments = ["comparator", "--inadvisably-no-sandbox"], Platforms = ["win-x64", "osx-arm64"] };

        Assert.That(ProofCertificateCommand.Line(step),
            Is.EqualTo("case \"$(uname -s)-$(uname -m)\" in MINGW*-x86_64|MSYS*-x86_64|Darwin-arm64) lake comparator --inadvisably-no-sandbox ;; esac"));
    }

    [Test]
    public void AFileWrittenFromTheCertificateIsPrintfsOutputTest()
    {
        var step = new ProofCertificateRecipeStepData { Program = "printf", Arguments = ["%s", "import Mathlib\ntheorem t : True := sorry\n"], Output = "challenge/T.lean" };

        Assert.That(ProofCertificateCommand.Line(step), Is.EqualTo("printf '%s' 'import Mathlib\ntheorem t : True := sorry\n' > challenge/T.lean"));
    }

    [TestCase("linux", "LEAN_PATH")]
    [TestCase("linux-x64", "1PATH")]
    [TestCase("linux-x64", "A-B")]
    [TestCase("linux-x64", "")]
    public void AStepNoLineCanNameHasNoneTest(string platform, string name)
    {
        var step = new ProofCertificateRecipeStepData { Program = "lean", Platforms = [platform], Environment = [new ProofCertificateVariableData { Name = name, Value = "." }] };

        Assert.Multiple(() =>
        {
            Assert.That(ProofCertificateCommand.TryLine(step), Is.Null);
            Assert.Throws<ArgumentException>(() => ProofCertificateCommand.Line(step));
        });
    }

    [Test]
    public void AStepOfEveryPlatformWithItsOwnVariablesHasALineTest()
    {
        var step = new ProofCertificateRecipeStepData { Program = "lean", Platforms = ["linux-x64"], Environment = [new ProofCertificateVariableData { Name = "_A1", Value = "." }] };

        Assert.That(ProofCertificateCommand.TryLine(step), Is.EqualTo("case \"$(uname -s)-$(uname -m)\" in Linux-x86_64) _A1=. lean ;; esac"));
    }

    #endregion
}
