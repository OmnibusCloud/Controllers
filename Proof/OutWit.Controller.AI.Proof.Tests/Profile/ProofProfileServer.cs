using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A server of files on the loopback address, for the tests of the fetch: it gives a file whole, or
/// the rest of it to a request for a range, and misbehaves where a test says so
/// (<see cref="ProofProfileServerFile"/>). It counts the requests and the bytes it sent. Written on
/// sockets, so that a broken or silent answer is exactly what the test made it.
/// </summary>
internal sealed class ProofProfileServer : IDisposable
{
    #region Constants

    private const int CHUNK = 64 << 10;

    #endregion

    #region Fields

    private readonly TcpListener m_listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource m_stop = new();
    private readonly Dictionary<string, ProofProfileServerFile> m_files = new(StringComparer.Ordinal);
    private readonly List<string> m_requests = [];
    private readonly object m_lock = new();
    private long m_sent;

    #endregion

    #region Constructors

    /// <summary>Starts the server on a free port.</summary>
    public ProofProfileServer()
    {
        m_listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    #endregion

    #region Functions

    /// <summary>Serves a file.</summary>
    /// <param name="name">Its name in the address.</param>
    /// <param name="file">The file, and how it is served.</param>
    /// <returns>Its address.</returns>
    public string Serve(string name, ProofProfileServerFile file)
    {
        lock (m_lock)
            m_files["/" + name] = file;

        return Address + name;
    }

    /// <summary>Ends the server: connections are cut.</summary>
    public void Dispose()
    {
        m_stop.Cancel();
        m_listener.Stop();
    }

    #endregion

    #region Tools

    private async Task AcceptAsync()
    {
        while (!m_stop.IsCancellationRequested)
        {
            try
            {
                var client = await m_listener.AcceptTcpClientAsync(m_stop.Token);
                _ = Task.Run(() => TalkAsync(client));
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task TalkAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var head = await HeadAsync(stream);
                if (head.Length > 0)
                    await AnswerAsync(stream, head);
            }
            catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task<string> HeadAsync(NetworkStream stream)
    {
        var head = new StringBuilder();
        var one = new byte[1];
        while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            if (await stream.ReadAsync(one, m_stop.Token) == 0)
                return "";

            head.Append((char)one[0]);
        }

        return head.ToString();
    }

    private async Task AnswerAsync(NetworkStream stream, string head)
    {
        var lines = head.Split("\r\n");
        var path = lines[0].Split(' ')[1];
        var range = lines.FirstOrDefault(line => line.StartsWith("Range: bytes=", StringComparison.OrdinalIgnoreCase));
        var from = range == null ? 0 : long.Parse(range["Range: bytes=".Length..].TrimEnd('-'), CultureInfo.InvariantCulture);
        ProofProfileServerFile? file;
        int turn;
        lock (m_lock)
        {
            m_requests.Add(range == null ? path : $"{path} from {from}");
            m_files.TryGetValue(path, out file);
            turn = file?.Turn() ?? 0;
        }

        if (file == null)
        {
            await WriteAsync(stream, "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            return;
        }

        if (file.Head?.Invoke(turn, from) is { } given)
        {
            await WriteAsync(stream, given.Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\nConnection: close\r\n\r\n");
            if (!file.BodyAfterHead)
                return;
        }
        else
        {
            var whole = from == 0 || file.IgnoresRanges;
            from = whole ? 0 : from;
            await WriteAsync(stream, whole
                ? $"HTTP/1.1 200 OK\r\nContent-Length: {file.Length}\r\nConnection: close\r\n\r\n"
                : $"HTTP/1.1 206 Partial Content\r\nContent-Range: bytes {from}-{file.Length - 1}/{file.Length}\r\nContent-Length: {file.Length - from}\r\nConnection: close\r\n\r\n");
        }

        await BodyAsync(stream, file, from, turn);
    }

    private async Task BodyAsync(NetworkStream stream, ProofProfileServerFile file, long from, int turn)
    {
        await using var body = file.Open();
        body.Seek(from, SeekOrigin.Begin);
        var stop = file.BreakAt?.Invoke(turn, from) ?? long.MaxValue;
        var silent = file.SilentAt?.Invoke(turn, from) ?? long.MaxValue;
        var buffer = new byte[CHUNK];
        var at = from;
        while (at < file.Length)
        {
            var count = (int)Math.Min(Math.Min(CHUNK, Math.Min(stop, silent) - at), file.Length - at);
            if (count <= 0)
                break;

            var read = await body.ReadAsync(buffer.AsMemory(0, count), m_stop.Token);
            await stream.WriteAsync(buffer.AsMemory(0, read), m_stop.Token);
            at += read;
            Interlocked.Add(ref m_sent, read);
            if (file.Pace > TimeSpan.Zero)
                await Task.Delay(file.Pace, m_stop.Token);
        }

        // Silent: the connection stays open and nothing comes.
        if (at >= silent)
            await Task.Delay(Timeout.Infinite, m_stop.Token);
    }

    private async Task WriteAsync(NetworkStream stream, string text)
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes(text), m_stop.Token);
    }

    #endregion

    #region Properties

    /// <summary>The server's address, with a slash at the end.</summary>
    public string Address => $"http://127.0.0.1:{((IPEndPoint)m_listener.LocalEndpoint).Port}/";

    /// <summary>The requests so far: the path, and where a range was asked for, from which byte.</summary>
    public IReadOnlyList<string> Requests
    {
        get
        {
            lock (m_lock)
                return [.. m_requests];
        }
    }

    /// <summary>The bytes of files sent so far.</summary>
    public long Sent => Interlocked.Read(ref m_sent);

    #endregion
}
