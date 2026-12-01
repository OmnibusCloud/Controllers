using System.Text;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Reads a program's standard output to its end and hands it on line by line, within bounds: a
/// line longer than the line cap is counted and skipped, and past the output cap everything is
/// drained and counted, never held. The program never waits on a full pipe, whatever it says.
/// </summary>
internal sealed class ProofProcessLines
{
    #region Constants

    private const int CHUNK = 64 << 10;
    private const byte LINE_FEED = (byte)'\n';
    private const byte CARRIAGE_RETURN = (byte)'\r';

    #endregion

    #region Fields

    private readonly IProofProcessSink m_sink;
    private readonly int m_lineCap;
    private readonly long m_outputCap;
    private readonly MemoryStream m_line = new();
    private long m_overlong = -1;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a reader of one stream.
    /// </summary>
    /// <param name="sink">What takes the lines.</param>
    /// <param name="lineCap">The longest line read, in bytes.</param>
    /// <param name="outputCap">The most read, in bytes.</param>
    public ProofProcessLines(IProofProcessSink sink, int lineCap, long outputCap)
    {
        m_sink = sink;
        m_lineCap = Math.Max(1, lineCap);
        m_outputCap = Math.Max(0, outputCap);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the stream to its end. An error of the stream ends the reading as its end does.
    /// </summary>
    /// <param name="stream">The stream.</param>
    public void Pump(Stream stream)
    {
        var buffer = new byte[CHUNK];
        try
        {
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                Take(buffer.AsSpan(0, read));
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }

        Finish();
    }

    /// <summary>
    /// Takes bytes as they came.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    public void Take(ReadOnlySpan<byte> bytes)
    {
        var room = m_outputCap - Bytes;
        if (room <= 0)
        {
            Dropped += bytes.Length;
            return;
        }

        if (bytes.Length > room)
        {
            Dropped += bytes.Length - room;
            bytes = bytes[..(int)room];
        }

        Bytes += bytes.Length;
        while (!bytes.IsEmpty)
        {
            var end = bytes.IndexOf(LINE_FEED);
            var part = end < 0 ? bytes : bytes[..end];
            Append(part);
            if (end < 0)
                return;

            EndLine();
            bytes = bytes[(end + 1)..];
        }
    }

    /// <summary>Hands on a last line that has no line end.</summary>
    public void Finish()
    {
        if (m_line.Length > 0 || m_overlong >= 0)
            EndLine();
    }

    #endregion

    #region Tools

    private void Append(ReadOnlySpan<byte> part)
    {
        if (m_overlong >= 0)
        {
            m_overlong += part.Length;
            return;
        }

        if (m_line.Length + part.Length > m_lineCap)
        {
            m_overlong = m_line.Length + part.Length;
            m_line.SetLength(0);
            return;
        }

        m_line.Write(part);
    }

    private void EndLine()
    {
        if (m_overlong >= 0)
        {
            m_sink.Overlong(m_overlong);
            m_overlong = -1;
            return;
        }

        var line = m_line.GetBuffer().AsSpan(0, (int)m_line.Length);
        if (!line.IsEmpty && line[^1] == CARRIAGE_RETURN)
            line = line[..^1];

        m_sink.Line(Encoding.UTF8.GetString(line));
        m_line.SetLength(0);
    }

    #endregion

    #region Properties

    /// <summary>The bytes read.</summary>
    public long Bytes { get; private set; }

    /// <summary>The bytes past the output cap, drained and not read.</summary>
    public long Dropped { get; private set; }

    #endregion
}
