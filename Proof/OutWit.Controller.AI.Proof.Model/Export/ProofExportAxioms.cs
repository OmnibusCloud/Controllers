using System.Globalization;
using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The axioms an export uses, found in the one pass of the pre-check: an axiom is used when a
/// constant expression of the export refers to it, wherever the expression stands (the axiom's own
/// declaration refers to no constant of its name), as the comparator's <c>usedAxioms</c> has it.
/// Each name is kept as its prefix's index and its last part's text (twelve bytes a name and the
/// text, in blocks that are never copied), and two bits a name say whether an axiom is declared
/// under it and whether a constant expression refers to it; the names of the used axioms are written
/// out once the export is read.
/// </summary>
internal sealed class ProofExportAxioms
{
    #region Constants

    /// <summary>The most axioms listed: past them the rest are left out of the list.</summary>
    public const int MAX_LISTED = 1_024;

    /// <summary>The longest name listed, in characters: a longer one is cut there and marked.</summary>
    public const int MAX_NAME_CHARACTERS = ProofExportLimits.THEOREM_NAME_BYTES;

    /// <summary>What a cut name ends with.</summary>
    public const string CUT = "...";

    private const int NONE = -1;
    private const char SEPARATOR = '.';

    #endregion

    #region Fields

    private readonly ProofExportInts<int> m_prefixes = new();
    private readonly ProofExportInts<long> m_starts = new();
    private readonly ProofExportArena m_texts = new();
    private readonly ProofExportBits m_axioms = new();
    private readonly ProofExportBits m_referred = new();
    private ulong m_prefix;
    private long m_start;

    #endregion

    #region Constructors

    /// <summary>
    /// Opens the axioms of an export: the anonymous name every export starts with is bound, nothing else.
    /// </summary>
    public ProofExportAxioms()
    {
        m_prefixes.Add(NONE);
        m_starts.Add(0);
    }

    #endregion

    #region Names

    /// <summary>
    /// Reads the name of the line: its prefix and its last part, a text.
    /// </summary>
    /// <param name="prefix">The prefix's index, bound already.</param>
    /// <param name="text">The text, as the line holds it after its escapes are read.</param>
    public void Text(ulong prefix, ReadOnlySpan<byte> text)
    {
        m_prefix = prefix;
        m_start = m_texts.Append(text);
    }

    /// <summary>
    /// Reads the name of the line: its prefix and its last part, a number.
    /// </summary>
    /// <param name="prefix">The prefix's index, bound already.</param>
    /// <param name="number">The number.</param>
    public void Number(ulong prefix, ulong number)
    {
        Span<byte> digits = stackalloc byte[20];
        number.TryFormat(digits, out var written, provider: CultureInfo.InvariantCulture);
        m_prefix = prefix;
        m_start = m_texts.Append(digits[..written]);
    }

    /// <summary>Binds the name the line was read with as the next.</summary>
    public void Bind()
    {
        m_prefixes.Add((int)m_prefix);
        m_starts.Add(m_start);
    }

    #endregion

    #region Uses

    /// <summary>Notes an axiom declared under a bound name.</summary>
    /// <param name="name">The name's index.</param>
    public void Declare(ulong name)
    {
        m_axioms.Set((long)name);
    }

    /// <summary>Notes a constant expression that refers to a bound name.</summary>
    /// <param name="name">The name's index.</param>
    public void Refer(ulong name)
    {
        m_referred.Set((long)name);
    }

    /// <summary>
    /// The axioms used: those a constant expression refers to, by their names in ordinal order; at most
    /// <see cref="MAX_LISTED"/>, each cut to <see cref="MAX_NAME_CHARACTERS"/>.
    /// </summary>
    /// <returns>The names.</returns>
    public List<string> Used()
    {
        var used = new List<string>();
        for (var name = 1L; name < m_prefixes.Count; name++)
        {
            if (m_axioms.Get(name) && m_referred.Get(name))
                used.Add(Name(name));
        }

        used.Sort(StringComparer.Ordinal);
        return used.Count > MAX_LISTED ? used[..MAX_LISTED] : used;
    }

    #endregion

    #region Tools

    /// <summary>A bound name's text: its parts from the first, joined by dots. Iterative: a name is never walked by recursion.</summary>
    private string Name(long name)
    {
        var parts = new Stack<long>();
        for (var at = name; at > 0; at = m_prefixes[at])
            parts.Push(at);

        var text = new StringBuilder();
        foreach (var part in parts)
        {
            if (text.Length > MAX_NAME_CHARACTERS)
                break;

            if (text.Length > 0)
                text.Append(SEPARATOR);

            text.Append(Encoding.UTF8.GetString(m_texts.Read(m_starts[part], Length(part))));
        }

        return text.Length > MAX_NAME_CHARACTERS ? text.ToString(0, MAX_NAME_CHARACTERS - CUT.Length) + CUT : text.ToString();
    }

    /// <summary>The length of a bound name's last part: up to where the next name's starts.</summary>
    private int Length(long name)
    {
        var end = name + 1 < m_starts.Count ? m_starts[name + 1] : m_texts.Count;
        return (int)Math.Min(end - m_starts[name], ProofExportLimits.LINE_BYTES);
    }

    #endregion

    #region Properties

    /// <summary>The names bound, the anonymous name counted.</summary>
    public long Names => m_prefixes.Count;

    /// <summary>The bytes of the names' parts kept.</summary>
    public long TextBytes => m_texts.Count;

    #endregion
}
