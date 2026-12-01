using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The theorems an export must declare, as a tree of the parts of their names. A name of the
/// export is followed down the tree as it is bound, part by part, so that a theorem's name is
/// compared with the expected ones text by text and never by a hash: a name is found only when
/// it is the name.
/// <para>
/// An expected name is read as parts with a dot between them, each a text part: a name with a
/// number part, or with a dot inside a part, cannot be asked for.
/// </para>
/// </summary>
internal sealed class ProofExportTheorems
{
    #region Constants

    /// <summary>No place in the tree: the name is no start of an expected one.</summary>
    public const ushort NONE = 0;

    /// <summary>The root: the anonymous name, which every name starts from.</summary>
    public const ushort ROOT = 1;

    private const char SEPARATOR = '.';

    #endregion

    #region Fields

    private readonly IReadOnlyList<string> m_expected;

    private readonly List<byte[]> m_texts = [[], []];
    private readonly List<ushort> m_firstChild = [NONE, NONE];
    private readonly List<ushort> m_nextSibling = [NONE, NONE];
    private readonly List<bool> m_declared = [false, false];
    private readonly List<ushort> m_nodes = [];

    #endregion

    #region Constructors

    /// <summary>
    /// Builds the tree of the expected names.
    /// </summary>
    /// <param name="expected">The names; a list past the limits of <see cref="ProofExportExpectations.Theorems"/> makes the tree unusable, which <see cref="Usable"/> says.</param>
    public ProofExportTheorems(IReadOnlyList<string> expected)
    {
        m_expected = expected;
        Usable = expected.Count <= ProofExportLimits.THEOREMS;
        if (!Usable)
            return;

        foreach (var name in expected)
        {
            if (name == null || Encoding.UTF8.GetByteCount(name) > ProofExportLimits.THEOREM_NAME_BYTES)
            {
                Usable = false;
                return;
            }

            var node = ROOT;
            foreach (var part in name.Split(SEPARATOR))
            {
                var text = Encoding.UTF8.GetBytes(part);
                var child = Child(node, text);
                node = child == NONE ? Add(node, text) : child;
            }

            m_nodes.Add(node);
        }
    }

    #endregion

    #region Functions

    /// <summary>
    /// Follows a name one part down the tree.
    /// </summary>
    /// <param name="parent">The place of the name the part extends.</param>
    /// <param name="text">The part's text.</param>
    /// <returns>The place of the longer name, or <see cref="NONE"/>.</returns>
    public ushort Child(ushort parent, ReadOnlySpan<byte> text)
    {
        if (parent == NONE)
            return NONE;

        for (var child = m_firstChild[parent]; child != NONE; child = m_nextSibling[child])
        {
            if (text.SequenceEqual(m_texts[child]))
                return child;
        }

        return NONE;
    }

    /// <summary>
    /// Notes that the name at a place of the tree was declared as a theorem.
    /// </summary>
    /// <param name="node">The place; <see cref="NONE"/> is ignored.</param>
    public void Declared(ushort node)
    {
        if (node != NONE)
            m_declared[node] = true;
    }

    /// <summary>
    /// The first expected theorem the export has not declared as a theorem.
    /// </summary>
    /// <returns>Its place in the expected list, or -1 when every one was declared.</returns>
    public int FirstMissing()
    {
        for (var index = 0; index < m_nodes.Count; index++)
        {
            if (!m_declared[m_nodes[index]])
                return index;
        }

        return -1;
    }

    /// <summary>
    /// The name of an expected theorem.
    /// </summary>
    /// <param name="index">Its place in the expected list.</param>
    /// <returns>The name as the caller gave it.</returns>
    public string Name(int index)
    {
        return m_expected[index];
    }

    private ushort Add(ushort parent, byte[] text)
    {
        var node = (ushort)m_texts.Count;
        m_texts.Add(text);
        m_firstChild.Add(NONE);
        m_nextSibling.Add(m_firstChild[parent]);
        m_declared.Add(false);
        m_firstChild[parent] = node;
        return node;
    }

    #endregion

    #region Properties

    /// <summary>Whether the expected names are within their limits. An unusable tree finds nothing.</summary>
    public bool Usable { get; private set; }

    #endregion
}
