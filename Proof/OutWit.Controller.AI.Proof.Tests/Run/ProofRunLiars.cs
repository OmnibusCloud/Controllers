using System.Collections.Concurrent;
using System.Text;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// The machines of a pool that lie: each does its work honestly and returns something else for it, in the fan-outs a
/// test names. A liar is whichever machine is the first to answer where a lie is told, so it always has a package to
/// lie about, and it stays the same one for the rest of the run. Machines that lie together are those that were given
/// the copies of one package, the first to come back of those a test names: every answer to it is the lie, and all
/// else is honest.
/// </summary>
internal sealed class ProofRunLiars
{
    #region Fields

    private readonly ProofRunHost m_host;

    private readonly Dictionary<ProofFanOut, Func<ProofTestNodeWork, Task<ProofResultBatchData?>>> m_lies = [];

    private readonly ConcurrentDictionary<ProofFanOut, Func<ProofTestNodeWork, bool>> m_together = new();

    private readonly ConcurrentDictionary<ProofFanOut, string> m_theirs = new();

    private int m_liar = -1;

    private int m_told;

    #endregion

    #region Constructors

    /// <summary>Puts liars among the machines of a pool.</summary>
    /// <param name="host">The pool.</param>
    public ProofRunLiars(ProofRunHost host)
    {
        m_host = host;
        host.Engine.Nodes.Returned = ReturnedAsync;
    }

    #endregion

    #region Functions

    /// <summary>What a liar returns for every package of a fan-out.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="lie">The answer in place of the honest one; null: none at all.</param>
    /// <param name="together">Whether it is not one machine that lies about every package it has, but every machine that has the first one.</param>
    /// <param name="about">Which packages they may lie about together; null: any. The first of them to come back is theirs.</param>
    public void In(ProofFanOut fanOut, Func<ProofTestNodeWork, Task<ProofResultBatchData?>> lie, bool together = false, Func<ProofTestNodeWork, bool>? about = null)
    {
        m_lies[fanOut] = lie;
        if (together)
            m_together[fanOut] = about ?? (_ => true);
    }

    /// <summary>What a liar says in a fan-out: the honest rows, changed.</summary>
    /// <typeparam name="T">What a row of the fan-out is.</typeparam>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="change">Told of every row of a package, the honest ones of all of them at hand.</param>
    /// <param name="together">Whether every machine that has the first package says so.</param>
    /// <param name="about">
    /// Which package that is: the first to come back with an honest row this holds for; null: the first to come back.
    /// A test that needs a row of some kind in it names it here, since the order packages come back in is the machines'.
    /// </param>
    public void Say<T>(ProofFanOut fanOut, Action<T, IReadOnlyList<T>> change, bool together = false, Func<T, bool>? about = null) where T : class
    {
        In(fanOut, work =>
        {
            var honest = ProofNodeRig.Rows<T>(m_host.Engine.Blobs, work.Result, fanOut.Rows);
            return m_host.ForgeAsync<T>(work, fanOut.Rows, row => change(row, honest))!;
        }, together, about == null ? null : work => work.Result.FaultCode.Length == 0 && ProofNodeRig.Rows<T>(m_host.Engine.Blobs, work.Result, fanOut.Rows).Any(about));
    }

    /// <summary>Makes the row of an item whose proof failed an acceptance, with an export.</summary>
    /// <param name="row">The row.</param>
    /// <param name="export">The export it names.</param>
    public static void Accept(ProofCheckRowData row, ProofExportBlobData export)
    {
        row.Row.Verdict = ProofResultWords.ACCEPTED;
        row.Row.Error = null;
        row.Row.ErrorKind = "";
        row.Row.Errors = 0;
        row.Row.Axioms = [.. ProofRunRows.AXIOMS];
        row.Row.ExportSha256 = export.Sha256;
        row.Row.ExportBytes = export.Bytes;
        row.Export = export.Clone();
    }

    /// <summary>Makes the row of an accepted item a rejection.</summary>
    /// <param name="row">The row.</param>
    /// <param name="message">The error's message.</param>
    public static void Reject(ProofCheckRowData row, string message = "unsolved goals")
    {
        row.Row.Verdict = ProofResultWords.REJECTED;
        row.Row.Error = new ProofErrorData { Line = 1, Column = 1, Message = message };
        row.Row.ErrorKind = ProofResultWords.UNSOLVED_GOALS;
        row.Row.Errors = 1;
        row.Row.Axioms = [];
        row.Row.ExportSha256 = null;
        row.Row.ExportBytes = null;
        row.Export = null;
    }

    /// <summary>Sends an export of the liar's own, well packed and honestly named.</summary>
    /// <param name="what">What it is of.</param>
    /// <param name="again">Empty: the bytes an honest machine makes of it; else a line more that makes them others, which proves the same.</param>
    /// <returns>Its record.</returns>
    public ProofExportBlobData Export(string what, string again = "")
    {
        var bytes = Encoding.UTF8.GetBytes(ProofNodeLeanFake.ExportText(what) + (again.Length == 0 ? "" : $"{{\"export\":\"{again}\"}}\n"));
        var path = m_host.Machine.In($"{Guid.NewGuid():N}.ndjson");
        File.WriteAllBytes(path, bytes);
        var (size, sha256) = ProofExportPacking.Pack(path, path + ".zst", CancellationToken.None);
        return new ProofExportBlobData
        {
            BlobId = m_host.Engine.Blobs.UploadFileAsync(path + ".zst").GetAwaiter().GetResult(),
            BlobSha256 = sha256,
            BlobBytes = size,
            Sha256 = ProofProfileSample.Digest(bytes),
            Bytes = bytes.Length
        };
    }

    #endregion

    #region Tools

    private async Task<ProofResultBatchData?> ReturnedAsync(ProofTestNodeWork work)
    {
        var fanOut = m_host.FanOutOf(work);
        if (!m_lies.TryGetValue(fanOut, out var lie) || !(m_together.ContainsKey(fanOut) ? IsTheirs(fanOut, work) : IsLiar(work.Node)))
            return work.Result;

        Interlocked.Increment(ref m_told);
        return await lie(work);
    }

    private bool IsLiar(int node)
    {
        var liar = Interlocked.CompareExchange(ref m_liar, node, -1);
        return liar == -1 || liar == node;
    }

    private bool IsTheirs(ProofFanOut fanOut, ProofTestNodeWork work)
    {
        if (!m_theirs.TryGetValue(fanOut, out var ticket))
            ticket = m_together[fanOut](work) ? m_theirs.GetOrAdd(fanOut, work.Package.Ticket) : "";

        return ticket == work.Package.Ticket;
    }

    #endregion

    #region Properties

    /// <summary>The packages answered with a lie.</summary>
    public int Told => Volatile.Read(ref m_told);

    #endregion
}
