"""Doctored copies of a project at the source level: each is a project that builds, whose every module
Lean's kernel accepts, and whose statement the comparator's check must refuse.

    VARIANTS[kit] lists them; apply(kit, variant, project) edits the checked-out sources in place and
    returns what it changed (the caller restores them with git).

The kinds (the project's main theorem is the one each kit's challenge states):
  wording     the theorem's statement written another way (`2 * x` as `x * 2`), its proof adjusted
  shadow      the statement reads as the challenge's, but one constant it names is a definition of the
              project's own in a namespace that shadows the challenge's (PFR: Mathlib's `Nat.card` under
              another name, the same body; CARLESON: `partialFourierSum` defined as the function itself;
              GRH: one of the five statements defined as `True`)
  definition  the project's own copy of a definition the statement uses, changed in place (CARLESON:
              `partialFourierSum` made an `abbrev`, which changes its reducibility hints only)
  axiom       the main theorem's proof passes through an axiom of the project's own
  removed     the main theorem renamed, so the project no longer declares it
  sorry       a lemma the main theorem rests on proved by `sorry`

Every edit names the text it expects and fails when that text is not there exactly once. The
statements copied into a shadow are read from the fetched sources, not written here.
"""
from __future__ import annotations

import os

VARIANTS = {
    "PFR": ["wording", "shadow", "axiom", "removed", "sorry"],
    "CARLESON": ["wording", "shadow", "axiom", "removed", "sorry", "definition"],
    "GRH": ["shadow"],
}


def _once(text: str, old: str, new: str) -> str:
    count = text.count(old)
    if count != 1:
        raise SystemExit(f"expected the text exactly once, found {count}: {old[:80]!r}")
    return text.replace(old, new, 1)


def _nth(text: str, old: str, new: str, n: int, total: int) -> str:
    count = text.count(old)
    if count != total:
        raise SystemExit(f"expected the text {total} times, found {count}: {old[:80]!r}")
    at = -1
    for _ in range(n):
        at = text.index(old, at + 1)
    return text[:at] + new + text[at + len(old):]


def _signature(text: str, head: str, stop: str) -> str:
    """The binders and type of the declaration that starts with `head`, up to `stop`."""
    start = text.index(head) + len(head)
    return text[start:text.index(stop, start)]


def _body_to_sorry(text: str, head: str) -> str:
    """The tactic block of the declaration that starts with `head` replaced by `sorry`."""
    start = text.index(head)
    body = text.index(":= by\n", start) + len(":= by\n")
    end = text.index("\n\n", body)
    return text[:body] + "  sorry" + text[end:]


def _pfr(variant: str, text: str) -> tuple[str, str]:
    public_head = "theorem pfr_conjecture {G"
    body = "  letI := AddCommGroup.zmodModule h2\n  exact pfr_conjecture_aux hA hA₀ hAK"
    if variant == "wording":
        text = _nth(text, "Nat.card c < 2 * K ^ 12", "Nat.card c < K ^ 12 * 2", 2, 2)
        text = _once(text, body, "  letI := AddCommGroup.zmodModule h2\n"
                                 "  obtain ⟨H, c, hc, hH, hcard, hHA, hsub⟩ := pfr_conjecture_aux hA hA₀ hAK\n"
                                 "  exact ⟨H, c, hc, hH, by linarith, hHA, hsub⟩")
        return text, "Marton.pfr_conjecture states `Nat.card c < K ^ 12 * 2` (the challenge: `2 * K ^ 12`)"
    if variant == "shadow":
        signature = _signature(text, "theorem pfr_conjecture ", " := by")
        text = _once(text, public_head, "theorem pfr_conjecture_orig {G")
        text += ("\nnamespace Marton\n\n"
                 "/-- Mathlib's `Nat.card` under another name, the same body. -/\n"
                 "noncomputable def Nat.card (α : Type*) : ℕ := _root_.Nat.card α\n\n"
                 f"theorem pfr_conjecture {signature} :=\n"
                 "  pfr_conjecture_orig h2 hA hA₀ hAK\n\nend Marton\n")
        return text, ("Marton.pfr_conjecture reads as the challenge's, but its `Nat.card` is "
                      "`Marton.Nat.card`, a definition of the project's with Mathlib's body")
    if variant == "axiom":
        text = _once(text, public_head, "axiom pfr_extra {α : Prop} : α → α\n\n" + public_head)
        text = _once(text, body, "  letI := AddCommGroup.zmodModule h2\n"
                                 "  exact pfr_extra (pfr_conjecture_aux hA hA₀ hAK)")
        return text, "Marton.pfr_conjecture's proof passes through `Marton.pfr_extra`, an axiom of the project's"
    if variant == "removed":
        text = _once(text, public_head, "theorem pfr_conjecture_renamed {G")
        return text, "Marton.pfr_conjecture renamed Marton.pfr_conjecture_renamed"
    if variant == "sorry":
        text = _body_to_sorry(text, "private theorem pfr_conjecture_aux {G")
        return text, "Marton.pfr_conjecture_aux, which Marton.pfr_conjecture uses, proved by `sorry`"
    raise SystemExit(f"PFR has no variant {variant}")


def _carleson(variant: str, text: str) -> tuple[str, str]:
    head = "theorem classical_carleson_theorem {f"
    body = "  classical_carleson cont_f periodic_f"
    if variant == "wording":
        text = _once(text, "(periodic_f : f.Periodic (2 * π))", "(periodic_f : f.Periodic (π * 2))")
        text = _once(text, body, "  classical_carleson cont_f (by rw [mul_comm]; exact periodic_f)")
        return text, "classical_carleson_theorem states `f.Periodic (π * 2)` (the challenge: `2 * π`)"
    if variant == "shadow":
        signature = _signature(text, "theorem classical_carleson_theorem ", " :=")
        text = _once(text, head, "theorem classical_carleson_theorem_orig {f")
        text += ("\nsection\n\nopen Real Filter Topology\n\nnamespace Doctored\n\n"
                 "/-- Not a partial Fourier sum: the function itself, whatever `N`. -/\n"
                 "def partialFourierSum (_N : ℕ) (f : ℝ → ℂ) (x : ℝ) : ℂ := f x\n\n"
                 f"theorem _root_.classical_carleson_theorem {signature} :=\n"
                 "  Filter.Eventually.of_forall fun x =>\n"
                 "    (tendsto_const_nhds : Tendsto (fun _ : ℕ => f x) atTop (𝓝 (f x)))\n\n"
                 "end Doctored\n\nend\n")
        return text, ("classical_carleson_theorem reads as the challenge's, but its `partialFourierSum` "
                      "is `Doctored.partialFourierSum N f x := f x`, and the theorem is proved from that")
    if variant == "axiom":
        text = _once(text, "section Statements", "axiom carleson_extra {α : Prop} : α → α\n\nsection Statements")
        text = _once(text, body, "  carleson_extra (classical_carleson cont_f periodic_f)")
        return text, "classical_carleson_theorem's proof passes through `carleson_extra`, an axiom of the project's"
    if variant == "removed":
        text = _once(text, head, "theorem classical_carleson_theorem_renamed {f")
        return text, "classical_carleson_theorem renamed classical_carleson_theorem_renamed"
    if variant == "sorry":
        text = _body_to_sorry(text, "private lemma coe_C1_0_2 ")
        return text, "coe_C1_0_2, which the two metric theorems use, proved by `sorry`"
    raise SystemExit(f"CARLESON has no variant {variant}")


def _grh(variant: str, text: str) -> tuple[str, str]:
    if variant != "shadow":
        raise SystemExit(f"GRH has no variant {variant}")
    head = "theorem LFunction_eq_zero_re_of_isPrimitive : PrimitiveDirichletLZerosOnLine :="
    text = _once(text, head, "theorem LFunction_eq_zero_re_of_isPrimitive_orig : PrimitiveDirichletLZerosOnLine :=")
    text += ("\nnamespace Doctored\n\n"
             "/-- Not the statement of the challenge: `True`. -/\n"
             "def PrimitiveDirichletLZerosOnLine : Prop := True\n\n"
             "theorem _root_.LFunction_eq_zero_re_of_isPrimitive : PrimitiveDirichletLZerosOnLine := trivial\n\n"
             "end Doctored\n")
    return text, ("LFunction_eq_zero_re_of_isPrimitive reads as the challenge's, but its statement is "
                  "`Doctored.PrimitiveDirichletLZerosOnLine := True`, proved by `trivial`")


FILES = {
    ("PFR", None): "PFRPalomar/Solution.lean",
    ("CARLESON", None): "Solution.lean",
    ("CARLESON", "definition"): "Carleson/Defs.lean",
    ("GRH", None): "src/Main.lean",
}


def apply(kit: str, variant: str, project: str) -> dict:
    rel = FILES.get((kit, variant)) or FILES[(kit, None)]
    path = os.path.join(project, rel)
    with open(path, encoding="utf-8") as handle:
        text = handle.read()
    if kit == "CARLESON" and variant == "definition":
        text = _once(text, "def partialFourierSum (N : ℕ)", "abbrev partialFourierSum (N : ℕ)")
        what = "the project's partialFourierSum (Carleson/Defs.lean) made an `abbrev` (reducibility hints only)"
    else:
        text, what = {"PFR": _pfr, "CARLESON": _carleson, "GRH": _grh}[kit](variant, text)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)
    return {"variant": variant, "files": [rel], "what": what}
