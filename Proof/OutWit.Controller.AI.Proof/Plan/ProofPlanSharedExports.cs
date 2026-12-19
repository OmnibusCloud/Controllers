using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The accepted items whose export another item's settled answer has as well, which are checked again whatever the
/// samples take. A machine can return for a false proof the export of another attempt at the same challenge; the
/// export proves the challenge, so its confirmation holds, and only two machines that elaborate the item anew can tell.
/// Where every item of one export has the same challenge key and the same solution, byte for byte, nothing is checked:
/// one text under one challenge makes one export. The same solution under another key (other <c>open</c> names, or
/// another challenge text of the same statement) can fail where the other succeeds, so it is no such text.
/// <para>
/// The exports are held as 32 bytes each, the first item of every export by itself and the items of a shared one
/// together; the texts are read from the set only for the items of a shared export, and only when one of them rests
/// on one machine's word.
/// </para>
/// </summary>
internal sealed class ProofPlanSharedExports
{
    #region Fields

    private readonly Dictionary<ProofKeyBytes, (int Index, bool Eligible)> m_first = [];

    private readonly Dictionary<ProofKeyBytes, List<(int Index, bool Eligible)>> m_shared = [];

    #endregion

    #region Functions

    /// <summary>Takes in an item whose settled answer has an export.</summary>
    /// <param name="index">The item's place in the set.</param>
    /// <param name="digest">The export's digest.</param>
    /// <param name="eligible">Whether the item stands on one machine's word: it is one that can be checked again.</param>
    public void Add(int index, string digest, bool eligible)
    {
        var key = ProofKeyBytes.Of(digest);
        if (m_shared.TryGetValue(key, out var items))
            items.Add((index, eligible));
        else if (m_first.Remove(key, out var first))
            m_shared.Add(key, [first, (index, eligible)]);
        else
            m_first.Add(key, (index, eligible));
    }

    /// <summary>
    /// The items that are checked again: those on one machine's word of every shared export whose items are not one
    /// solution under one challenge key.
    /// </summary>
    /// <param name="set">The set's file.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <returns>Their indices, in order.</returns>
    /// <exception cref="IOException">The set could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public IReadOnlyList<int> Choose(string set, CancellationToken cancellation)
    {
        var members = new Dictionary<int, ProofKeyBytes>();
        foreach (var (digest, items) in m_shared.Where(shared => shared.Value.Exists(item => item.Eligible)))
        {
            foreach (var item in items)
                members[item.Index] = digest;
        }

        if (members.Count == 0)
            return [];

        // Whether the items of an export are more than one text: the digest of the first one's challenge key and solution,
        // and whether another differs. The key is 64 digits, so the two read as one text only one way.
        var texts = new Dictionary<ProofKeyBytes, (ProofKeyBytes Text, bool Differ)>();
        ProofPlanSetScan.Read(set, cancellation, row =>
        {
            if (!members.TryGetValue(row.Index, out var digest))
                return;

            var text = ProofKeyBytes.Of(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.Key + row.Item!.Solution))));
            texts[digest] = texts.TryGetValue(digest, out var seen) ? (seen.Text, seen.Differ || seen.Text != text) : (text, false);
        });

        return [.. m_shared.Where(shared => texts.GetValueOrDefault(shared.Key).Differ).SelectMany(shared => shared.Value).Where(item => item.Eligible).Select(item => item.Index).Order()];
    }

    #endregion
}
