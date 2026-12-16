using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The disk a making of a replay profile took: the least free disk of its volume while it ran, against what was free when
/// it began, and what it left in the job's folder. The volume is the build server's own, and little else writes on it.
/// </summary>
internal sealed class ProofProfileMakeRoom : IDisposable
{
    #region Constants

    private static readonly TimeSpan EVERY = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Fields

    private readonly string m_folder;
    private readonly long m_before;
    private readonly Timer m_timer;
    private long m_least;

    #endregion

    #region Constructors

    /// <summary>Begins to watch.</summary>
    /// <param name="folder">The job's folder.</param>
    public ProofProfileMakeRoom(string folder)
    {
        m_folder = folder;
        m_before = ProofProfileDisk.Free(folder);
        m_least = m_before;
        m_timer = new Timer(_ => Look(), null, EVERY, EVERY);
    }

    #endregion

    #region Functions

    /// <summary>Ends the watch, and measures what is in the job's folder.</summary>
    public void Dispose()
    {
        m_timer.Dispose();
        Look();
        foreach (var file in ProofProfileWalk.Files(m_folder))
        {
            Files++;
            Bytes += (file.Size + ProofProfileNeed.FILE - 1) / ProofProfileNeed.FILE * ProofProfileNeed.FILE;
            if (file.Path.Length > Longest.Length)
                Longest = file.Path;
        }
    }

    #endregion

    #region Tools

    private void Look()
    {
        var free = ProofProfileDisk.Free(m_folder);
        if (free >= 0)
            m_least = Math.Min(Interlocked.Read(ref m_least), free);
    }

    #endregion

    #region Properties

    /// <summary>The most disk of the volume that was taken at a time.</summary>
    public long Taken => m_before - m_least;

    /// <summary>The files left in the job's folder.</summary>
    public int Files { get; private set; }

    /// <summary>Their bytes, each file's in whole allocation units.</summary>
    public long Bytes { get; private set; }

    /// <summary>The longest path below the job's folder.</summary>
    public string Longest { get; private set; } = "";

    #endregion
}
