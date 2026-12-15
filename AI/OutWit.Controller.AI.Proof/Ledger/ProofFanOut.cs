using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// One of the nine sends of a <c>check</c> run: its word in the script, its round in the documents, how many
/// answers a package is asked for, what its packages and their answers hold, and its name for a person. The
/// run goes through them in the order of <see cref="ALL"/>, each once; one that has nothing to send is taken
/// in all the same, empty.
/// </summary>
internal sealed class ProofFanOut
{
    #region Constants

    /// <summary>Every taken item, once.</summary>
    public static readonly ProofFanOut ITEMS = new(0, "items", ProofRunWords.MAIN, 1, ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.CHECK, "checking the items");

    /// <summary>The items without an answer, to two machines.</summary>
    public static readonly ProofFanOut REPAIRS = new(1, "repairs", ProofRunWords.REPAIR, 2, ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.CHECK,
        "checking again what came back without an answer");

    /// <summary>The samples of settled answers that rest on one machine, and the acceptances whose export another item shares, to two machines.</summary>
    public static readonly ProofFanOut RECHECKS = new(2, "rechecks", ProofRunWords.MAIN, 2, ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.RECHECK,
        "checking a sample of the items again");

    /// <summary>The items whose copies differ or are short, to three machines.</summary>
    public static readonly ProofFanOut DISPUTES = new(3, "disputes", ProofRunWords.DISPUTE, 3, ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.RECHECK,
        "asking three more machines about the items whose answers differ or whose machine was found lying");

    /// <summary>The challenges of the accepted items, exported by two machines.</summary>
    public static readonly ProofFanOut CHALLENGES = new(4, "challenges", ProofRunWords.MAIN, 2, ProofPackageKind.Challenges, ProofPackageKind.ChallengeRows,
        ProofResultWords.CHALLENGE_EXPORT, "exporting the challenges of the accepted items");

    /// <summary>
    /// The challenges whose copies differ or are short, exported by three machines. Three and not one: a fan-out is dealt
    /// to machines of its own choosing, which may be those of the one before, so a single further copy could be the second
    /// of a machine that gave one already. Three copies of one fan-out are three machines.
    /// </summary>
    public static readonly ProofFanOut RECHALLENGES = new(5, "rechallenges", ProofRunWords.DISPUTE, 3, ProofPackageKind.Challenges, ProofPackageKind.ChallengeRows,
        ProofResultWords.CHALLENGE_EXPORT, "asking three more machines about the challenges whose exports differ or are too few");

    /// <summary>The confirmations of the accepted items, by two machines.</summary>
    public static readonly ProofFanOut CONFIRMATIONS = new(6, "confirmations", ProofRunWords.MAIN, 2, ProofPackageKind.Confirmations, ProofPackageKind.ConfirmationRows,
        ProofResultWords.CONFIRM, "confirming the accepted items");

    /// <summary>The confirmations whose copies differ or are short, by three machines.</summary>
    public static readonly ProofFanOut RECONFIRMATIONS = new(7, "reconfirmations", ProofRunWords.DISPUTE, 3, ProofPackageKind.Confirmations, ProofPackageKind.ConfirmationRows,
        ProofResultWords.CONFIRM, "asking three more machines about the confirmations that differ");

    /// <summary>
    /// The accepted items whose export two machines refused at the pre-check of its confirmation, to three machines: an
    /// export no honest checker returns, so the item is checked anew and their answer settles it. In a run without such
    /// a refusal it sends nothing.
    /// </summary>
    public static readonly ProofFanOut REVIEWS = new(8, "reviews", ProofRunWords.DISPUTE, 3, ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.RECHECK,
        "asking three more machines about the accepted items whose export the confirmations refused at the pre-check");

    /// <summary>The sends of a run, in their order.</summary>
    public static readonly IReadOnlyList<ProofFanOut> ALL = [ITEMS, REPAIRS, RECHECKS, DISPUTES, CHALLENGES, RECHALLENGES, CONFIRMATIONS, RECONFIRMATIONS, REVIEWS];

    #endregion

    #region Constructors

    private ProofFanOut(int place, string word, string round, int copies, ProofPackageKind entries, ProofPackageKind rows, string verification, string stage)
    {
        Place = place;
        Word = word;
        Round = round;
        Copies = copies;
        Entries = entries;
        Rows = rows;
        Verification = verification;
        Stage = stage;
    }

    #endregion

    #region Functions

    /// <summary>The send a word names.</summary>
    /// <param name="word">The word.</param>
    /// <returns>The send; null for another word.</returns>
    public static ProofFanOut? Of(string? word)
    {
        return ALL.FirstOrDefault(fanOut => string.Equals(fanOut.Word, word, StringComparison.Ordinal));
    }

    #endregion

    #region Properties

    /// <summary>Its place among the sends of a run, from 0.</summary>
    public int Place { get; }

    /// <summary>Its word in the script and in the run's ledger.</summary>
    public string Word { get; }

    /// <summary>Its round in the documents: <c>main</c>, <c>repair</c> or <c>dispute</c>.</summary>
    public string Round { get; }

    /// <summary>The answers a package is asked for.</summary>
    public int Copies { get; }

    /// <summary>What its packages hold.</summary>
    public ProofPackageKind Entries { get; }

    /// <summary>What an answer to one holds.</summary>
    public ProofPackageKind Rows { get; }

    /// <summary>What is asked of a node.</summary>
    public string Verification { get; }

    /// <summary>What one of its entries is called.</summary>
    public string Noun => Entries switch
    {
        ProofPackageKind.Challenges => "challenge",
        ProofPackageKind.Confirmations => "confirmation",
        _ => "item"
    };

    /// <summary>What it does, for the person who started the run.</summary>
    public string Stage { get; }

    /// <summary>
    /// Whether answers more than were asked for are kept. Which of them is the answer cannot be told. While
    /// three more machines can still be asked they are kept, and those machines are asked; in the last round of
    /// the items, of the challenges and of the confirmations, and in the reviews, none of them counts.
    /// </summary>
    public bool KeepsSurplus => this != DISPUTES && this != RECHALLENGES && this != RECONFIRMATIONS && this != REVIEWS;

    #endregion
}
