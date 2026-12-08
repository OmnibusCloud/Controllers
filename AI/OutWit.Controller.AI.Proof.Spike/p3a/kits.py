"""P3a spike: kits R1 (PFR) and R2 (Carleson) in the compiled form: the fast stage against the full
stage, on the honest project and on each doctored copy of it.

    kits.py program --root <pinned lean root> --dest <dir> --record <json> --env-name CHECK
    kits.py run --kit R1 --root <the kit's lean root> --pin <pinned lean root> --check <exe>
                --precheck "<command>" --work <dir> --out <dir> [--jobs 4] [--variants a,b]

`program` builds check/ with the pinned toolchain (as the controller builds its own helpers at
preparation) and exports the executable's path. `run` builds the project once (pf1/kit.py: the
pinned commit, Mathlib's official cache, `lake build`), exports the trusted challenge from the
project's own challenge module, then for the honest project and for each doctored copy
(doctor_src.py): rebuild, `leanchecker` on every module of the solution's import closure whose
compiled files changed (all of them for the honest project), the export of the main theorems
from those files, the pre-check, the statement check without kernels, and `lake comparator`
(the full stage) on the same two exports. The doctored sources are restored with git after each.
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import stage  # noqa: E402  (puts pf1 and pf2 on the path)
import doctor_src  # noqa: E402
from common import EXE, comparator_config, export_targets, github_env, lean_env, run_measured, sha256_file, tool, write_json  # noqa: E402
import kit as pf1kit  # noqa: E402


def program(options) -> int:
    root = os.path.abspath(options.root)
    dest = os.path.abspath(options.dest)
    if os.path.isdir(dest):
        shutil.rmtree(dest)
    os.makedirs(dest)
    for name in ("ProofStatementCheck.lean", "lakefile.toml"):
        shutil.copy(os.path.join(HERE, "check", name), os.path.join(dest, name))
    row = run_measured([tool(root, "lake"), "build"], env=lean_env(root), cwd=dest, timeout=1800)
    exe = os.path.join(dest, ".lake", "build", "bin", "proofstatementcheck" + EXE)
    record = {"root": root, "exit": row["exit"], "wall_s": row["wall_s"], "peak_rss": row["peak_rss"],
              "tail": (row["stdout"] + row["stderr"]).strip().splitlines()[-40:]}
    if os.path.isfile(exe):
        record.update({"exe": exe.replace("\\", "/"), "bytes": os.path.getsize(exe), "sha256": sha256_file(exe)})
        github_env(options.env_name, record["exe"])
    write_json(options.record, record)
    print("\n".join(record["tail"]))
    return 0 if os.path.isfile(exe) else 1


class Run:
    def __init__(self, options):
        self.o = options
        ns = argparse.Namespace(kit=options.kit, root=options.root, work=options.work, out=options.out)
        self.kit = pf1kit.Kit(ns)
        self.pin = os.path.abspath(options.pin)
        self.precheck = options.precheck.split()
        self.record_path = os.path.join(self.kit.out, "p3a.json")
        self.record = {"kit": options.kit, "jobs": options.jobs}
        self.exports = os.path.join(self.kit.work, "p3a")
        os.makedirs(self.exports, exist_ok=True)

    def save(self) -> None:
        write_json(self.record_path, self.record)

    def stage(self, label: str, modules: list, removed: bool = False, rec: dict | None = None) -> dict:
        kit = self.kit
        rec = {} if rec is None else rec
        self.record[label] = rec
        names = export_targets(kit.theorems)
        print(f"--- {label}: leanchecker on {len(modules)} modules", flush=True)
        rec["replay"] = stage.replay(kit.root, self.lean_path, modules, os.path.join(self.exports, label, "replay"),
                                     self.o.jobs)
        self.save()
        solution = os.path.join(self.exports, label, "solution.ndjson")
        print(f"--- {label}: export", flush=True)
        rec["export"] = stage.export(kit.root, self.lean_path, kit.solution, names, solution)
        if rec["export"].get("exit") != 0 and removed:
            rec["export_ignore_missing"] = stage.export(kit.root, self.lean_path, kit.solution, names, solution,
                                                        ignore_missing=True)
        self.save()
        if rec["export"].get("exit") != 0 and (rec.get("export_ignore_missing") or {}).get("exit") != 0:
            return rec
        rec["precheck"] = stage.precheck(self.precheck, solution, kit.theorems)
        print(f"--- {label}: statement check without kernels", flush=True)
        rec["check"] = stage.check(self.o.check, self.pin, self.config, self.challenge, solution)
        print(json.dumps({k: rec["check"].get(k) for k in ("verdict", "message", "wall_s", "tree_processes")}),
              flush=True)
        self.save()
        print(f"--- {label}: lake comparator (the full stage)", flush=True)
        rec["full"] = stage.full(self.pin, self.config, self.challenge, solution)
        print(json.dumps({k: rec["full"].get(k) for k in ("verdict", "wall_s", "kernel_started", "says")}), flush=True)
        self.save()
        if label != "honest":
            os.remove(solution)
        return rec

    def run(self) -> int:
        kit = self.kit
        if pf1kit.build(kit) != 0:
            return 1
        self.lean_path = kit.lean_path()
        modules, info = stage.closure(kit.project, [kit.solution])
        self.record["modules"] = info
        self.config = comparator_config(os.path.join(self.exports, "comparator.json"), kit.theorems)
        self.challenge = os.path.join(self.exports, "challenge.ndjson")
        print("--- the trusted challenge's export", flush=True)
        self.record["challenge_export"] = stage.export(kit.root, self.lean_path, kit.challenge,
                                                       export_targets(kit.theorems), self.challenge)
        self.save()
        self.stage("honest", modules)
        variants = [v for v in (self.o.variants or ",".join(doctor_src.VARIANTS[kit.name])).split(",") if v]
        for index, variant in enumerate(variants):
            label = f"doctored-{variant}"
            before = stage.olean_digests(kit.project)
            change = doctor_src.apply(kit.name, variant, kit.project)
            print(f"--- {label}: {change['what']}", flush=True)
            build = kit.lake(["build"] + kit.build_targets, timeout=3 * 3600)
            after = stage.olean_digests(kit.project)
            changed = sorted(m for m in after if before.get(m) != after[m])
            closure, _ = stage.closure(kit.project, [kit.solution])
            rec = {"change": change, "build": pf1kit.short(build),
                   "changed_modules": changed[:50], "changed_count": len(changed)}
            self.record[label] = rec
            self.save()
            if build["exit"] == 0:
                replay = stage.affected(kit.project, [kit.solution], changed)
                rec["replay_modules"] = replay[:50]
                rec["unchanged_modules_replayed_with_the_honest_project"] = len(closure) - len(replay)
                self.stage(label, replay, removed=(variant == "removed"), rec=rec)
            self.save()
            subprocess.run(["git", "checkout", "--"] + change["files"], cwd=kit.project, check=True)
            if index + 1 < len(variants):
                restore = kit.lake(["build"] + kit.build_targets, timeout=3 * 3600)
                rec["restore_build"] = {"exit": restore["exit"], "wall_s": restore["wall_s"]}
                self.save()
        return 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["program", "run"])
    parser.add_argument("--kit", choices=["R1", "R2"])
    parser.add_argument("--root", required=True)
    parser.add_argument("--pin", default="")
    parser.add_argument("--check", default="")
    parser.add_argument("--precheck", default="")
    parser.add_argument("--work", default="")
    parser.add_argument("--out", default="")
    parser.add_argument("--jobs", type=int, default=4)
    parser.add_argument("--variants", default="")
    parser.add_argument("--dest", default="")
    parser.add_argument("--record", default="")
    parser.add_argument("--env-name", default="CHECK")
    options = parser.parse_args()
    if options.command == "program":
        return program(options)
    return Run(options).run()


if __name__ == "__main__":
    sys.exit(main())
