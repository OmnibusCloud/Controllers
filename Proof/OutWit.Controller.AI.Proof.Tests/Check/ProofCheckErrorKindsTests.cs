using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Tests.Check;

/// <summary>
/// The class of a first error, by the opening words of Lean's message: the openings the golden
/// set's errors have on the pinned profile, each in its class, and what no rule names in the class
/// <c>other</c>.
/// </summary>
[TestFixture]
public sealed class ProofCheckErrorKindsTests
{
    #region Tests

    [TestCase("unknown identifier 'Real.logb'", "UnknownIdentifier")]
    [TestCase("Unknown constant `Nat.foo`", "UnknownIdentifier")]
    [TestCase("Function expected at\n  wit_x\nbut this term has type\n  ?m.1\n\nHint: The identifier `wit_x` is unknown, and Lean's", "UnknownIdentifier")]
    [TestCase("type mismatch\n  h\nhas type", "TypeMismatch")]
    [TestCase("Application type mismatch: In the application", "TypeMismatch")]
    [TestCase("unsolved goals\nx : Nat", "UnsolvedGoals")]
    [TestCase("No goals to be solved", "TacticFailed")]
    [TestCase("Goal was closed before the tactic could be applied", "TacticFailed")]
    [TestCase("Tactic `rewrite` failed: Did not find an occurrence of the pattern", "TacticFailed")]
    [TestCase("tactic 'decide' failed for proposition", "TacticFailed")]
    [TestCase("linarith failed to find a contradiction", "TacticFailed")]
    [TestCase("`field_simp` made no progress on the goal", "TacticFailed")]
    [TestCase("`simp` made no progress", "TacticFailed")]
    [TestCase("omega could not prove the goal:", "TacticFailed")]
    [TestCase("unexpected token 'at'; expected command", "Syntax")]
    [TestCase("  unexpected identifier; expected term", "Syntax")]
    public void AnOpeningOfTheTableIsInItsClassTest(string message, string kind)
    {
        Assert.That(ProofCheckErrorKinds.Of(message), Is.EqualTo(Enum.Parse<ProofCheckErrorKind>(kind)));
    }

    [TestCase("(deterministic) timeout at `whnf`, maximum number of heartbeats (200000) has been reached")]
    [TestCase("failed to synthesize instance of type class")]
    [TestCase("Invalid field `toSet`: The environment does not contain")]
    [TestCase("maximum recursion depth has been reached")]
    [TestCase("the word unknown identifier later in the text")]
    [TestCase("x `simp` made no progress")]
    [TestCase("The identifier `x` was found")]
    [TestCase("")]
    public void AnythingElseIsOtherTest(string message)
    {
        Assert.That(ProofCheckErrorKinds.Of(message), Is.EqualTo(ProofCheckErrorKind.Other));
    }

    #endregion
}
