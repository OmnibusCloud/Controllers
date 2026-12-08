using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What a machine's user sees while a verification runs, as a fraction and words: the export fetched
/// and its bytes, the toolchain made ready, the export's bytes read by the pre-check and written into
/// the job's folder, then the program's phase with the time it has run against its wall cap. A report
/// is made when the words change or the fraction moves by a hundredth, and at most a few a second.
/// The fraction of the program's phase is its time against the cap: a run seldom takes its cap, so it
/// says how much of the cap is left, not when the run ends.
/// </summary>
internal sealed class ProofReplayProgress : IProofProfileProgress
{
    #region Constants

    private const double FETCHED = 0.10;
    private const double PREPARED = 0.15;
    private const double CHECKED = 0.40;
    private const double WRITTEN = 0.50;
    private const double RAN = 0.99;
    private const double STEP = 0.01;
    private const double MEGABYTE = 1e6;
    private static readonly TimeSpan LEAST_BETWEEN = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Fields

    private readonly Action<double, string>? m_report;
    private readonly Stopwatch m_clock = Stopwatch.StartNew();
    private readonly object m_lock = new();
    private double m_fraction = -1;
    private string m_words = "";
    private TimeSpan m_reportedAt = -TimeSpan.FromDays(1);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the progress of one verification.
    /// </summary>
    /// <param name="report">Takes a fraction from 0 to 1 and the words; null: nobody hears.</param>
    public ProofReplayProgress(Action<double, string>? report)
    {
        m_report = report;
    }

    #endregion

    #region Functions

    /// <summary>The export's blob is fetched.</summary>
    /// <param name="bytes">Its size.</param>
    public void Fetching(long bytes)
    {
        Report(0, string.Create(CultureInfo.InvariantCulture, $"fetching the export, {bytes / MEGABYTE:F0} MB"));
    }

    /// <summary>The pre-check has read so many of the blob's bytes.</summary>
    /// <param name="done">The bytes read.</param>
    /// <param name="total">The blob's bytes.</param>
    public void Checking(long done, long total)
    {
        Report(Between(PREPARED, CHECKED, done, total), string.Create(CultureInfo.InvariantCulture, $"checking the export's structure, {done / MEGABYTE:F0} of {total / MEGABYTE:F0} MB"));
    }

    /// <summary>So many of the export's bytes are written into the job's folder.</summary>
    /// <param name="done">The bytes written.</param>
    /// <param name="total">The export's bytes.</param>
    public void Writing(long done, long total)
    {
        Report(Between(CHECKED, WRITTEN, done, total), string.Create(CultureInfo.InvariantCulture, $"writing the export, {done / MEGABYTE:F0} of {total / MEGABYTE:F0} MB"));
    }

    /// <summary>The program runs.</summary>
    /// <param name="phase">What it does, in words.</param>
    /// <param name="elapsed">How long it has run.</param>
    /// <param name="wall">Its wall cap.</param>
    public void Running(string phase, TimeSpan elapsed, TimeSpan wall)
    {
        var fraction = wall <= TimeSpan.Zero ? WRITTEN : Between(WRITTEN, RAN, (long)elapsed.TotalSeconds, (long)wall.TotalSeconds);
        Report(fraction, string.Create(CultureInfo.InvariantCulture, $"{phase}, {elapsed.TotalMinutes:F0} of at most {wall.TotalMinutes:F0} min"));
    }

    /// <summary>The verification is over.</summary>
    public void Done()
    {
        Report(1, "done", force: true);
    }

    #endregion

    #region Tools

    private static double Between(double from, double to, long done, long total)
    {
        return total <= 0 ? from : from + (to - from) * Math.Clamp(done / (double)total, 0, 1);
    }

    private void Report(double fraction, string words, bool force = false)
    {
        if (m_report == null)
            return;

        lock (m_lock)
        {
            var now = m_clock.Elapsed;
            var changed = words != m_words && !words.StartsWith(m_words.Split(',')[0], StringComparison.Ordinal);
            if (!force && !changed && (Math.Abs(fraction - m_fraction) < STEP || now - m_reportedAt < LEAST_BETWEEN))
                return;

            m_fraction = fraction;
            m_words = words;
            m_reportedAt = now;
        }

        m_report(fraction, words);
    }

    #endregion

    #region IProofProfileProgress

    /// <inheritdoc />
    public void Planned(long bytes)
    {
    }

    /// <inheritdoc />
    public void Step(ProofProfilePartKind part, ProofProfileStage stage)
    {
        Report(FETCHED, ProofNodeProgressSteps.Words(part, stage));
    }

    /// <inheritdoc />
    public void Bytes(ProofProfilePartKind part, ProofProfileStage stage, long done, long total)
    {
        Report(Between(FETCHED, PREPARED, done, total), ProofNodeProgressSteps.Words(part, stage, done, total));
    }

    #endregion
}
