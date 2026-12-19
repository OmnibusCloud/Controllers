using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What every test of the preparation has: a folder of its own with the store in it, a server on the
/// loopback address that gives the small profile, a fetcher, and stand-ins of the toolchain's programs.
/// </summary>
public abstract class ProofProfilePreparationTestBase
{
    #region Fields

    private protected static readonly ProofProfileSample SAMPLE = new();

    private protected ProofProfileFolder m_folder = null!;
    private protected ProofProfileServer m_server = null!;
    private protected ProofProfileFetcher m_fetcher = null!;
    private protected ProofProfileToolsFake m_tools = null!;

    #endregion

    #region SetUp

    /// <summary>Makes the folder, the server and the programs of one test.</summary>
    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_folder.Write("beside/file", "not the store's");
        m_server = new ProofProfileServer();
        m_fetcher = new ProofProfileFetcher(new ProofProfileFetchPolicy { Barren = 3, Delay = TimeSpan.FromMilliseconds(1), Stall = TimeSpan.FromSeconds(10) });
        m_tools = new ProofProfileToolsFake(SAMPLE);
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

    /// <summary>A preparation in the test's store.</summary>
    /// <param name="set">What it prepares; null: the small profile, from the test's server.</param>
    /// <param name="tools">The toolchain's programs; null: the test's stand-ins.</param>
    /// <param name="free">The free disk; null: enough.</param>
    /// <returns>The preparation.</returns>
    private protected ProofProfilePreparation Preparation(ProofProfileSet? set = null, ProofProfileToolsFake? tools = null, Func<string, long>? free = null)
    {
        return new ProofProfilePreparation(set ?? SAMPLE.Served(m_server), new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store"))), m_fetcher, tools ?? m_tools, free ?? (_ => 1L << 40));
    }

    /// <summary>A preparation of another profile in the test's store.</summary>
    /// <param name="sample">The profile.</param>
    /// <param name="tools">Its toolchain's programs.</param>
    /// <returns>The preparation.</returns>
    private protected ProofProfilePreparation Preparation(ProofProfileSample sample, ProofProfileToolsFake tools)
    {
        return Preparation(sample.Served(m_server), tools);
    }

    #endregion
}
