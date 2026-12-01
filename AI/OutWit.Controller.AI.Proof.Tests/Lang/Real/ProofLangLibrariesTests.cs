using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang.Real;

/// <summary>
/// The sources Mathlib is built from, read for the tables of the language layer: Lean's own at
/// the commit Mathlib's Lean is built from, every package of Mathlib's manifest at its pinned
/// commit, and Mathlib at its pinned commit. The table of hash commands is held to the hash
/// atoms those sources declare as syntax, list by list; the table of the namespaces no text may
/// open is held to the scoped declarations of syntax that use a reader of their own, which are
/// pinned with their files; and the files that start a process or reach the network are listed
/// and pinned, the evidence for the words refused because they lead there. Nothing runs: the
/// files are read. The sources are not in the repository: the
/// job "texts" of the workflow fetches them, and here a missing folder is a failure on the
/// build server and a skip elsewhere.
/// </summary>
[TestFixture]
[Category(ProofLangSourcesTests.CATEGORY)]
[NonParallelizable]
public sealed class ProofLangLibrariesTests
{
    #region Constants

    private const string PATTERN = "*.lean";
    private const string LEAN = "lean";
    private const string MATHLIB = "mathlib";
    private const string PROCESS_FILE = "libraries-process.tsv";
    private const string READERS_FILE = "libraries-readers.tsv";
    private const char COLUMN = '\t';
    private const int SHOWN_PLACES = 3;

    /// <summary>The kinds of reach whose files are pinned: a process and the network.</summary>
    private static readonly string[] PINNED_REACHES = ["process", "network"];

    /// <summary>The sources besides Mathlib: Lean and the eight packages of Mathlib's manifest.</summary>
    private const int SOURCES = 9;

    /// <summary>
    /// The files the lexer cannot read to their end, where an atom behind the place would stand
    /// unseen: one of Batteries, whose structure instance writes a field's path with the index
    /// of a field first (<c>{ 1.arr := ... }</c>), which Lean reads with a parser of its own and
    /// the lexer refuses as a number Lean's reader of numbers refuses. The file declares no syntax.
    /// </summary>
    private static readonly string[] FAULTS = ["batteries:Batteries/Data/UnionFind/Basic.lean:378: A number is not written as Lean writes one."];

    /// <summary>All of it is read in a few seconds; this is the bound a slow runner is held to.</summary>
    private static readonly TimeSpan TIME = TimeSpan.FromSeconds(60);

    #endregion

    #region Library Tests

    [Test]
    public void TheTableOfHashCommandsIsWhatTheSourcesDeclareTest()
    {
        var sources = ProofLangData.RequireLibraries().Append((Name: MATHLIB, Folder: ProofLangData.RequireSources())).ToList();
        var stats = new ProofLangLibraryStats();
        var watch = Stopwatch.StartNew();
        foreach (var (name, folder) in sources)
        {
            foreach (var file in Directory.EnumerateFiles(folder, PATTERN, SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                stats.Add(name, Path.GetRelativePath(folder, file).Replace('\\', '/'), File.ReadAllBytes(file));
        }

        watch.Stop();
        Print(stats, watch.Elapsed, sources.Count);
        PrintReaders(stats);

        var ofLean = Declared(stats, tree => tree == LEAN);
        var ofLibraries = Declared(stats, tree => tree != MATHLIB).Except(ofLean).ToList();
        var ofMathlib = stats.DeclaredBy.Keys.Except(ofLean).Except(ofLibraries).ToList();
        var readers = stats.Readers.Declarations();
        var scoped = readers.Where(declaration => declaration.Scoped).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sources, Has.Count.EqualTo(SOURCES + 1), "Lean, the packages of the manifest and Mathlib");
            Assert.That(stats.Faults, Is.EqualTo(FAULTS), "the files the lexer cannot read to their end");
            Assert.That(ProofLangHashCommands.OF_LEAN, Is.EquivalentTo(ofLean), "the hash commands Lean declares");
            Assert.That(ProofLangHashCommands.OF_LIBRARIES, Is.EquivalentTo(ofLibraries), "the hash commands the libraries declare, and Lean does not");
            Assert.That(ProofLangHashCommands.OF_MATHLIB, Is.EquivalentTo(ofMathlib), "the hash commands Mathlib declares, and neither Lean nor the libraries");
            Assert.That(Reaching(stats), Is.EqualTo(Pinned(PROCESS_FILE).ToList()), "the files that start a process or reach the network");
            Assert.That(scoped.Select(declaration => declaration.Namespace).Distinct(), Is.EquivalentTo(ProofLangScopedReaders.NAMESPACES), "the namespaces whose scoped syntax reads text by rules of its own");
            Assert.That(scoped.Select(declaration => $"{declaration.Namespace}{COLUMN}{declaration.Place}{COLUMN}{declaration.Uses}"), Is.EqualTo(Pinned(READERS_FILE).ToList()), "the scoped declarations of syntax that use a reader");
            Assert.That(watch.Elapsed, Is.LessThan(TIME));
        });
    }

    #endregion

    #region Tools

    private static List<string> Declared(ProofLangLibraryStats stats, Func<string, bool> tree)
    {
        return stats.DeclaredBy.Where(pair => pair.Value.Any(tree)).Select(pair => pair.Key).ToList();
    }

    private static void Print(ProofLangLibraryStats stats, TimeSpan elapsed, int sources)
    {
        var output = TestContext.Out;
        output.WriteLine($"{sources} sources, {stats.Files} files, {stats.Bytes} bytes in {elapsed.TotalSeconds:F1} s");
        output.WriteLine($"files the lexer cannot read to their end: {stats.Faults.Count}");
        foreach (var fault in stats.Faults)
            output.WriteLine($"  FAULT {ProofLangRuns.Shown(fault)}");

        output.WriteLine($"hash commands declared: {stats.Declared.Count}; the table holds {ProofLangHashCommands.ALL.Count} (with the controller's own {ProofLangHashCommands.OWN.Length})");
        foreach (var (atom, places) in stats.Declared)
            output.WriteLine($"DECLARED{COLUMN}{atom}{COLUMN}{string.Join(",", stats.DeclaredBy[atom])}{COLUMN}{string.Join(" ", places.Take(SHOWN_PLACES))}");

        foreach (var (atom, places) in stats.DeclaredOther)
            output.WriteLine($"DECLARED-OTHER{COLUMN}{ProofLangRuns.Shown(atom)}{COLUMN}{string.Join(" ", places.Take(SHOWN_PLACES))}");

        foreach (var (atom, places) in stats.Mentioned)
            output.WriteLine($"MENTIONED{COLUMN}{ProofLangRuns.Shown(atom)}{COLUMN}{places.Count}{COLUMN}{string.Join(" ", places.Take(SHOWN_PLACES))}");

        foreach (var (kind, files) in stats.Reaches)
        {
            output.WriteLine($"files that reach by {kind}: {files.Count}");
            foreach (var (file, lines) in files)
                output.WriteLine($"REACH{COLUMN}{kind}{COLUMN}{file}{COLUMN}{lines}");
        }
    }

    /// <summary>The files that start a process or reach the network, one line each: the file and the kinds.</summary>
    private static List<string> Reaching(ProofLangLibraryStats stats)
    {
        return PINNED_REACHES.Where(stats.Reaches.ContainsKey)
            .SelectMany(kind => stats.Reaches[kind].Keys.Select(file => (File: file, Kind: kind)))
            .GroupBy(pair => pair.File, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}{COLUMN}{string.Join(",", group.Select(pair => pair.Kind))}")
            .ToList();
    }

    private static void PrintReaders(ProofLangLibraryStats stats)
    {
        var output = TestContext.Out;
        var declarations = stats.Readers.Declarations();
        output.WriteLine($"readers (definitions that read characters themselves): {stats.Readers.Readers.Count}; declarations of syntax that use one: {declarations.Count}, {declarations.Count(declaration => declaration.Scoped)} of them scoped");
        foreach (var (reader, places) in stats.Readers.Readers)
            output.WriteLine($"READER{COLUMN}{ProofLangRuns.Shown(reader)}{COLUMN}{string.Join(" ", places.Take(SHOWN_PLACES))}");

        foreach (var (name, scoped, place, uses) in declarations)
            output.WriteLine($"{(scoped ? "SCOPED-READER" : "GLOBAL-READER")}{COLUMN}{ProofLangRuns.Shown(name)}{COLUMN}{place}{COLUMN}{ProofLangRuns.Shown(uses)}");
    }

    private static IEnumerable<string> Pinned(string file)
    {
        var path = ProofLangData.Committed(file);
        return File.Exists(path) ? File.ReadAllLines(path).Where(line => line.Length > 0) : [];
    }

    #endregion
}
