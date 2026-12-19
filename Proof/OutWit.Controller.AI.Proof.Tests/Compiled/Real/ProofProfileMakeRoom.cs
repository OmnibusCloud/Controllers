using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The disk a making of a replay profile took: the least free disk of the job's volume and of the store's while it ran,
/// against what was free when it began, and what it left in the job's folder. The volumes are the build server's own, and
/// little else writes on them.
/// </summary>
internal sealed class ProofProfileMakeRoom : IDisposable
{
    #region Constants

    private static readonly TimeSpan EVERY = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Fields

    private readonly string m_folder;
    private readonly string m_store;
    private readonly (long Folder, long Store) m_before;
    private readonly Timer m_timer;
    private long m_folderTaken;
    private long m_storeTaken;

    #endregion

    #region Constructors

    /// <summary>Begins to watch.</summary>
    /// <param name="folder">The job's folder.</param>
    /// <param name="store">The store's.</param>
    public ProofProfileMakeRoom(string folder, string store)
    {
        m_folder = folder;
        m_store = store;
        m_before = (ProofProfileDisk.Free(folder), ProofProfileDisk.Free(store));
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
        m_folderTaken = Math.Max(Interlocked.Read(ref m_folderTaken), m_before.Folder - ProofProfileDisk.Free(m_folder));
        m_storeTaken = Math.Max(Interlocked.Read(ref m_storeTaken), m_before.Store - ProofProfileDisk.Free(m_store));
    }

    #endregion

    #region Properties

    /// <summary>The most disk of the job's volume that was taken at a time.</summary>
    public long FolderTaken => m_folderTaken;

    /// <summary>The most disk of the store's volume that was taken at a time; the same when it is the same volume.</summary>
    public long StoreTaken => m_storeTaken;

    /// <summary>The most both took, each at its own time where they are two.</summary>
    public long Taken => ProofProfileDisk.IsShared(m_folder, m_store) ? Math.Max(m_folderTaken, m_storeTaken) : m_folderTaken + m_storeTaken;

    /// <summary>The files left in the job's folder.</summary>
    public int Files { get; private set; }

    /// <summary>Their bytes, each file's in whole allocation units.</summary>
    public long Bytes { get; private set; }

    /// <summary>The longest path below the job's folder.</summary>
    public string Longest { get; private set; } = "";

    #endregion
}
