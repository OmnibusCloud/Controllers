using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Answers of the read-eval-print loop as it writes them, kept as files (<c>Pool/Fixtures</c>), for
/// the tests that read them without Lean: the answer to the import of the fixed item's header; the
/// answers to the pool's question in an environment the import filled and in the one a failed import
/// leaves, with the same nonce;
/// the answer to the fixed item of <see cref="ProofLeanFixtures"/> (accepted) and to the same
/// challenge with a proof that does not fit it (rejected), each run in the import's environment
/// with the nonce <see cref="ProofLeanFixtures.NONCE"/>; and the loop's own error for an
/// environment it does not have. A test on the build server runs the same commands through the
/// loop and holds its answers to these files, but for the heartbeats and nanoseconds, which no
/// two runs share.
/// </summary>
internal static class ProofPoolFixtures
{
    #region Constants

    /// <summary>The answer to the import.</summary>
    public const string IMPORT = "import.txt";

    /// <summary>The answer to the question (<see cref="ProofLeanProbe.Question"/>) of a process that imported the profile.</summary>
    public const string SHOWN = "shown.txt";

    /// <summary>The answer to the question of a process whose import failed.</summary>
    public const string NOT_SHOWN = "not-shown.txt";

    /// <summary>The answer to the fixed item.</summary>
    public const string ACCEPTED = "accepted.txt";

    /// <summary>The answer to the fixed challenge with <see cref="REJECTED_SOLUTION"/>.</summary>
    public const string REJECTED = "rejected.txt";

    /// <summary>The answer to a command in an environment the loop does not have.</summary>
    public const string REFUSED = "refused.txt";

    /// <summary>A proof of the fixed challenge's shape that proves another statement.</summary>
    public const string REJECTED_SOLUTION = "by\n  exact Nat.zero_add n";

    /// <summary>The environment the refused command names.</summary>
    public const int MISSING_ENV = 99;

    /// <summary>The line of the second line of the proof body in the item's text.</summary>
    public const int BODY_LAST_LINE = 12;

    #endregion

    #region Functions

    /// <summary>
    /// An answer, as the committed file holds it.
    /// </summary>
    /// <param name="name">The file's name.</param>
    /// <returns>Its text, with line feeds.</returns>
    public static string Answer(string name)
    {
        return File.ReadAllText(Path.Combine(Folder(), name)).ReplaceLineEndings("\n");
    }

    /// <summary>The folder of the committed answers, in the tests' output.</summary>
    /// <returns>The folder.</returns>
    public static string Folder()
    {
        return Path.Combine(TestContext.CurrentContext.TestDirectory, "Pool", "Fixtures");
    }

    /// <summary>The fixed challenge with <see cref="REJECTED_SOLUTION"/>, assembled as the fixed item is.</summary>
    /// <returns>The item.</returns>
    public static ProofLeanItem Rejected()
    {
        var accepted = ProofLeanFixtures.Item();
        var challenge = ProofLangSanitizer.Challenge(ProofLeanFixtures.CHALLENGE).Value!;
        var solution = ProofLangSanitizer.Solution(challenge, REJECTED_SOLUTION).Value!;
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem
        {
            Folder = accepted.Folder,
            Assembly = ProofLangAssembler.Assemble(header, solution, [ProofLangSanitizer.Open("Nat").Value!]),
            ImportLines = accepted.ImportLines
        };
    }

    #endregion
}
