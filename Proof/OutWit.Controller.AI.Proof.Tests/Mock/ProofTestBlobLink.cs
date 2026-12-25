using System.Collections.Concurrent;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Machines behind a link: they belong to another server, whose blob store is not the job's. A blob goes there
/// when what a machine is given names it, and comes back when what a machine returns names it
/// (<see cref="ProofTestBlobWalk"/>), under its id; nothing else crosses. A machine is given no blob that was
/// not carried to it, its own uploads included: the next package may go to a machine of the job's own server.
/// </summary>
internal sealed class ProofTestBlobLink
{
    #region Fields

    private readonly ProofTestBlobService m_home;

    private readonly ConcurrentDictionary<Guid, bool> m_carried = new();

    #endregion

    #region Constructors

    /// <summary>Makes the link.</summary>
    /// <param name="home">The blobs of the job's server.</param>
    /// <param name="folder">The folder of the other server's.</param>
    public ProofTestBlobLink(ProofTestBlobService home, string folder)
    {
        m_home = home;
        Away = new ProofTestBlobService(folder)
        {
            BeforeDownload = blobId => m_carried.ContainsKey(blobId) ? Task.CompletedTask : throw new FileNotFoundException("The blob was not carried over the link.")
        };
    }

    #endregion

    #region Functions

    /// <summary>Carries what a machine is given over the link.</summary>
    /// <param name="values">What it is given.</param>
    public void Send(IEnumerable<object?> values)
    {
        foreach (var blobId in values.SelectMany(ProofTestBlobWalk.Find).Where(m_home.Holds))
        {
            lock (m_carried)
            {
                if (!m_carried.ContainsKey(blobId))
                    Away.Take(blobId, m_home);

                m_carried[blobId] = true;
            }
        }
    }

    /// <summary>Carries what a machine returned back over the link.</summary>
    /// <param name="values">What it returned.</param>
    public void Return(IEnumerable<object?> values)
    {
        foreach (var blobId in values.SelectMany(ProofTestBlobWalk.Find).Where(blobId => Away.Holds(blobId) && !m_home.Holds(blobId)))
        {
            m_home.Take(blobId, Away);
            Returned[blobId] = true;
        }
    }

    #endregion

    #region Properties

    /// <summary>The blobs of the other server: what the machines read and write.</summary>
    public ProofTestBlobService Away { get; }

    /// <summary>The blobs that came back.</summary>
    public ConcurrentDictionary<Guid, bool> Returned { get; } = new();

    #endregion
}
