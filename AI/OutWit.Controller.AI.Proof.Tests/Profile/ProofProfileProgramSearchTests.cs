using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// Which git and which curl a replay profile is made with: the first on the machine's path that works, and Apple's stub
/// of git never started where it would open a window.
/// </summary>
[TestFixture]
public sealed class ProofProfileProgramSearchTests
{
    #region Constants

    private const string VERSION = "git version 2.56.1\n";

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private List<string> m_asked = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_asked = [];
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Git Tests

    [Test]
    public void TheFirstGitOfThePathIsTakenTest()
    {
        var first = Program("first", "git");
        Program("second", "git");

        var found = Search(["empty", "first", "second"], _ => VERSION).Git();

        Assert.That(found, Is.EqualTo(first));
        Assert.That(m_asked, Is.EqualTo(new[] { $"{first} version" }), "it is asked what it is, and no other is");
    }

    [Test]
    public void AGitThatDoesNotWorkIsPassedOverTest()
    {
        var broken = Program("broken", "git");
        var other = Program("other", "git");
        var works = Program("works", "git");

        var found = Search(["broken", "other", "works"], program => program == broken ? null : program == other ? "something else\n" : VERSION).Git();

        Assert.That(found, Is.EqualTo(works));
    }

    [Test]
    public void AMachineWithoutAGitHasNoneTest()
    {
        Program("bin", "curl");
        Directory.CreateDirectory(m_folder.In("bin", Named("git")));

        Assert.That(Search(["bin", "not there"], _ => VERSION).Git(), Is.Null, "a folder of that name is no program");
        Assert.That(m_asked, Is.Empty);
    }

    [Test]
    [Platform(Exclude = "Win")]
    public void AFileNobodyMayRunIsNoProgramTest()
    {
        m_folder.Write("bin/git", "");

        Assert.That(Search(["bin"], _ => VERSION).Git(), Is.Null);
        Assert.That(m_asked, Is.Empty);
    }

    [Test]
    [Platform("Win")]
    public void AScriptOfThatNameIsNoProgramTest()
    {
        // What the toolchain's programs start by the bare name is an .exe.
        m_folder.Write("bin/git.cmd", "");

        Assert.That(Search(["bin"], _ => VERSION).Git(), Is.Null);
    }

    #endregion

    #region Stub Tests

    [TestCase(null, TestName = "TheStubIsNotStartedWhereNoDeveloperToolsAreTest(it says there are none)")]
    [TestCase("", TestName = "TheStubIsNotStartedWhereNoDeveloperToolsAreTest(it says nothing)")]
    [TestCase("gone", TestName = "TheStubIsNotStartedWhereNoDeveloperToolsAreTest(it names a folder that is gone)")]
    public void TheStubIsNotStartedWhereNoDeveloperToolsAreTest(string? tools)
    {
        var stub = Program("usr", "git");

        var found = Search(["usr"], program => program == ProofProfileProgramSearch.APPLE_SELECT ? tools is "gone" ? m_folder.In(tools) + "\n" : tools : VERSION, stub).Git();

        Assert.That(found, Is.Null);
        Assert.That(m_asked, Is.EqualTo(new[] { ProofProfileProgramSearch.APPLE_SELECT + " -p" }), "what opens no window is asked, and the stub is not started");
    }

    [Test]
    public void TheStubIsTakenWhereTheDeveloperToolsHaveAGitTest()
    {
        var stub = Program("usr", "git");
        m_folder.Write("tools/usr/bin/git", "");

        var found = Search(["usr"], program => program == ProofProfileProgramSearch.APPLE_SELECT ? m_folder.In("tools") + "\n" : VERSION, stub).Git();

        Assert.That(found, Is.EqualTo(stub));
    }

    [Test]
    public void AGitBehindTheStubIsTakenTest()
    {
        var stub = Program("usr", "git");
        var own = Program("own", "git");

        var found = Search(["usr", "own"], program => program == own ? VERSION : null, stub).Git();

        Assert.That(found, Is.EqualTo(own), "a git its user installed another way");
        Assert.That(m_asked, Has.None.StartsWith(stub));
    }

    #endregion

    #region Curl Tests

    [Test]
    public void TheFirstCurlIsTakenAsItIsTest()
    {
        var curl = Program("second", "curl");

        var search = Search(["first", "second"], _ => null);

        Assert.That(search.Curl(), Is.EqualTo(curl));
        Assert.That(Search(["first"], _ => null).Curl(), Is.Null);
        Assert.That(m_asked, Is.Empty);
    }

    #endregion

    #region Path Tests

    [Test]
    public void OnlyFoldersNamedInFullAreLookedIntoTest()
    {
        var (one, other) = (m_folder.In("one"), m_folder.In("an other"));

        var folders = ProofProfileProgramSearch.Folders(string.Join(Path.PathSeparator, ".", one, "", " ", "bin", $"\"{other}\""));

        Assert.That(folders, Is.EqualTo(new[] { one, other }));
    }

    [Test]
    public void ThisMachinesProgramsAreFoundOrNotTest()
    {
        // Whatever this machine has: what is found is there, and it answered.
        var programs = ProofProfilePrograms.Of(m_folder.Path, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(programs.Git, Is.Null.Or.Matches<string>(File.Exists));
            Assert.That(programs.Curl, Is.Null.Or.Matches<string>(File.Exists));
            Assert.That(Directory.GetFileSystemEntries(m_folder.Path), Is.Empty, "nothing is written");
        });
    }

    #endregion

    #region Tools

    private ProofProfileProgramSearch Search(IEnumerable<string> folders, Func<string, string?> answer, string? stub = null)
    {
        return new ProofProfileProgramSearch([.. folders.Select(folder => m_folder.In(folder))], (program, arguments) =>
        {
            m_asked.Add($"{program} {string.Join(' ', arguments)}");
            return answer(program);
        }, stub);
    }

    private string Program(string folder, string name)
    {
        var path = m_folder.Write($"{folder}/{Named(name)}", "");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return path;
    }

    private static string Named(string name)
    {
        return OperatingSystem.IsWindows() ? name + ".exe" : name;
    }

    #endregion
}
