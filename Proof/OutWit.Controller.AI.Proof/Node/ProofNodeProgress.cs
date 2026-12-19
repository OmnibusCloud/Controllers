using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a node knows about its share of one job's step: how many packages it was given, how the
/// profile's preparation goes, how many entries are done. A node starts every package of its share
/// together, so the totals are known at once; each package then reports through here, and the host
/// receives one picture of the share: the preparation first, when something has to be fetched or built
/// ("preparing Lean and Mathlib: fetching Mathlib, 120 of 475 MB"), then the work ("51/256 proofs
/// checked, 12/40 exported"). The fraction is the share's, and never goes back: a preparation that makes
/// something has three tenths of it, the work the rest; a profile that is held has no part of it. A
/// package the node could not work on counts its entries as done: nothing more will come of them here.
/// </summary>
internal sealed class ProofNodeProgress : IProofProfileProgress
{
    #region Constants

    /// <summary>The part of the fraction a preparation has that makes something.</summary>
    public const double PREPARATION = 0.3;

    /// <summary>Progress reaches the host at most this often; the reports that end a phase always do.</summary>
    private static readonly TimeSpan REPORT_INTERVAL = TimeSpan.FromMilliseconds(500);

    #endregion

    #region Fields

    /// <summary>The shares with packages on this node now.</summary>
    private static readonly Dictionary<(Guid Job, ProofNodeWork Work), ProofNodeProgress> SHARES = new();

    private readonly (Guid Job, ProofNodeWork Work) m_key;
    private readonly Action<double, string>? m_report;
    private readonly ILogger m_logger;
    private readonly Stopwatch m_clock = Stopwatch.StartNew();
    private readonly object m_lock = new();
    private TimeSpan m_lastReport = TimeSpan.MinValue;
    private int m_active;
    private int m_packages;
    private int m_entries;
    private int m_checked;
    private int m_exports;
    private int m_exported;
    private bool m_makes;
    private double m_prepared;
    private string m_preparing = "";
    private double m_most;

    #endregion

    #region Constructors

    private ProofNodeProgress((Guid Job, ProofNodeWork Work) key, Action<double, string>? report, ILogger logger)
    {
        m_key = key;
        m_report = report;
        m_logger = logger;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Registers a package of a job on this node; the first one of a job's step starts its picture.
    /// </summary>
    /// <param name="jobId">The job.</param>
    /// <param name="work">What is done with the package's entries.</param>
    /// <param name="entries">How many it names.</param>
    /// <param name="report">The host's sink of progress (fraction, stage); null when it has none.</param>
    /// <param name="logger">Receives the line that sums the share up.</param>
    /// <returns>The picture; <see cref="Leave"/> takes the package out of it.</returns>
    public static ProofNodeProgress Enter(Guid jobId, ProofNodeWork work, int entries, Action<double, string>? report, ILogger logger)
    {
        ProofNodeProgress progress;
        lock (SHARES)
        {
            if (!SHARES.TryGetValue((jobId, work), out progress!))
                SHARES[(jobId, work)] = progress = new ProofNodeProgress((jobId, work), report, logger);

            lock (progress.m_lock)
            {
                progress.m_active++;
                progress.m_packages++;
                progress.m_entries += Math.Max(0, entries);
            }
        }

        progress.Report(force: false);
        return progress;
    }

    /// <summary>The preparation is over, or there was nothing to do.</summary>
    public void Prepared()
    {
        lock (m_lock)
        {
            m_preparing = "";
            m_prepared = m_makes ? 1 : 0;
        }

        Report(force: true);
    }

    /// <summary>An entry was worked on.</summary>
    /// <param name="export">Whether its export is still to be made and sent (<see cref="Exported"/>).</param>
    public void Checked(bool export = false)
    {
        bool last;
        lock (m_lock)
        {
            m_checked++;
            m_exports += export ? 1 : 0;
            last = m_checked >= m_entries;
        }

        Report(force: last);
    }

    /// <summary>The export of an entry is sent, or will not be made.</summary>
    public void Exported()
    {
        bool last;
        lock (m_lock)
            last = ++m_exported >= m_exports;

        Report(force: last);
    }

    /// <summary>
    /// A package has left the node: its rows are sent, or it was refused, or the job ended.
    /// </summary>
    /// <param name="left">Its entries that were not worked on here, and will not be.</param>
    public void Leave(int left)
    {
        bool last;
        lock (SHARES)
        {
            lock (m_lock)
            {
                m_checked += Math.Max(0, left);
                last = --m_active == 0;
            }

            if (last)
                SHARES.Remove(m_key);
        }

        Report(force: true);
        if (last)
            m_logger.LogInformation("Proof: this node's share of a job is over: {Entries} {Work} in {Packages} package(s), {Seconds:F0} s", m_entries, Words(m_key.Work), m_packages, m_clock.Elapsed.TotalSeconds);
    }

    #endregion

    #region IProofProfileProgress

    /// <inheritdoc />
    public void Planned(long bytes)
    {
        lock (m_lock)
            m_makes |= bytes > 0;
    }

    /// <inheritdoc />
    public void Step(ProofProfilePartKind part, ProofProfileStage stage)
    {
        lock (m_lock)
        {
            // Another package of this share may be preparing: what a package that waits says is less than that.
            if (stage == ProofProfileStage.Wait && m_preparing.Length > 0)
                return;

            m_makes |= stage is not (ProofProfileStage.Wait or ProofProfileStage.Look);
            m_preparing = ProofNodeProgressSteps.Words(part, stage);
            m_prepared = Math.Max(m_prepared, ProofNodeProgressSteps.Fraction(part, stage, 0));
        }

        Report(force: true);
    }

    /// <inheritdoc />
    public void Bytes(ProofProfilePartKind part, ProofProfileStage stage, long done, long total)
    {
        lock (m_lock)
        {
            m_preparing = ProofNodeProgressSteps.Words(part, stage, done, total);
            m_prepared = Math.Max(m_prepared, ProofNodeProgressSteps.Fraction(part, stage, total <= 0 ? 0 : (double)done / total));
        }

        Report(force: false);
    }

    #endregion

    #region Tools

    private void Report(bool force)
    {
        if (m_report == null)
            return;

        double fraction;
        string stage;
        lock (m_lock)
        {
            var now = m_clock.Elapsed;
            if (!force && m_lastReport != TimeSpan.MinValue && now - m_lastReport < REPORT_INTERVAL)
                return;

            m_lastReport = now;

            // An entry whose export is still to come is half done.
            var done = m_entries == 0 ? 0 : Math.Min(1, (m_checked - 0.5 * (m_exports - m_exported)) / m_entries);
            var share = m_makes ? PREPARATION : 0;
            m_most = Math.Max(m_most, share * m_prepared + (1 - share) * done);
            fraction = m_most;
            stage = m_preparing.Length > 0 && m_checked == 0 ? m_preparing : Work();
        }

        m_report(fraction, stage);
    }

    private string Work()
    {
        var work = string.Create(CultureInfo.InvariantCulture, $"{Math.Min(m_checked, m_entries)}/{m_entries} {Words(m_key.Work)}");
        return m_exports == 0 ? work : work + string.Create(CultureInfo.InvariantCulture, $", {m_exported}/{m_exports} exported");
    }

    private static string Words(ProofNodeWork work)
    {
        return work switch
        {
            ProofNodeWork.Check => "proofs checked",
            ProofNodeWork.Challenges => "statements exported",
            ProofNodeWork.Confirm => "proofs confirmed",
            ProofNodeWork.Profile => "profiles made",
            ProofNodeWork.Export => "projects exported",
            ProofNodeWork.Replay => "modules replayed",
            _ => "done"
        };
    }

    #endregion

    #region Properties

    /// <summary>The entries nothing more is to be done for: those worked on, but for the ones whose export is still to come.</summary>
    public int Finished
    {
        get
        {
            lock (m_lock)
                return m_checked - (m_exports - m_exported);
        }
    }

    #endregion
}
