using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The pool without Lean: a stand-in for the read-eval-print loop (<c>Pool/fake_repl.py</c>, run by
/// the machine's Python, which the build server's runners have on every platform) that speaks the
/// loop's protocol and answers as words in an item's text tell it, and one for <c>lean</c> on an item
/// (<c>Lean/fake_item.py</c>), which does the same in a fresh process; items made through the
/// language layer as a node makes them, with such words in a comment of the proof; and a fresh
/// path that only records which items reached it.
/// </summary>
internal static class ProofPoolFake
{
    #region Constants

    private const string SCRIPT = "fake_repl.py";
    private const string ITEM_SCRIPT = "fake_item.py";
    private const string WINDOWS_STORE = "WindowsApps";

    #endregion

    #region Functions

    /// <summary>
    /// A setup whose pooled program and whose <c>lean</c> are the stand-ins. Ignores the calling test when the
    /// machine has no Python (fails it on the build server).
    /// </summary>
    /// <param name="folder">The test's folder: a toolchain folder that holds nothing is made in it.</param>
    /// <returns>The setup.</returns>
    public static ProofLeanSetup RequireSetup(string folder)
    {
        var python = Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of the pool run the stand-in of the read-eval-print loop with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        var root = Path.Combine(folder, "toolchain");
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        return new ProofLeanSetup
        {
            Root = root,
            SearchPath = [folder],
            Elaborator = python!,
            ElaboratorArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Lean", ITEM_SCRIPT)],
            Repl = python!,
            ReplArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Pool", SCRIPT)]
        };
    }

    /// <summary>
    /// An item, made through the language layer: a challenge of its own name and a proof body
    /// that holds the stand-in's words in a comment.
    /// </summary>
    /// <param name="name">The challenge's theorem.</param>
    /// <param name="words">The stand-in's words (<c>crash</c>, <c>sleep 500</c>, ...); empty: an accepted answer.</param>
    /// <param name="folder">The test's folder: the item's own folder is made under it if the item runs fresh.</param>
    /// <param name="imports">The profile's modules; null: <c>Mathlib</c>.</param>
    /// <param name="hardCap">The item's hard cap; null: 60 s.</param>
    /// <param name="importCap">The cap of its import in a fresh process; null: the pool's.</param>
    /// <returns>The item.</returns>
    public static ProofLeanItem Item(string name, string words, string folder, IReadOnlyList<string>? imports = null, TimeSpan? hardCap = null, TimeSpan? importCap = null)
    {
        var challenge = ProofLangSanitizer.Challenge($"theorem {name} : 1 + 1 = 2 := by sorry");
        Assert.That(challenge.IsAccepted, Is.True, "the challenge passes the layer");
        var body = words.Length == 0 ? "by\n  norm_num" : $"by\n  -- fake:{words}\n  norm_num";
        var solution = ProofLangSanitizer.Solution(challenge.Value!, body);
        Assert.That(solution.IsAccepted, Is.True, "the solution passes the layer");

        var header = new ProofLangHeader { Imports = imports ?? ["Mathlib"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem
        {
            Folder = Path.Combine(folder, "fresh", name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = header.Imports.Count + 1,
            HardCap = hardCap ?? TimeSpan.FromSeconds(60),
            ImportCap = importCap ?? ProofPoolOptions.DEFAULT_IMPORT_CAP
        };
    }

    /// <summary>
    /// A fresh path that runs nothing: it records the items that reached it, with the memory cap
    /// each came with, and gives each an accepted result.
    /// </summary>
    /// <param name="reached">Where the items are recorded, by their challenge's name.</param>
    /// <returns>The fresh path.</returns>
    public static Func<ProofLeanItem, CancellationToken, ProofCheckResult> Fresh(ConcurrentDictionary<string, long> reached)
    {
        return (item, _) =>
        {
            reached[Path.GetFileName(item.Folder)] = item.MemoryCap;
            return new ProofCheckResult { Verdict = ProofCheckVerdict.Accepted, Execution = ProofCheckExecution.Completed, Lean = "fresh" };
        };
    }

    #endregion

    #region Tools

    /// <summary>The machine's Python, from the path; null when there is none (a launcher of the Windows store is none).</summary>
    /// <returns>The program, by its full path.</returns>
    public static string? Python()
    {
        var names = OperatingSystem.IsWindows() ? new[] { "python.exe", "python3.exe" } : new[] { "python3", "python" };
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (folder.Contains(WINDOWS_STORE, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var name in names)
            {
                var candidate = Path.Combine(folder.Trim('"'), name);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    #endregion
}
