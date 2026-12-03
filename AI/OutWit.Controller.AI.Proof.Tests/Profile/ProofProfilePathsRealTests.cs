using System.Formats.Tar;
using Microsoft.Win32;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What Lean's own programs do with paths as long as Windows takes by default (259 characters for a
/// file, 247 for a folder) and longer: <c>lean</c> imports a compiled module, and <c>leantar</c> unpacks
/// a packed file. The preparation refuses a store whose longest path would pass
/// <see cref="ProofProfilePreparation.WINDOWS_LONGEST"/>; this holds that figure to what the programs do.
/// The workflow runs it with the system's setting for long paths on and off.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofProfileReal.PATHS)]
[NonParallelizable]
[Platform("Win")]
public sealed class ProofProfilePathsRealTests
{
    #region Constants

    private static readonly int[] LENGTHS = [200, 240, ProofProfilePreparation.WINDOWS_LONGEST, 248, 252, 256, 258, 259, 260, 300, 400];

    #endregion

    #region Fields

    private ProofProfileAnswer m_answer = null!;
    private string m_work = "";

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_answer = ProofProfileReal.Require();
        m_work = Path.Combine(ProofLeanData.Work(), "paths");
        Directory.CreateDirectory(m_work);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_answer?.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void LeanReadsACompiledModuleUpToTheLimitTest()
    {
        Setting();
        var done = new List<int>();
        foreach (var length in LENGTHS)
        {
            var folder = Deep(length, ProofLangPrelude.MODULE + ".olean");
            File.Copy(Path.Combine(m_answer.Setup!.SearchPath[^1], ProofLangPrelude.MODULE + ".olean"), Path.Combine(folder, ProofLangPrelude.MODULE + ".olean"), overwrite: true);
            var (code, said) = Run("lean", ["Probe.lean"], new ProofLeanSetup { Root = m_answer.Setup.Root, SearchPath = [folder] }, "import " + ProofLangPrelude.MODULE + "\n");
            TestContext.Out.WriteLine($"lean, a compiled module at {length} characters: exit {code}; {said}");
            if (code == 0)
                done.Add(length);
        }

        Enough(done);
    }

    [Test]
    public void LeantarUnpacksUpToTheLimitTest()
    {
        Setting();
        var packed = Packed(out var name);
        var done = new List<int>();
        foreach (var length in LENGTHS)
        {
            var folder = Deep(length, name);
            var (code, said) = Run("leantar", ["-x", "-C", folder, packed], new ProofLeanSetup { Root = m_answer.Setup!.Root }, "");
            var there = File.Exists(Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar)));
            TestContext.Out.WriteLine($"leantar, its longest file at {length} characters: exit {code}, {(there ? "unpacked" : "not there")}; {said}");
            if (code == 0 && there)
                done.Add(length);
        }

        Enough(done);
    }

    #endregion

    #region Tools

    private static void Setting()
    {
        using var key = OperatingSystem.IsWindows() ? Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem") : null;
        TestContext.Out.WriteLine($"the system's setting for long paths (LongPathsEnabled): {(OperatingSystem.IsWindows() ? key?.GetValue("LongPathsEnabled") : null) ?? "not there"}");
    }

    private static void Enough(List<int> done)
    {
        Assert.That(LENGTHS.Where(length => length <= ProofProfilePreparation.WINDOWS_LONGEST), Is.SubsetOf(done), "every length the preparation allows");
    }

    /// <summary>A folder in which a file of this name has a path of this length.</summary>
    private string Deep(int length, string name)
    {
        var folder = Path.Combine(m_work, "l" + length);
        while (folder.Length + 1 + name.Length < length)
        {
            var left = length - folder.Length - 2 - name.Length;
            folder = left <= 0 ? folder + "x" : Path.Combine(folder, new string('d', Math.Min(left, 60)));
        }

        Directory.CreateDirectory(folder);
        Assert.That(Path.Combine(folder, name), Has.Length.EqualTo(length));
        return folder;
    }

    private (int? Code, string Said) Run(string program, IReadOnlyList<string> arguments, ProofLeanSetup setup, string text)
    {
        var folder = Path.Combine(m_work, "run");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Probe.lean"), text);
        var lines = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = Path.Combine(setup.Bin, program + ".exe"), Arguments = arguments, Folder = folder, Environment = ProofLeanEnvironment.For(setup, folder, ""), WallCap = TimeSpan.FromMinutes(2)
        }, lines);
        var said = (lines.Text + process.ErrorTail).Trim().ReplaceLineEndings(" ");
        return (process.ExitCode, said.Length > 300 ? said[..300] : said);
    }

    /// <summary>The first packed file of the library's archive, and the longest name it unpacks to.</summary>
    private string Packed(out string name)
    {
        var file = Path.Combine(m_work, "one.ltar");
        using (var archive = new TarReader(File.OpenRead(Environment.GetEnvironmentVariable(ProofProfileReal.LIBRARY_VARIABLE)!)))
        {
            while (archive.GetNextEntry() is { } entry)
            {
                if (!entry.Name.EndsWith(ProofProfileLibrary.PACKED_SUFFIX, StringComparison.Ordinal))
                    continue;

                entry.ExtractToFile(file, overwrite: true);
                break;
            }
        }

        var folder = Path.Combine(m_work, "one");
        var (code, said) = Run("leantar", ["-x", "-C", Directory.CreateDirectory(folder).FullName, file], new ProofLeanSetup { Root = m_answer.Setup!.Root }, "");
        Assert.That(code, Is.Zero, said);
        name = ProofProfileWalk.Files(folder).Select(one => one.Path).OrderByDescending(path => path.Length).ThenBy(path => path, StringComparer.Ordinal).First();
        return file;
    }

    #endregion
}
