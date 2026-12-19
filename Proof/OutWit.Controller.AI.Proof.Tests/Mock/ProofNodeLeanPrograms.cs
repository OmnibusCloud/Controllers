using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A node's own way of running the toolchain's programs (<see cref="ProofNodeLean"/>), with the stand-ins of
/// <see cref="ProofPoolFake"/> in the programs' place, whose imports a test tells how to go, and a cap of the import a
/// test can wait for. It counts the processes that were started for an item or a challenge alone.
/// </summary>
internal sealed class ProofNodeLeanPrograms : IProofNodeLean
{
    #region Fields

    private readonly ProofNodeLean m_lean;
    private readonly ProofLeanSetup m_programs;

    #endregion

    #region Constructors

    /// <summary>Makes the programs.</summary>
    /// <param name="admission">What each takes its share from.</param>
    /// <param name="programs">The stand-ins (<see cref="ProofPoolFake.RequireSetup"/>).</param>
    public ProofNodeLeanPrograms(ProofDegreeAdmission admission, ProofLeanSetup programs)
    {
        m_lean = new ProofNodeLean(admission);
        m_programs = programs;
    }

    #endregion

    #region IProofNodeLean

    /// <inheritdoc />
    public ProofPoolRun Pool(ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options, CancellationToken token)
    {
        var run = m_lean.Pool(With(setup), [.. items.Select(With)], new ProofPoolOptions
        {
            Degree = options.Degree,
            Folder = options.Folder,
            MemoryCap = options.MemoryCap,
            ImportCap = ImportCap,
            Progress = options.Progress
        }, token);
        Pools.Enqueue(run);
        return run;
    }

    /// <inheritdoc />
    public ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        var result = m_lean.Check(With(setup), With(item), token);
        Runs.Enqueue(result.Seconds);
        return result;
    }

    /// <inheritdoc />
    public ProofLeanExportResult Written(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result, CancellationToken token)
    {
        return m_lean.Written(With(setup), With(item), result, token);
    }

    /// <inheritdoc />
    public ProofLeanExportResult Again(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        var export = m_lean.Again(With(setup), With(item), token);
        Runs.Enqueue(export.Check!.Seconds);
        return export;
    }

    /// <inheritdoc />
    public ProofChallengeResult Challenge(ProofLeanSetup setup, ProofChallengeRequest request, CancellationToken token)
    {
        var result = m_lean.Challenge(With(setup), new ProofChallengeRequest
        {
            Key = request.Key, Header = request.Header, Challenge = request.Challenge, Open = request.Open, Folder = request.Folder, HardCap = request.HardCap,
            ImportCap = ImportCap, MemoryCap = request.MemoryCap, Policy = request.Policy
        }, token);
        Runs.Enqueue(result.Seconds);
        return result;
    }

    /// <inheritdoc />
    public ProofChallengeReplayResult ReplayChallenge(ProofLeanSetup revision, ProofChallengeReplayRequest request, CancellationToken token)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public ProofConfirmResult Confirm(ProofLeanSetup setup, ProofConfirmRequest request, CancellationToken token)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public ProofBenchmarkPair Pair(ProofLeanSetup setup, string folder, CancellationToken token)
    {
        throw new NotSupportedException();
    }

    #endregion

    #region Tools

    /// <summary>The stand-ins in the place of the programs of a package's setup, which keeps what else it says.</summary>
    private ProofLeanSetup With(ProofLeanSetup setup)
    {
        return new ProofLeanSetup
        {
            Imports = setup.Imports,
            Root = m_programs.Root,
            SearchPath = m_programs.SearchPath,
            Elaborator = m_programs.Elaborator,
            ElaboratorArguments = [.. m_programs.ElaboratorArguments, "--imports=" + Alone],
            Repl = m_programs.Repl,
            ReplArguments = [.. m_programs.ReplArguments, "--imports=" + Pooled],
            Exporter = m_programs.Exporter,
            ExporterArguments = m_programs.ExporterArguments
        };
    }

    private ProofLeanItem With(ProofLeanItem item)
    {
        return new ProofLeanItem
        {
            Folder = item.Folder, Assembly = item.Assembly, ImportLines = item.ImportLines, HardCap = item.HardCap, ImportCap = ImportCap, MemoryCap = item.MemoryCap,
            PermittedAxioms = item.PermittedAxioms, AllowNative = item.AllowNative
        };
    }

    #endregion

    #region Properties

    /// <summary>The cap of every import.</summary>
    public TimeSpan ImportCap { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How the imports of a package's pooled processes go, in their order: <c>ok</c> or <c>mute</c>, separated by commas; the last word is every later one's.</summary>
    public string Pooled { get; set; } = "ok";

    /// <summary>How the import of an item's or a challenge's own process goes: <c>ok</c> or <c>mute</c>.</summary>
    public string Alone { get; set; } = "ok";

    /// <summary>What the pool's runs came to, in their order.</summary>
    public ConcurrentQueue<ProofPoolRun> Pools { get; } = new();

    /// <summary>The seconds of every run of an item or a challenge alone; 0: no process was started for it.</summary>
    public ConcurrentQueue<double> Runs { get; } = new();

    /// <summary>How many processes were started for an item or a challenge alone.</summary>
    public int Started => Runs.Count(seconds => seconds > 0);

    #endregion
}
