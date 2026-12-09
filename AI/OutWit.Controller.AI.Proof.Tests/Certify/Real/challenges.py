#!/usr/bin/env python3
"""The challenges the tests of a whole replay submit, as proof-challenge/1 documents. Run with python3 -I.

    challenges.py <dest>

Each is the job owner's trusted statement of a kit's main theorems: the kit's own challenge file at its pinned commit
(pins.env), held to its SHA-256 before anything is read of it, and submitted as the project wrote it, with the options
the project elaborates it with:

  pfr.json                  PFR's six theorems: its challenge file verbatim, in a module of the same name
  pfr-wording.json          the same, one statement written another way (the same mathematics, another term)
  carleson.json             Carleson's three theorems: its challenge file verbatim, in a module of the same name
  carleson-definition.json  the same, one definition the metric theorems read changed
  probe.json                the small project of core Lean's main theorem, as Compiled/Real/probe.py states it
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


def options():
    """The options the kits elaborate their files with, as the documents write them."""
    values = {}
    for pair in P["KIT_OPTIONS"].split(","):
        name, value = pair.split("=", 1)
        values[name] = {"true": True, "false": False}.get(value, int(value) if value.isdigit() else value)
    return values


def changed(text, key):
    """The text with one definition changed: the line that starts as pinned, its ending replaced."""
    start, old, new = P[f"{key}_DEFINITION_LINE"], P[f"{key}_DEFINITION_FROM"], P[f"{key}_DEFINITION_TO"]
    lines = text.split("\n")
    places = [place for place, line in enumerate(lines) if line.startswith(start)]
    if len(places) != 1 or not lines[places[0]].endswith(old):
        sys.exit(f"{key}: the challenge does not hold the one line to change")
    lines[places[0]] = lines[places[0]][: -len(old)] + new
    return "\n".join(lines)


def document(module, text, theorems, values=None):
    return {
        "schema": "proof-challenge/1",
        "source": "job_owner",
        "catalogue": None,
        "modules": [{"name": module, "text": text}],
        "theorems": theorems,
        "options": values or {},
        "thread_stack_kb": None,
    }


def write(dest, name, value):
    with open(os.path.join(dest, name), "w", encoding="utf-8", newline="\n") as handle:
        json.dump(value, handle, ensure_ascii=False, indent=1)
    print(name, hashlib.sha256(json.dumps(value, ensure_ascii=False).encode("utf-8")).hexdigest()[:12])


def main():
    dest = sys.argv[1]
    os.makedirs(dest, exist_ok=True)
    kit = options()

    pfr = fetch("PFR")
    theorems = ["Marton.pfr_conjecture", "Marton.pfr_conjecture_nine", "Marton.torsion_pfr_conjecture", "Marton.weak_pfr_int",
                "Marton.homomorphism_pfr", "Marton.approx_hom_pfr"]
    write(dest, "pfr.json", document(P["PFR_CHALLENGE_MODULE"], pfr, theorems, kit))
    if P["PFR_WORDING_FROM"] not in pfr:
        sys.exit("PFR: the challenge does not hold the words to change")
    write(dest, "pfr-wording.json", document(P["PFR_CHALLENGE_MODULE"], pfr.replace(P["PFR_WORDING_FROM"], P["PFR_WORDING_TO"], 1), theorems, kit))

    carleson = fetch("CARLESON")
    theorems = P["CARLESON_THEOREMS"].split(",")
    write(dest, "carleson.json", document(P["CARLESON_CHALLENGE_MODULE"], carleson, theorems, kit))
    write(dest, "carleson-definition.json", document(P["CARLESON_CHALLENGE_MODULE"], changed(carleson, "CARLESON"), theorems, kit))

    probe = f"theorem {P['PROBE_THEOREMS']} : {P['PROBE_STATEMENT']} := sorry\n"
    write(dest, "probe.json", document(P["PROBE_CHALLENGE_MODULE"], probe, P["PROBE_THEOREMS"].split(",")))


if __name__ == "__main__":
    main()
