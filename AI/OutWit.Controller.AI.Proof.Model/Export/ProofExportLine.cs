using System.Text.Json;
using System.Text.Unicode;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Reads one line of an export after the meta line: one JSON object that holds one entry (a
/// name, a level or an expression, with the key of its index) or one declaration (without an
/// index), its keys in the exporter's order, which is the order of their bytes. The line's
/// kind is read by <see cref="ProofExportTerms"/> or <see cref="ProofExportDeclarations"/>; the
/// index is bound here, after the whole line was read.
/// <para>
/// A line that is no UTF-8, holds a blank outside its strings (<see cref="ProofExportBlanks"/>),
/// or is no JSON, is refused here: the runtime's JSON reader throws on a text that is no JSON,
/// and this is the one place that catches it.
/// </para>
/// <para>
/// One kind the exporter can write is refused as a kind: the metadata node (<c>mdata</c>). The
/// exporter strips the metadata of an expression unless it is run with the option that writes
/// it, and an export is made without that option, so a line of that kind is not the canonical
/// form, whatever it holds.
/// </para>
/// </summary>
internal sealed class ProofExportLine
{
    #region Constants

    private const int NONE = 0;
    private const int NAME = 1;
    private const int LEVEL = 2;
    private const int EXPRESSION = 3;
    private const int DECLARATION = 4;

    /// <summary>What is wrong with a line that is a metadata node, and what to do about it.</summary>
    private const string METADATA = "a metadata node (mdata): an export is made without the exporter's option that writes metadata nodes";

    #endregion

    #region Fields

    private readonly ProofExportRefusal m_refusal;
    private readonly ProofExportBook m_book;
    private readonly ProofExportTerms m_terms;
    private readonly ProofExportDeclarations m_declarations;
    private readonly int m_maxJsonDepth;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the reader of an export's lines.
    /// </summary>
    /// <param name="refusal">Where a broken rule is reported.</param>
    /// <param name="book">What the export has bound.</param>
    /// <param name="terms">The reader of entries.</param>
    /// <param name="declarations">The reader of declarations.</param>
    /// <param name="maxJsonDepth">The deepest nesting of objects and arrays in a line.</param>
    public ProofExportLine(ProofExportRefusal refusal, ProofExportBook book, ProofExportTerms terms, ProofExportDeclarations declarations, int maxJsonDepth)
    {
        m_refusal = refusal;
        m_book = book;
        m_terms = terms;
        m_declarations = declarations;
        m_maxJsonDepth = maxJsonDepth;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a line and binds what it holds.
    /// </summary>
    /// <param name="line">The line, without its line break.</param>
    /// <returns>False when the line breaks a rule; the refusal says which.</returns>
    public bool Read(ReadOnlySpan<byte> line)
    {
        m_book.BeginLine();
        if (!Utf8.IsValid(line))
            return m_refusal.Set(ProofExportCodes.JSON_INVALID, "the line is not UTF-8");

        if (ProofExportBlanks.Outside(line))
            return m_refusal.Set(ProofExportCodes.JSON_INVALID, ProofExportBlanks.REASON);

        try
        {
            var cursor = new ProofExportCursor(line, m_maxJsonDepth, m_refusal);
            return Entry(ref cursor);
        }
        catch (JsonException)
        {
            return m_refusal.Set(ProofExportCodes.JSON_INVALID, $"the line is not one JSON value, or nests deeper than {m_maxJsonDepth}");
        }
    }

    private bool Entry(ref ProofExportCursor cursor)
    {
        if (!cursor.Object())
            return false;

        var indexed = NONE;
        var kind = NONE;
        ulong index = 0;
        ReadOnlySpan<byte> previous = default;
        var first = true;

        while (true)
        {
            if (!cursor.AnyKey(out var ended))
                return false;

            if (ended)
                break;

            var key = cursor.Value;
            if (!first && key.SequenceCompareTo(previous) <= 0)
                return cursor.Refuse("a key twice in one object, or keys out of the exporter's order");

            previous = key;
            first = false;

            var family = IndexFamily(key);
            if (family != NONE)
            {
                if (indexed != NONE)
                    return cursor.Refuse("two index keys in one line");

                indexed = family;
                if (!cursor.Natural(out index))
                    return false;

                continue;
            }

            if (kind != NONE)
                return cursor.Refuse("a second kind in one line, or a key the format does not name");

            if (!Kind(ref cursor, key, out kind))
                return false;
        }

        if (!cursor.Finish())
            return false;

        if (kind == NONE)
            return cursor.Refuse("a line without a kind");

        if (kind == DECLARATION ? indexed != NONE : indexed != kind)
            return cursor.Refuse("the line's index key does not fit its kind");

        return kind switch
        {
            NAME => m_book.BindName(index),
            LEVEL => m_book.BindLevel(index),
            EXPRESSION => m_book.BindExpression(index),
            _ => true
        };
    }

    private static int IndexFamily(ReadOnlySpan<byte> key)
    {
        if (key.Length != 2 || key[0] != (byte)'i')
            return NONE;

        return key[1] switch
        {
            (byte)'n' => NAME,
            (byte)'l' => LEVEL,
            (byte)'e' => EXPRESSION,
            _ => NONE
        };
    }

    /// <summary>Reads what stands under the key of the line's kind, and says which kind of line it is.</summary>
    private bool Kind(ref ProofExportCursor cursor, ReadOnlySpan<byte> key, out int kind)
    {
        kind = EXPRESSION;
        switch (key.Length > 0 ? key[0] : (byte)0)
        {
            case (byte)'a':
                if (key.SequenceEqual("app"u8))
                    return m_terms.App(ref cursor);

                kind = DECLARATION;
                if (key.SequenceEqual("axiom"u8))
                    return m_declarations.Axiom(ref cursor);

                break;

            case (byte)'b':
                if (key.SequenceEqual("bvar"u8))
                    return m_terms.Bvar(ref cursor);

                break;

            case (byte)'c':
                if (key.SequenceEqual("const"u8))
                    return m_terms.Const(ref cursor);

                break;

            case (byte)'d':
                kind = DECLARATION;
                if (key.SequenceEqual("def"u8))
                    return m_declarations.Definition(ref cursor);

                break;

            case (byte)'f':
                if (key.SequenceEqual("forallE"u8))
                    return m_terms.Binder(ref cursor, ProofExportKeys.FORALL);

                break;

            case (byte)'i':
                kind = LEVEL;
                if (key.SequenceEqual("imax"u8))
                    return m_terms.LevelPair(ref cursor, ProofExportKeys.LEVEL_IMAX);

                kind = DECLARATION;
                if (key.SequenceEqual("inductive"u8))
                    return m_declarations.Inductive(ref cursor);

                break;

            case (byte)'l':
                if (key.SequenceEqual("lam"u8))
                    return m_terms.Binder(ref cursor, ProofExportKeys.LAM);

                if (key.SequenceEqual("letE"u8))
                    return m_terms.Let(ref cursor);

                break;

            case (byte)'m':
                if (key.SequenceEqual("mdata"u8))
                    return cursor.Refuse(METADATA);

                kind = LEVEL;
                if (key.SequenceEqual("max"u8))
                    return m_terms.LevelPair(ref cursor, ProofExportKeys.LEVEL_MAX);

                break;

            case (byte)'n':
                if (key.SequenceEqual("natVal"u8))
                    return m_terms.NatVal(ref cursor);

                kind = NAME;
                if (key.SequenceEqual("num"u8))
                    return m_terms.NameNumber(ref cursor);

                break;

            case (byte)'o':
                kind = DECLARATION;
                if (key.SequenceEqual("opaque"u8))
                    return m_declarations.Opaque(ref cursor);

                break;

            case (byte)'p':
                if (key.SequenceEqual("proj"u8))
                    return m_terms.Proj(ref cursor);

                kind = LEVEL;
                if (key.SequenceEqual("param"u8))
                    return m_terms.LevelParam(ref cursor);

                break;

            case (byte)'q':
                kind = DECLARATION;
                if (key.SequenceEqual("quot"u8))
                    return m_declarations.Quotient(ref cursor);

                break;

            case (byte)'s':
                if (key.SequenceEqual("sort"u8))
                    return m_terms.Sort(ref cursor);

                if (key.SequenceEqual("strVal"u8))
                    return m_terms.StrVal(ref cursor);

                kind = NAME;
                if (key.SequenceEqual("str"u8))
                    return m_terms.NameText(ref cursor);

                kind = LEVEL;
                if (key.SequenceEqual("succ"u8))
                    return m_terms.LevelSucc(ref cursor);

                break;

            case (byte)'t':
                kind = DECLARATION;
                if (key.SequenceEqual("thm"u8))
                    return m_declarations.Theorem(ref cursor);

                break;
        }

        return cursor.Refuse($"'{ProofExportText.Token(key)}' is no key of the format");
    }

    #endregion
}
