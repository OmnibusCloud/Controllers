using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The benchmark's fixed set: one package of eight items, small proofs of the kinds a set is made of. Half of them are
/// accepted, and two are rejected, one has a hole and one proves another statement, so that a machine that accepts
/// everything does not score. Half, because a run checks its acceptances and its other answers again in samples of one
/// size, and because it is the acceptances that cost: each is run once more and exported, which on a small machine is most
/// of a package's time, and none of the others is. The items themselves take a fraction of a second to a few seconds.
/// <para>
/// Their challenges are the fixed set of the challenges' exports, the first ones of them where a machine is measured with
/// fewer, so the first four differ in what they rest on: the reals and finite sums, two of each.
/// </para>
/// </summary>
internal static class ProofBenchmarkItems
{
    #region Constants

    /// <summary>The items.</summary>
    public static readonly IReadOnlyList<ProofBenchmarkItem> ALL =
    [
        Item("nlinarith", "(a b c : Real) : a * b + b * c + c * a <= a ^ 2 + b ^ 2 + c ^ 2", "by nlinarith [sq_nonneg (a - b), sq_nonneg (b - c), sq_nonneg (c - a)]", ProofCheckVerdict.Accepted),
        Item("wrong-sum", "(n : Nat) : Finset.sum (Finset.range n) (fun i => i) = n ^ 2", INDUCTION, ProofCheckVerdict.Rejected),
        Item("sum", "(n : Nat) : Finset.sum (Finset.range (n + 1)) (fun i => 2 * i + 1) = (n + 1) ^ 2", INDUCTION, ProofCheckVerdict.Accepted),
        Item("hole", "(x y : Real) (h : x + y = 7) (g : x - y = 3) : 2 * x + 3 * y = 16", "by\n  have k : x = 5 := by linarith\n  sorry", ProofCheckVerdict.Incomplete),
        Item("omega", "(a b c : Nat) (h : a = b + 1) (g : b = 2 * c) : 3 * a = 6 * c + 3", "by omega", ProofCheckVerdict.Accepted),
        Item("false-inequality", "(x : Real) (h : 0 < x) : x < x ^ 2", "by nlinarith [sq_nonneg x]", ProofCheckVerdict.Rejected),
        Item("positivity", "(x y : Real) : 0 < x ^ 2 + y ^ 4 + 1", "by positivity", ProofCheckVerdict.Accepted),
        Item("other-statement", "(x y z : Int) : (x + y + z) ^ 3 - x ^ 3 - y ^ 3 - z ^ 3 = 3 * (x + y) * (y + z) * (z + x)", "theorem bench_other_statement (x y : Int) : x * y = y * x := by ring", ProofCheckVerdict.StatementMismatch)
    ];

    private const string INDUCTION = "by\n  induction n with\n  | zero => simp\n  | succ n ih =>\n    rw [Finset.sum_range_succ, ih]\n    ring";

    #endregion

    #region Tools

    private static ProofBenchmarkItem Item(string id, string statement, string proof, ProofCheckVerdict verdict)
    {
        return new ProofBenchmarkItem(id, $"theorem bench_{id.Replace('-', '_')} {statement} := by sorry", proof, verdict);
    }

    #endregion
}
