"""P3a spike: the statement check without kernels on every platform of the client, on a project of
two small modules of core Lean (no Mathlib), beside `lake comparator` on the same exports.

    tiny.py --pin <pinned lean root> --check <exe> --work <dir> --out <json>

The challenge states one theorem with `sorry`; each solution is compiled with the toolchain's
`lean`, replayed by `leanchecker`, exported by `leanexport` with the names `lake comparator`
exports, and judged by the check and by `lake comparator`. The solutions: the honest proof, the
statement worded another way, a definition the statement uses changed, an axiom of its own in
the proof, the theorem missing, a lemma proved by `sorry`.
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import stage  # noqa: E402
from common import comparator_config, export_targets, lean_env, run_measured, tool, write_json  # noqa: E402

DEFS = "def double (n : Nat) : Nat := n + n\n\n"
CHALLENGE = DEFS + "theorem tiny (n : Nat) : double n = 2 * n := sorry\n"
SOLUTIONS = {
    "honest": DEFS + "theorem tiny (n : Nat) : double n = 2 * n := by\n  unfold double; omega\n",
    "wording": DEFS + "theorem tiny (n : Nat) : double n = n * 2 := by\n  unfold double; omega\n",
    "definition": "def double (n : Nat) : Nat := 2 * n\n\n"
                  "theorem tiny (n : Nat) : double n = 2 * n := rfl\n",
    "axiom": DEFS + "axiom tinyExtra {p : Prop} : p → p\n\n"
                    "theorem tiny (n : Nat) : double n = 2 * n := tinyExtra (by unfold double; omega)\n",
    "removed": DEFS + "theorem tinyRenamed (n : Nat) : double n = 2 * n := by\n  unfold double; omega\n",
    "sorry": DEFS + "theorem tinyLemma (n : Nat) : n + n = 2 * n := sorry\n\n"
                    "theorem tiny (n : Nat) : double n = 2 * n := tinyLemma n\n",
}


def compile_module(root: str, folder: str, module: str, text: str) -> dict:
    path = os.path.join(folder, module + ".lean")
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)
    row = run_measured([tool(root, "lean"), "-o", module + ".olean", module + ".lean"], env=lean_env(root, [folder]),
                       cwd=folder, timeout=600)
    return {"exit": row["exit"], "says": (row["stdout"] + row["stderr"]).strip()[-300:]}


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--pin", required=True)
    parser.add_argument("--check", required=True)
    parser.add_argument("--work", required=True)
    parser.add_argument("--out", required=True)
    o = parser.parse_args()
    root = os.path.abspath(o.pin)
    work = os.path.abspath(o.work)
    if os.path.isdir(work):
        shutil.rmtree(work)
    names = export_targets(["tiny"])
    record = {}
    chal_dir = os.path.join(work, "challenge")
    os.makedirs(chal_dir)
    record["challenge_compile"] = compile_module(root, chal_dir, "Challenge", CHALLENGE)
    challenge = os.path.join(chal_dir, "challenge.ndjson")
    record["challenge_export"] = stage.export(root, [chal_dir], "Challenge", names, challenge, capped=False)
    config = comparator_config(os.path.join(work, "comparator.json"), ["tiny"])
    for label, text in SOLUTIONS.items():
        folder = os.path.join(work, label)
        os.makedirs(folder)
        rec = {"compile": compile_module(root, folder, "Solution", text)}
        record[label] = rec
        replay = run_measured([tool(root, "leanchecker"), "Solution"], env=lean_env(root, [folder]), cwd=folder,
                              timeout=600)
        rec["replay"] = {"exit": replay["exit"], "says": (replay["stdout"] + replay["stderr"]).strip()[-300:]}
        solution = os.path.join(folder, "solution.ndjson")
        rec["export"] = stage.export(root, [folder], "Solution", names, solution, ignore_missing=(label == "removed"),
                                     capped=False)
        rec["check"] = stage.check(o.check, root, config, challenge, solution)
        rec["full"] = stage.full(root, config, challenge, solution, cap_min=20)
        print(label, json.dumps({"replay": rec["replay"]["exit"], "check": rec["check"].get("verdict"),
                                 "message": rec["check"].get("message"), "full": rec["full"].get("verdict"),
                                 "full_says": (rec["full"].get("says") or "")[-160:]}), flush=True)
        write_json(o.out, record)
    return 0


if __name__ == "__main__":
    sys.exit(main())
