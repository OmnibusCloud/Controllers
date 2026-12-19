#!/usr/bin/env python3
"""The small project of core Lean (Compiled/Real/probe.py, honest) built on another revision's Lean and exported, as
whoever submits a proof of that revision in the export form would. Linux only; meant for the build server. Run with
python3 -I.

    revision.py <dest>

The revision is Carleson's (Compiled/Real/pins.env): its official Lean release, held to its pinned digest. The
project needs nothing of Mathlib, so it is built in seconds; a replay of it still needs the revision's profile, which
two machines make with Mathlib's own tool. Into <dest> go solution.ndjson.zst, the export of Probe.Main with the
theorem Probe.main, and facts.json: the revision and the export's size and SHA-256 before and after packing.
"""

import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "Compiled", "Real"))

import kits  # noqa: E402
import probe  # noqa: E402

LEAN = kits.pin("CARLESON_LEAN")
SOLUTION = "Probe.Main"
THEOREM = "Probe.main"


def main():
    if len(sys.argv) != 2:
        print(__doc__, file=sys.stderr)
        return 64

    dest = os.path.abspath(sys.argv[1])
    project = os.path.join(kits.WORK, "revision-probe")
    shutil.rmtree(project, ignore_errors=True)
    os.makedirs(dest, exist_ok=True)
    for name, text in probe.sources("honest").items():
        if name == "lean-toolchain":
            text = f"leanprover/lean4:v{LEAN}\n"
        path = os.path.join(project, name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(text)

    root = kits.toolchain(LEAN)
    env = kits.environment(root, os.path.join(kits.WORK, "revision-cache"))
    lake = os.path.join(root, "bin", "lake")
    build = kits.run([lake, "build", "Probe"], project, env)

    target = os.path.join(dest, "solution.ndjson")
    with open(target, "wb") as output:
        exported = subprocess.run([lake, "env", "leanexport", SOLUTION, "--"] + kits.QUOTIENT + [THEOREM] + kits.AXIOMS + kits.PRIMITIVES,
                                  cwd=project, env=env, stdout=output, stdin=subprocess.DEVNULL)
    if exported.returncode != 0:
        raise SystemExit(f"the export ended with {exported.returncode}")

    facts = {
        "lean": LEAN, "lean_githash": kits.pin("CARLESON_LEAN_GITHASH"), "mathlib": kits.pin("CARLESON_MATHLIB"), "solution_module": SOLUTION,
        "theorems": [THEOREM], "commit": probe.fingerprint(), "build": build, "bytes": os.path.getsize(target), "sha256": kits.sha256(target)
    }
    kits.run(["zstd", "-q", "-f", "-5", "--rm", target, "-o", target + ".zst"], dest)
    facts["blob_bytes"] = os.path.getsize(target + ".zst")
    facts["blob_sha256"] = kits.sha256(target + ".zst")
    with open(os.path.join(dest, "facts.json"), "w", encoding="utf-8", newline="\n") as handle:
        json.dump(facts, handle, indent=1)
    print(json.dumps(facts, indent=1), flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
