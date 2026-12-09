using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// One step of a <c>replay</c> that machines work on, in the order <c>ProofReplay</c> takes them: the revision's profile,
/// the challenge's export, the compiled form's export, the fast stage's module replays, and the full stage's two
/// verifications in one fan-out. Each step is sent at most twice: once to two machines a package, and once more, to
/// three, for the packages whose answers were short or differed (the repair and the dispute rounds, in one fan-out). A
/// step the job does not need sends nothing; its fan-outs are empty.
/// </summary>
internal sealed class ProofReplayStep
{
    #region Constants

    /// <summary>The copies of a package in the first round.</summary>
    public const int FIRST_COPIES = 2;

    /// <summary>The copies of a package sent again.</summary>
    public const int AGAIN_COPIES = 3;

    /// <summary>What a script's word of a round adds for the round sent again.</summary>
    public const string AGAIN = " again";

    /// <summary>The revision's profile, made by <c>Proof.MakeProfile</c> when the revision is not the <c>check</c> profile's.</summary>
    public static readonly ProofReplayStep PROFILE = new(0, "profile", [ProofResultWords.PROFILE], "making the revision's profile");

    /// <summary>The challenge's export, by <c>Proof.ChallengeExport</c> on the revision's profile.</summary>
    public static readonly ProofReplayStep CHALLENGE = new(1, "challenge", [ProofResultWords.CHALLENGE_EXPORT], "exporting the challenge");

    /// <summary>The compiled form's export and its statement check, by <c>Proof.ExportCompiled</c>.</summary>
    public static readonly ProofReplayStep EXPORT = new(2, "export", [ProofResultWords.EXPORT_COMPILED], "exporting the compiled files");

    /// <summary>The fast stage: the modules replayed in batches by <c>Proof.ReplayModules</c>.</summary>
    public static readonly ProofReplayStep MODULES = new(3, "modules", [ProofResultWords.FAST], "replaying the modules");

    /// <summary>The full stage: <c>Proof.Compare</c> and <c>Proof.Kernel</c>, one fan-out.</summary>
    public static readonly ProofReplayStep FULL = new(4, "full", [ProofResultWords.COMPARE, ProofResultWords.KERNEL], "replaying the closure with two kernels");

    /// <summary>The steps, in their order.</summary>
    public static readonly IReadOnlyList<ProofReplayStep> ALL = [PROFILE, CHALLENGE, EXPORT, MODULES, FULL];

    /// <summary>Every round's word, in the order of a run: each step, then the same sent again.</summary>
    public static readonly IReadOnlyList<string> ROUNDS = [.. ALL.SelectMany(step => new[] { step.Word, step.Word + AGAIN })];

    #endregion

    #region Constructors

    private ProofReplayStep(int place, string word, IReadOnlyList<string> verifications, string stage)
    {
        Place = place;
        Word = word;
        Verifications = verifications;
        Stage = stage;
    }

    #endregion

    #region Functions

    /// <summary>The step and the round a script's word names.</summary>
    /// <param name="word">The word: a step's, or a step's followed by <see cref="AGAIN"/>.</param>
    /// <returns>The step and whether it is the round sent again; null for another word.</returns>
    public static (ProofReplayStep Step, bool Again)? Of(string? word)
    {
        foreach (var step in ALL)
        {
            if (string.Equals(word, step.Word, StringComparison.Ordinal))
                return (step, false);

            if (string.Equals(word, step.Word + AGAIN, StringComparison.Ordinal))
                return (step, true);
        }

        return null;
    }

    /// <summary>A round's place among the rounds of a run.</summary>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <returns>The place, from 0.</returns>
    public int Round(bool again)
    {
        return 2 * Place + (again ? 1 : 0);
    }

    #endregion

    #region Properties

    /// <summary>Its place among the steps, from 0.</summary>
    public int Place { get; }

    /// <summary>Its word in the script.</summary>
    public string Word { get; }

    /// <summary>The verifications its packages ask for.</summary>
    public IReadOnlyList<string> Verifications { get; }

    /// <summary>What it does, for the person who started the run.</summary>
    public string Stage { get; }

    #endregion
}
