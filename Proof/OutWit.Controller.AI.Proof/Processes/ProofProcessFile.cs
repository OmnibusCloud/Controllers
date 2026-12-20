using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Writes a program's standard output into a file byte for byte, as it comes, with the SHA-256 of
/// the bytes taken on the way: what a program that writes its result to standard output (Lean's
/// exporter) gave, unchanged. Past its bound everything is drained and counted, never written, so
/// the program never waits on a full pipe and the disk never takes more than the bound. A file
/// that cannot be written is recorded, and the stream is drained to its end all the same.
/// </summary>
internal sealed class ProofProcessFile : IProofProcessPump, IDisposable
{
    #region Constants

    private const int CHUNK = 1 << 20;

    #endregion

    #region Fields

    private readonly string m_path;
    private readonly long m_cap;
    private readonly IncrementalHash m_hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private Exception? m_error;
    private bool m_disposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a pump into a file, which it makes (or empties) when it starts.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="cap">The most bytes written.</param>
    public ProofProcessFile(string path, long cap)
    {
        m_path = path;
        m_cap = Math.Max(0, cap);
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Pump(Stream stream)
    {
        var buffer = new byte[CHUNK];
        FileStream? file = null;
        try
        {
            file = Open();
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                Take(file, buffer.AsSpan(0, read));
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            Close(file);
        }
    }

    /// <summary>
    /// Throws what kept the file from being written when that was a full disk: the machine's want, of which no answer
    /// about the program may be made. Any other reason is told by <see cref="WriteFailed"/> alone.
    /// </summary>
    /// <exception cref="IOException">The disk is full.</exception>
    public void ThrowIfDiskFull()
    {
        if (m_error is { } error && ProofProfileException.IsDiskFull(error))
            ExceptionDispatchInfo.Throw(error);
    }

    /// <summary>Releases the hash. Never throws.</summary>
    public void Dispose()
    {
        if (m_disposed)
            return;

        m_disposed = true;
        m_hash.Dispose();
    }

    #endregion

    #region Tools

    private FileStream? Open()
    {
        try
        {
            return new FileStream(m_path, FileMode.Create, FileAccess.Write, FileShare.Read, CHUNK);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            m_error = exception;
            return null;
        }
    }

    private void Take(FileStream? file, ReadOnlySpan<byte> bytes)
    {
        var room = m_cap - Bytes;
        if (room < bytes.Length)
        {
            Dropped += bytes.Length - Math.Max(0, room);
            bytes = bytes[..(int)Math.Max(0, room)];
        }

        if (bytes.IsEmpty)
            return;

        Bytes += bytes.Length;
        m_hash.AppendData(bytes);
        if (file == null || WriteFailed)
            return;

        try
        {
            file.Write(bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            m_error = exception;
        }
    }

    private void Close(FileStream? file)
    {
        try
        {
            file?.Dispose();
        }
        catch (IOException exception)
        {
            m_error ??= exception;
        }

        Sha256 = Convert.ToHexStringLower(m_hash.GetHashAndReset());
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public long Bytes { get; private set; }

    /// <inheritdoc />
    public long Dropped { get; private set; }

    /// <summary>The SHA-256 of the bytes taken, in lower-case hex, once the stream has ended; empty before.</summary>
    public string Sha256 { get; private set; } = "";

    /// <summary>Whether the file could not be made or written: its bytes are then not the ones taken.</summary>
    public bool WriteFailed => m_error != null;

    #endregion
}
