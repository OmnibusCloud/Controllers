using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// One fan-out as the host took it in (<see cref="VisionIntake"/>): the chunks it sent, by their index in the
/// plan; the answers it took for each; every result it could put to a chunk, as the ledger lists them; how many
/// results came back for each chunk, taken or not; the chunks that came back with more answers than copies were
/// asked; the words of every result it refused and of every node's fault; and how many results came back bound.
/// </summary>
internal sealed class VisionRound
{
    #region Functions

    /// <summary>The answers taken for a chunk, in the order they were read.</summary>
    /// <param name="chunk">The chunk's index in the plan.</param>
    /// <returns>The answers; none when it has none.</returns>
    public IReadOnlyList<VisionCopy> Of(int chunk)
    {
        return Copies.TryGetValue(chunk, out var copies) ? copies : [];
    }

    /// <summary>The results put to a chunk, in the order they were read.</summary>
    /// <param name="chunk">The chunk's index in the plan.</param>
    /// <returns>Their ledger entries; none when nothing was put to it.</returns>
    public IReadOnlyList<VisionLedgerAnswerData> AnswersOf(int chunk)
    {
        return Answers.TryGetValue(chunk, out var answers) ? answers : [];
    }

    /// <summary>How many results came back for a chunk: taken, refused or a node's fault.</summary>
    /// <param name="chunk">The chunk's index in the plan.</param>
    /// <returns>The number.</returns>
    public int ReturnedFor(int chunk)
    {
        return Returned.GetValueOrDefault(chunk);
    }

    /// <summary>Why a chunk has no answer of this round: a node's fault, a refusal, or nothing at all.</summary>
    /// <param name="chunk">The chunk's index in the plan.</param>
    /// <returns>One of <see cref="VisionRunWords.REPAIR_REASONS"/> but <see cref="VisionRunWords.COPIES_SHORT"/>.</returns>
    public string Fate(int chunk)
    {
        var answers = AnswersOf(chunk);
        if (answers.Any(answer => answer.Fault.Length > 0))
            return VisionRunWords.NODE_FAULT;

        return answers.Any(answer => answer.Refusal.Length > 0) ? VisionRunWords.REFUSED : VisionRunWords.NO_ANSWER;
    }

    #endregion

    #region Properties

    /// <summary>The fan-out: one of <see cref="VisionRunWords.ROUNDS"/>.</summary>
    public required string Name { get; init; }

    /// <summary>How many copies of a chunk the fan-out asked for at most.</summary>
    public required int CopiesAsked { get; init; }

    /// <summary>The chunks it sent, by their index in the plan, in its order.</summary>
    public required IReadOnlyList<int> Issued { get; init; }

    /// <summary>The answers taken, by chunk.</summary>
    public Dictionary<int, List<VisionCopy>> Copies { get; } = new();

    /// <summary>Every result put to a chunk (taken, refused, a node's fault), by chunk, in the order they were read.</summary>
    public Dictionary<int, List<VisionLedgerAnswerData>> Answers { get; } = new();

    /// <summary>How many results came back for each chunk: the platform's word when it gave one, the result's own otherwise.</summary>
    public Dictionary<int, int> Returned { get; } = new();

    /// <summary>The chunks that came back with more answers than the fan-out asked for.</summary>
    public HashSet<int> Surplus { get; } = new();

    /// <summary>The word of every result refused, put to a chunk or not.</summary>
    public List<string> Rejected { get; } = [];

    /// <summary>The word of every node's fault.</summary>
    public List<string> Faults { get; } = [];

    /// <summary>The results the platform told the host of.</summary>
    public int BoundResults { get; set; }

    /// <summary>The results the platform told the host nothing of.</summary>
    public int UnboundResults { get; set; }

    /// <summary>The chunks it sent that have no answer taken.</summary>
    public IEnumerable<int> Unanswered => Issued.Where(chunk => Of(chunk).Count == 0);

    #endregion
}
