using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// One line of an export as it is read, token by token, in the one order the exporter writes: a
/// reader asks for what the format has next (this key, a number, the end of the object), and
/// anything else is a refusal with the code <see cref="ProofExportCodes.JSON_INVALID"/>, reported
/// and answered with false. The JSON itself is read by the runtime's reader, which is not
/// recursive and holds the nesting to the limit given; it throws on a text that is no JSON, and
/// whoever reads the line catches that once (<see cref="ProofExportLine"/>).
/// </summary>
internal ref struct ProofExportCursor
{
    #region Fields

    private readonly ProofExportRefusal m_refusal;

    private Utf8JsonReader m_reader;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts reading a line.
    /// </summary>
    /// <param name="line">The line, without its line break.</param>
    /// <param name="maxDepth">The deepest nesting of objects and arrays allowed.</param>
    /// <param name="refusal">Where a broken rule is reported.</param>
    public ProofExportCursor(ReadOnlySpan<byte> line, int maxDepth, ProofExportRefusal refusal)
    {
        m_refusal = refusal;
        m_reader = new Utf8JsonReader(line, new JsonReaderOptions { MaxDepth = maxDepth });
    }

    #endregion

    #region Structure

    /// <summary>Reads the start of an object.</summary>
    /// <returns>False when something else is next.</returns>
    public bool Object()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.StartObject || Refuse("an object was expected"));
    }

    /// <summary>Reads the end of the object being read: the format names no further key.</summary>
    /// <returns>False when something else is next.</returns>
    public bool End()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.EndObject || Refuse("a key the format does not name, or one out of the exporter's order"));
    }

    /// <summary>Reads a key of the object being read, whichever it is: written plainly, without an escape.</summary>
    /// <param name="ended">True when the object ended instead.</param>
    /// <returns>False when neither a plain key nor the end of the object is next.</returns>
    public bool AnyKey(out bool ended)
    {
        ended = false;
        if (!Next())
            return false;

        if (m_reader.TokenType == JsonTokenType.EndObject)
        {
            ended = true;
            return true;
        }

        return m_reader.TokenType == JsonTokenType.PropertyName && !m_reader.ValueIsEscaped || Refuse("a key was expected, written without an escape");
    }

    /// <summary>Reads the one key the format has next.</summary>
    /// <param name="key">The key.</param>
    /// <returns>False when another key, or anything else, is next.</returns>
    public bool Key(ReadOnlySpan<byte> key)
    {
        return Next() && (m_reader.TokenType == JsonTokenType.PropertyName && !m_reader.ValueIsEscaped && m_reader.ValueSpan.SequenceEqual(key) || Refuse("a key of the format is missing, or is not where the exporter writes it"));
    }

    /// <summary>Reads the start of an array.</summary>
    /// <returns>False when something else is next.</returns>
    public bool Array()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.StartArray || Refuse("an array was expected"));
    }

    /// <summary>Reads the end of the array being read.</summary>
    /// <returns>False when something else is next.</returns>
    public bool EndArray()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.EndArray || Refuse("the end of an array was expected"));
    }

    /// <summary>Reads the next element of an array of objects: the start of an object, or the end of the array.</summary>
    /// <param name="ended">True when the array ended.</param>
    /// <returns>False when neither is next.</returns>
    public bool ObjectOrEnd(out bool ended)
    {
        ended = false;
        if (!Next())
            return false;

        if (m_reader.TokenType == JsonTokenType.EndArray)
        {
            ended = true;
            return true;
        }

        return m_reader.TokenType == JsonTokenType.StartObject || Refuse("an object was expected");
    }

    /// <summary>Reads the next element of an array of numbers: a natural number, or the end of the array.</summary>
    /// <param name="value">The number.</param>
    /// <param name="ended">True when the array ended.</param>
    /// <returns>False when neither is next.</returns>
    public bool NaturalOrEnd(out ulong value, out bool ended)
    {
        value = 0;
        ended = false;
        if (!Next())
            return false;

        if (m_reader.TokenType == JsonTokenType.EndArray)
        {
            ended = true;
            return true;
        }

        return IsNatural(out value);
    }

    /// <summary>Holds that the line ends with the object just read.</summary>
    /// <returns>False when anything follows it.</returns>
    public bool Finish()
    {
        return !m_reader.Read() || Refuse("something follows the line's object");
    }

    #endregion

    #region Values

    /// <summary>Reads a natural number that fits 64 bits.</summary>
    /// <param name="value">The number.</param>
    /// <returns>False when something else is next.</returns>
    public bool Natural(out ulong value)
    {
        value = 0;
        return Next() && IsNatural(out value);
    }

    /// <summary>Reads <c>true</c> or <c>false</c>.</summary>
    /// <param name="value">The value.</param>
    /// <returns>False when something else is next.</returns>
    public bool Flag(out bool value)
    {
        value = false;
        if (!Next())
            return false;

        value = m_reader.TokenType == JsonTokenType.True;
        return value || m_reader.TokenType == JsonTokenType.False || Refuse("true or false was expected");
    }

    /// <summary>Reads a string. Its bytes are <see cref="Value"/>, and <see cref="IsEscaped"/> says whether they hold escapes.</summary>
    /// <returns>False when something else is next.</returns>
    public bool String()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.String || Refuse("a string was expected"));
    }

    /// <summary>Reads one of the format's words: a string written plainly, without an escape. Its bytes are <see cref="Value"/>.</summary>
    /// <returns>False when something else is next.</returns>
    public bool Word()
    {
        return Next() && (m_reader.TokenType == JsonTokenType.String && !m_reader.ValueIsEscaped || Refuse("a word of the format was expected, written without an escape"));
    }

    /// <summary>Reads either one of the format's words or the start of an object.</summary>
    /// <param name="isObject">True when an object starts.</param>
    /// <returns>False when neither is next.</returns>
    public bool WordOrObject(out bool isObject)
    {
        isObject = false;
        if (!Next())
            return false;

        isObject = m_reader.TokenType == JsonTokenType.StartObject;
        return isObject || m_reader.TokenType == JsonTokenType.String && !m_reader.ValueIsEscaped || Refuse("a word of the format or an object was expected");
    }

    /// <summary>
    /// Reads an object whatever it holds, and says where in the line it stands.
    /// </summary>
    /// <param name="start">The offset of its first byte in the line.</param>
    /// <param name="length">Its bytes.</param>
    /// <returns>False when no object is next.</returns>
    public bool AnyObject(out int start, out int length)
    {
        start = 0;
        length = 0;
        if (!Object())
            return false;

        start = (int)m_reader.TokenStartIndex;
        m_reader.Skip();
        length = (int)m_reader.BytesConsumed - start;
        return true;
    }

    /// <summary>
    /// Reports a broken rule of the line's shape.
    /// </summary>
    /// <param name="reason">What is wrong.</param>
    /// <returns>Always false.</returns>
    public bool Refuse(string reason)
    {
        return m_refusal.Set(ProofExportCodes.JSON_INVALID, reason);
    }

    #endregion

    #region Tools

    private bool Next()
    {
        return m_reader.Read() || Refuse("the line ends before its object does");
    }

    private bool IsNatural(out ulong value)
    {
        value = 0;
        return m_reader.TokenType == JsonTokenType.Number && m_reader.TryGetUInt64(out value) || Refuse("a natural number below 2^64 was expected");
    }

    #endregion

    #region Properties

    /// <summary>The bytes of the key, the string or the word just read: between its quotes, as the line writes them.</summary>
    public ReadOnlySpan<byte> Value => m_reader.ValueSpan;

    /// <summary>Whether the string just read is written with escapes.</summary>
    public bool IsEscaped => m_reader.ValueIsEscaped;

    #endregion
}
