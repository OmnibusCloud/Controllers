using System.Text;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The names a packed file of Mathlib's cache unpacks to, read from its head before any program unpacks it. A packed
/// file holds one module: four bytes of its form and eight of a hash, then the path of the module's trace
/// (<c>./.lake/build/lib/lean/Mathlib/Logic/Basic.trace</c>), then its files, the compiled module's parts first, each path
/// ended by a zero byte. Beside every file the unpacker writes the file's hash, under its name with
/// <see cref="HASH"/>.
/// </summary>
internal static class ProofProfilePacked
{
    #region Constants

    /// <summary>What the name of a file's hash, which the unpacker writes beside it, ends with.</summary>
    public const string HASH = ".hash";

    private const int FORM = 12;
    private const int HEAD = 4096;
    private const string HERE = "./";
    private const string TRACE = ".trace";
    private const string OLEAN = ".olean";
    private const string OLEAN_PRIVATE = ".olean.private";

    #endregion

    #region Functions

    /// <summary>
    /// The length of the longest path, below the folder a packed file is unpacked into, of a file Lean reads of it.
    /// </summary>
    /// <param name="file">The packed file.</param>
    /// <returns>The length, in characters; 0 when its head is not in the form.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static int Longest(string file)
    {
        var head = new byte[HEAD];
        int read;
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 0))
            read = stream.ReadAtLeast(head, HEAD, throwOnEndOfStream: false);

        return Longest(head.AsSpan(0, read));
    }

    /// <summary>The same of a packed file's first bytes.</summary>
    /// <param name="head">The bytes.</param>
    /// <returns>The length, in characters; 0 when they are not in the form.</returns>
    public static int Longest(ReadOnlySpan<byte> head)
    {
        if (head.Length <= FORM || !head.StartsWith("LT"u8))
            return 0;

        var end = head[FORM..].IndexOf((byte)0);
        var trace = end < 0 ? "" : Encoding.UTF8.GetString(head.Slice(FORM, end));
        if (!trace.EndsWith(TRACE, StringComparison.Ordinal))
            return 0;

        var module = trace[..^TRACE.Length];
        var whole = head.IndexOf(Encoding.UTF8.GetBytes(module + OLEAN_PRIVATE + "\0")) >= 0;
        return module.Length - (module.StartsWith(HERE, StringComparison.Ordinal) ? HERE.Length : 0) + (whole ? OLEAN_PRIVATE : OLEAN).Length;
    }

    #endregion
}
