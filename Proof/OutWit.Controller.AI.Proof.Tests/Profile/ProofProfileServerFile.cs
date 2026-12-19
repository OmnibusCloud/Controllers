namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A file the loopback server gives, and how it misbehaves with it. Every rule is asked with the
/// number of the request for this file, from 1, and the byte the request asks from.
/// </summary>
internal sealed class ProofProfileServerFile
{
    #region Fields

    private readonly byte[]? m_bytes;
    private readonly string m_path = "";
    private int m_turns;

    #endregion

    #region Constructors

    /// <summary>A file of these bytes.</summary>
    /// <param name="bytes">The bytes.</param>
    public ProofProfileServerFile(byte[] bytes)
    {
        m_bytes = bytes;
        Length = bytes.Length;
    }

    /// <summary>A file of the disk.</summary>
    /// <param name="path">Its path.</param>
    public ProofProfileServerFile(string path)
    {
        m_path = path;
        Length = new FileInfo(path).Length;
    }

    #endregion

    #region Functions

    /// <summary>Opens the file's bytes.</summary>
    /// <returns>The stream.</returns>
    public Stream Open()
    {
        return m_bytes != null ? new MemoryStream(m_bytes, writable: false) : new FileStream(m_path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    /// <summary>Counts a request.</summary>
    /// <returns>Its number, from 1.</returns>
    public int Turn()
    {
        return Interlocked.Increment(ref m_turns);
    }

    #endregion

    #region Properties

    /// <summary>The file's size.</summary>
    public long Length { get; }

    /// <summary>A head in place of the server's own, its lines separated by line feeds and without the last ones; null: the server's own.</summary>
    public Func<int, long, string?>? Head { get; init; }

    /// <summary>Whether the file's bytes follow a head given by <see cref="Head"/>.</summary>
    public bool BodyAfterHead { get; init; }

    /// <summary>At which byte of the file the connection is cut; null: never.</summary>
    public Func<int, long, long>? BreakAt { get; init; }

    /// <summary>At which byte of the file the server falls silent; null: never.</summary>
    public Func<int, long, long>? SilentAt { get; init; }

    /// <summary>Whether a request for a range gets the whole file.</summary>
    public bool IgnoresRanges { get; init; }

    /// <summary>How long the server waits after every 64 KiB.</summary>
    public TimeSpan Pace { get; init; }

    #endregion
}
