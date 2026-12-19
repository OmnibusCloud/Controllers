using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Keys;

/// <summary>
/// Writes the canonical encoding a key is the SHA-256 of: the encoding's version byte, then the
/// fields in a fixed order, each with its boundary kept. A text is its length in bytes (four bytes,
/// high byte first) and its UTF-8 bytes; a number is eight bytes, high byte first; a flag is one
/// byte; a list is its count (four bytes) and its texts in order. No two different sequences of
/// fields write the same bytes, so no two inputs that differ in a field, in a boundary or in the
/// order of a list share a key.
/// </summary>
internal sealed class ProofKeyWriter
{
    #region Fields

    private readonly MemoryStream m_bytes = new();

    #endregion

    #region Constructors

    /// <summary>Starts an encoding with its version byte and the name of the key it is for.</summary>
    /// <param name="version">The encoding's version.</param>
    /// <param name="kind">The key it is for: two kinds of key never share an encoding.</param>
    public ProofKeyWriter(byte version, string kind)
    {
        m_bytes.WriteByte(version);
        Text(kind);
    }

    #endregion

    #region Functions

    /// <summary>Writes a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>This writer.</returns>
    public ProofKeyWriter Text(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Length(bytes.Length);
        m_bytes.Write(bytes);
        return this;
    }

    /// <summary>Writes a number.</summary>
    /// <param name="number">The number.</param>
    /// <returns>This writer.</returns>
    public ProofKeyWriter Number(long number)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(bytes, number);
        m_bytes.Write(bytes);
        return this;
    }

    /// <summary>Writes a flag.</summary>
    /// <param name="flag">The flag.</param>
    /// <returns>This writer.</returns>
    public ProofKeyWriter Flag(bool flag)
    {
        m_bytes.WriteByte(flag ? (byte)1 : (byte)0);
        return this;
    }

    /// <summary>Writes a list of texts, in its order.</summary>
    /// <param name="texts">The texts.</param>
    /// <returns>This writer.</returns>
    public ProofKeyWriter Texts(IReadOnlyList<string> texts)
    {
        Length(texts.Count);
        foreach (var text in texts)
            Text(text);

        return this;
    }

    /// <summary>The encoding written so far.</summary>
    /// <returns>Its bytes.</returns>
    public byte[] Bytes()
    {
        return m_bytes.ToArray();
    }

    /// <summary>The key: the SHA-256 of the encoding, as 64 lower-case hexadecimal digits.</summary>
    /// <returns>The key.</returns>
    public string Key()
    {
        return Convert.ToHexStringLower(SHA256.HashData(m_bytes.GetBuffer().AsSpan(0, (int)m_bytes.Length)));
    }

    private void Length(int length)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, length);
        m_bytes.Write(bytes);
    }

    #endregion
}
