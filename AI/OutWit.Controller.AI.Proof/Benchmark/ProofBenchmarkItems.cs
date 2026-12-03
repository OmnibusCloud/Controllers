using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The benchmark's fixed set: twelve small proofs of the kinds a set of proofs is made of (arithmetic
/// decided by Lean's procedures, inequalities, algebra, an induction, sets, a computation by the kernel),
/// two of which must be refused, so that a machine that accepts everything does not score, and two of which
/// are exported. Each takes a fraction of a second to a few seconds, an export some ten. The set is the
/// benchmark's unit
/// (<see cref="ProofBenchmark.UNIT"/>): another set is another unit.
/// </summary>
internal static class ProofBenchmarkItems
{
    #region Constants

    /// <summary>The items.</summary>
    public static readonly IReadOnlyList<ProofBenchmarkItem> ALL =
    [
        Accepted("omega", "(a b c : Nat) (h : a = b + 1) (g : b = 2 * c) : 3 * a = 6 * c + 3", "by omega"),
        Accepted("linarith", "(x y : Real) (h : x + y = 7) (g : x - y = 3) : 2 * x + 3 * y = 16", "by linarith"),
        Accepted("nlinarith", "(a b c : Real) : a * b + b * c + c * a <= a ^ 2 + b ^ 2 + c ^ 2", "by nlinarith [sq_nonneg (a - b), sq_nonneg (b - c), sq_nonneg (c - a)]") with { IsExported = true },
        Accepted("ring", "(x y z : Int) : (x + y + z) ^ 3 - x ^ 3 - y ^ 3 - z ^ 3 = 3 * (x + y) * (y + z) * (z + x)", "by ring"),
        Accepted("prime", ": Nat.Prime 10007", "by norm_num"),
        Accepted("sum", "(n : Nat) : Finset.sum (Finset.range (n + 1)) (fun i => 2 * i + 1) = (n + 1) ^ 2",
            "by\n  induction n with\n  | zero => simp\n  | succ n ih =>\n    rw [Finset.sum_range_succ, ih]\n    ring") with { IsExported = true },
        Accepted("decide", ": forall a b : Fin 6, a + b = b + a", "by decide"),
        Accepted("positivity", "(x y : Real) : 0 < x ^ 2 + y ^ 4 + 1", "by positivity"),
        Accepted("sets", "(s t u : Set Nat) (h : s \u2286 t) (g : t \u2286 u) : s \u2286 u", "by\n  intro x hx\n  exact g (h hx)"),
        Accepted("simp", "(a b : Nat) (l : List Nat) : (a :: b :: l).length = l.length + 2", "by simp"),
        Rejected("false-inequality", "(x : Real) (h : 0 < x) : x < x ^ 2", "by nlinarith [sq_nonneg x]"),
        Rejected("wrong-sum", "(n : Nat) : Finset.sum (Finset.range n) (fun i => i) = n ^ 2", "by\n  induction n with\n  | zero => simp\n  | succ n ih =>\n    rw [Finset.sum_range_succ, ih]\n    ring")
    ];

    #endregion

    #region Tools

    private static ProofBenchmarkItem Accepted(string id, string statement, string proof)
    {
        return Item(id, statement, proof, ProofCheckVerdict.Accepted);
    }

    private static ProofBenchmarkItem Rejected(string id, string statement, string proof)
    {
        return Item(id, statement, proof, ProofCheckVerdict.Rejected);
    }

    private static ProofBenchmarkItem Item(string id, string statement, string proof, ProofCheckVerdict verdict)
    {
        var head = $"theorem bench_{id.Replace('-', '_')} {statement} := ";
        return new ProofBenchmarkItem(id, head + "by sorry", proof, verdict);
    }

    #endregion
}
