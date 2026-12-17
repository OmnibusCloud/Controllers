using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What Mathlib's own tool is run with, and what its failures are: the programs it was given on its path, no settings of
/// git's but the job's, and a full disk told from a program that failed.
/// </summary>
[TestFixture]
public sealed class ProofProfileMathlibTests
{
    #region Fields

    private static readonly string ROOT = OperatingSystem.IsWindows() ? @"C:\node" : "/node";
    private static readonly string JOB = Path.Combine(ROOT, "job");
    private static readonly ProofLeanSetup TOOLCHAIN = new() { Root = Path.Combine(ROOT, "lean") };

    #endregion

    #region Environment Tests

    [Test]
    public void TheToolFindsTheProgramsItWasGivenByTheirBareNamesTest()
    {
        var git = Path.Combine(ROOT, "git", "files", "cmd", "git.exe");
        var curl = Path.Combine(ROOT, "system", "curl.exe");

        var path = ProofProfileMathlib.Environment(TOOLCHAIN, new ProofProfilePrograms { Git = git, Curl = curl }, JOB)["PATH"].Split(Path.PathSeparator);

        Assert.That(path.Take(3), Is.EqualTo(new[] { TOOLCHAIN.Bin, Path.GetDirectoryName(git), Path.GetDirectoryName(curl) }));
        Assert.That(path.Skip(3).All(folder => OperatingSystem.IsWindows() && folder.EndsWith("System32", StringComparison.Ordinal)), Is.True, "and nothing else of the machine's path");
    }

    [Test]
    public void TwoProgramsOfOneFolderNameItOnceTest()
    {
        var programs = new ProofProfilePrograms { Git = Path.Combine(ROOT, "bin", "git"), Curl = Path.Combine(ROOT, "bin", "curl") };

        var path = ProofProfileMathlib.Environment(TOOLCHAIN, programs, JOB)["PATH"].Split(Path.PathSeparator);

        Assert.That(path.Count(folder => folder == Path.Combine(ROOT, "bin")), Is.EqualTo(1));
    }

    [Test]
    public void GitReadsNoSettingsOfTheMachineOrItsUserTest()
    {
        var environment = ProofProfileMathlib.Environment(TOOLCHAIN, new ProofProfilePrograms { Git = Path.Combine(ROOT, "git"), Curl = Path.Combine(ROOT, "curl") }, JOB);

        Assert.Multiple(() =>
        {
            Assert.That(environment["GIT_CONFIG_NOSYSTEM"], Is.EqualTo("1"), "nor what the portable git has in its own folder, which names the machine's");
            Assert.That(environment["GIT_CONFIG_GLOBAL"], Is.EqualTo(Path.Combine(environment["HOME"], ".gitconfig")), "the job's own, where a git that does not know the variable looks as well");
            Assert.That(environment["HOME"], Does.StartWith(JOB));
            Assert.That(environment["XDG_CACHE_HOME"], Does.StartWith(JOB));
            Assert.That(environment["GIT_TERMINAL_PROMPT"], Is.EqualTo("0"));
            Assert.That(environment.Keys, Has.None.Contains("PROXY").IgnoreCase);
        });
    }

    #endregion

    #region Failure Tests

    [TestCase("fatal: write error: No space left on device")]
    [TestCase("leantar: resource exhausted (error code: 28, no space left on device)")]
    [TestCase("error: Disk quota exceeded")]
    public void AProgramThatSaysTheDiskIsFullIsADiskThatIsFullTest(string words)
    {
        Assert.Multiple(() =>
        {
            Assert.That(Failed("", words).Fault, Is.EqualTo(ProofProfileFault.Disk), "on its error stream");
            Assert.That(Failed(words, "").Fault, Is.EqualTo(ProofProfileFault.Disk), "and on its output");
            Assert.That(Failed(words + new string('\n', 4) + new string('x', 20_000), "").Fault, Is.EqualTo(ProofProfileFault.Disk), "whatever is kept of its words");
        });
    }

    [Test]
    [Platform("Win")]
    public void TheSystemsErrorIsReadByItsNumberInEveryLanguageTest()
    {
        Assert.That(Failed("", "Espace insuffisant sur le disque. (os error 112)").Fault, Is.EqualTo(ProofProfileFault.Disk));
    }

    [Test]
    public void AProgramThatFailsOnAFullDiskFailsForTheDiskTest()
    {
        const string CURL = "curl: (23) Failure writing output to destination";

        Assert.Multiple(() =>
        {
            Assert.That(Failed("", CURL, free: 1 << 20).Fault, Is.EqualTo(ProofProfileFault.Disk));
            Assert.That(Failed("", CURL, free: 1L << 40).Fault, Is.EqualTo(ProofProfileFault.Program));
            Assert.That(Failed("", CURL, free: -1).Fault, Is.EqualTo(ProofProfileFault.Program), "a system that does not say has not said it is full");
        });
    }

    [Test]
    public void AProgramThatFailedIsToldWithoutTheMachinesFoldersTest()
    {
        var failure = Failed("", $"fatal: unable to access '{Path.Combine(JOB, "mathlib")}': Could not resolve host: github.com");

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Program));
            Assert.That(failure.Message, Does.StartWith("git fetch ended with 128: ").And.Contain("Could not resolve host: github.com").And.Not.Contain(JOB));
        });
    }

    #endregion

    #region Tools

    private static ProofProfileException Failed(string said, string errors, long free = 1L << 40)
    {
        return ProofProfileMathlib.Failure("git fetch", new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 128, ErrorTail = errors }, said, JOB, free);
    }

    #endregion
}
