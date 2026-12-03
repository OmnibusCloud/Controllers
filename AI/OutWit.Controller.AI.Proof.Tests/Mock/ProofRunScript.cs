using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What the machines of a <see cref="ProofRunDrive"/> answer to each item of a set, as one line an item: the answer of
/// the first fan-out, and behind a semicolon each later fan-out with the answers of its machines, in the words of
/// <see cref="ProofRunRecords"/>: <c>r; rechecks r i; disputes r r r</c>. Where a line says nothing of a fan-out, its
/// machines repeat the first answer, and the challenge and its confirmation are an honest pool's. The items have a
/// challenge each, <c>t0</c>, <c>t1</c> and so on.
/// </summary>
internal sealed class ProofRunScript
{
    #region Fields

    private readonly List<Dictionary<string, string[]>> m_lines;

    #endregion

    #region Constructors

    /// <summary>Makes a script.</summary>
    /// <param name="lines">The lines, an item each.</param>
    public ProofRunScript(IEnumerable<string> lines)
    {
        m_lines = [.. lines.Select(line => $"items {line}".Split(';', StringSplitOptions.TrimEntries).Select(part => part.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToDictionary(part => part[0], part => part[1..]))];
    }

    #endregion

    #region Functions

    /// <summary>Gives a run's machines their answers.</summary>
    /// <param name="run">The run.</param>
    public void Play(ProofRunDrive run)
    {
        run.Item = (fanOut, index, copy) => Word(index, fanOut, copy) ?? m_lines[index][ProofFanOut.ITEMS.Word][0];
        run.Challenge = (entry, copy) => Word(Index(entry.Challenge.Split(' ')[1]), ProofFanOut.CHALLENGES, copy);
        run.Confirm = (fanOut, entry, copy) => Word(Index(entry.Theorem), fanOut, copy);
    }

    #endregion

    #region Tools

    private string? Word(int index, ProofFanOut fanOut, int copy)
    {
        return m_lines[index].TryGetValue(fanOut.Word, out var words) ? words[copy % words.Length] : null;
    }

    private static int Index(string theorem)
    {
        return int.Parse(theorem.AsSpan(1));
    }

    #endregion

    #region Properties

    /// <summary>The items.</summary>
    public int Items => m_lines.Count;

    #endregion
}
