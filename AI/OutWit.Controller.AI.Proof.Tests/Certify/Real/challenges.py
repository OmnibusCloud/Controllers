#!/usr/bin/env python3
"""The challenges the tests of a whole replay submit, as proof-challenge/1 documents. Run with python3 -I.

    challenges.py <dest>

Each is the job owner's trusted statement of a kit's main theorems, made from the kit's own challenge at its pinned
commit (pins.env), held to its SHA-256 before anything is read of it:

  pfr.json           PFR's six theorems: its challenge file with plain imports (Lean's module system, which a replay
                     challenge does not take, dropped), in a module of the same name
  pfr-wording.json   the same, one statement written another way (the same mathematics, another term)
  carleson.json      Carleson's classical theorem with the definition it needs, both taken from its challenge file
                     verbatim, Mathlib alone imported
  probe.json         the small project of core Lean's main theorem, as Compiled/Real/probe.py states it
"""

import hashlib
import json
import os
import sys
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))


def pins():
    values = {}
    with open(os.path.join(HERE, "pins.env"), encoding="utf-8") as handle:
        for line in handle:
            line = line.rstrip("\r\n")
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                values[key] = value
    return values


P = pins()


def fetch(key):
    """A kit's challenge file, held to its pin."""
    with urllib.request.urlopen(P[f"{key}_CHALLENGE_URL"], timeout=120) as answer:
        body = answer.read()
    digest = hashlib.sha256(body).hexdigest()
    if digest != P[f"{key}_CHALLENGE_SHA256"]:
        sys.exit(f"{key}: the challenge file hashes to {digest}, not the pinned one")
    return body.decode("utf-8")


def plain(text):
    """A file of Lean's module system with plain imports: `module` and `public section` dropped, `public import` an import."""
    lines = []
    for line in text.split("\n"):
        if line.strip() in ("module", "public section"):
            continue
        lines.append("import " + line[len("public import "):] if line.startswith("public import ") else line)
    return "\n".join(lines)


def block(text, start, end):
    """The lines of a file from the one that begins with `start` to the first after it that is `end`, both included."""
    lines = text.split("\n")
    first = next(place for place, line in enumerate(lines) if line.startswith(start))
    last = next(place for place in range(first, len(lines)) if lines[place] == end)
    return "\n".join(lines[first:last + 1])


def document(module, text, theorems, options=None):
    return {
        "schema": "proof-challenge/1",
        "source": "job_owner",
        "catalogue": None,
        "modules": [{"name": module, "text": text}],
        "theorems": theorems,
        "options": options or {},
        "thread_stack_kb": None,
    }


def write(dest, name, value):
    with open(os.path.join(dest, name), "w", encoding="utf-8", newline="\n") as handle:
        json.dump(value, handle, ensure_ascii=False, indent=1)
    print(name, hashlib.sha256(json.dumps(value, ensure_ascii=False).encode("utf-8")).hexdigest()[:12])


def main():
    dest = sys.argv[1]
    os.makedirs(dest, exist_ok=True)

    pfr = plain(fetch("PFR"))
    theorems = ["Marton.pfr_conjecture", "Marton.pfr_conjecture_nine", "Marton.torsion_pfr_conjecture", "Marton.weak_pfr_int",
                "Marton.homomorphism_pfr", "Marton.approx_hom_pfr"]
    write(dest, "pfr.json", document(P["PFR_CHALLENGE_MODULE"], pfr, theorems))
    if P["PFR_WORDING_FROM"] not in pfr:
        sys.exit("PFR: the challenge does not hold the words to change")
    write(dest, "pfr-wording.json", document(P["PFR_CHALLENGE_MODULE"], pfr.replace(P["PFR_WORDING_FROM"], P["PFR_WORDING_TO"], 1), theorems))

    carleson = fetch("CARLESON")
    definition = block(carleson, "def partialFourierSum", "    fourierCoeffOn Real.two_pi_pos f n * fourier n (x : AddCircle (2 * π))")
    theorem = block(carleson, "theorem classical_carleson_theorem", "  sorry")
    text = "\n".join([
        "import Mathlib.Analysis.Fourier.AddCircle",
        "",
        "open MeasureTheory Measure Metric Complex Set ENNReal",
        "open scoped NNReal",
        "open Real",
        "",
        "noncomputable " + definition,
        "",
        "open Filter Topology",
        "",
        theorem,
        "",
    ])
    write(dest, "carleson.json", document(P["CARLESON_CHALLENGE_MODULE"], text, P["CARLESON_THEOREMS"].split(",")))

    probe = f"theorem {P['PROBE_THEOREMS']} : {P['PROBE_STATEMENT']} := sorry\n"
    write(dest, "probe.json", document(P["PROBE_CHALLENGE_MODULE"], probe, P["PROBE_THEOREMS"].split(",")))


if __name__ == "__main__":
    main()
