using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What every test of the fetch has: an archive of random bytes, a server on the loopback address, a
/// fetcher that does not wait, and the file it fetches into.
/// </summary>
public abstract class ProofProfileFetcherTestBase
{
    #region Constants

    /// <summary>The size of the archive.</summary>
    protected const int SIZE = 3 * (1 << 20) + 77;

    #endregion

    #region Fields

    /// <summary>The archive.</summary>
    protected static readonly byte[] BYTES = RandomNumberGenerator.GetBytes(SIZE);

    private protected ProofProfileFolder m_folder = null!;
    private protected ProofProfileServer m_server = null!;
    private protected ProofProfileFetcher m_fetcher = null!;
    private protected string m_file = "";

    #endregion

    #region SetUp

    /// <summary>Makes the folder, the server and the fetcher of one test.</summary>
    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_server = new ProofProfileServer();
        m_fetcher = new ProofProfileFetcher(Policy());
        m_file = m_folder.In("archive");
    }

    /// <summary>Ends the server and removes the folder.</summary>
    [TearDown]
    public void TearDown()
    {
        m_fetcher.Dispose();
        m_server.Dispose();
        m_folder.Dispose();
    }

    #endregion

    #region Tools

    /// <summary>The archive's pins, and the file the server gives for it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="origins">Where it may come from; null: the loopback address.</param>
    /// <returns>The archive.</returns>
    private protected ProofProfileArchive Archive(ProofProfileServerFile file, ProofProfileOrigins? origins = null)
    {
        return new ProofProfileArchive
        {
            Url = m_server.Serve("archive", file),
            Sha256 = ProofProfileSample.Digest(BYTES),
            Bytes = SIZE,
            Origins = origins ?? new ProofProfileOrigins([], loopback: true)
        };
    }

    /// <summary>A fetch that must fail, in words without a folder of the machine.</summary>
    /// <param name="archive">The archive.</param>
    /// <returns>The failure.</returns>
    private protected ProofProfileException Fails(ProofProfileArchive archive)
    {
        var failure = Assert.ThrowsAsync<ProofProfileException>(() => m_fetcher.FetchAsync(archive, m_file, null, CancellationToken.None))!;
        Assert.That(failure.Message, Does.Not.Contain(m_folder.Path), "no folder of the machine in the words");
        return failure;
    }

    /// <summary>A policy that waits for nothing.</summary>
    /// <param name="progress">How many bytes an attempt must bring to count as one that went on.</param>
    /// <returns>The policy.</returns>
    private protected static ProofProfileFetchPolicy Policy(long progress = 1 << 20)
    {
        return new ProofProfileFetchPolicy
        {
            Barren = 3,
            Attempts = 15,
            Progress = progress,
            Delay = TimeSpan.FromMilliseconds(1),
            LongestDelay = TimeSpan.FromMilliseconds(5),
            Stall = TimeSpan.FromMilliseconds(700)
        };
    }

    #endregion
}
