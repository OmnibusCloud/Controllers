"""P3a spike: kit R3 (the shorter RH/GRH proof, compact edition) in the compiled form.

    rh.py toolchain --version V --dest DIR --record JSON --env-name NAME
    rh.py build     --root <revision's lean> --work DIR --out DIR --tar FILE --budget-min M
    rh.py fast      --root <revision's lean> --pin <pinned lean> --check EXE --precheck CMD
                    --work DIR --out DIR --tar FILE --packed DIR [--jobs 4]
    rh.py doctored  (the same options as fast, without --packed)
    rh.py full      --pin <pinned lean> --work DIR --out DIR --packed DIR

`build` builds the project once (the controller never builds one), within a wall budget so that a
hosted runner's six hours are not passed: it resumes from the tarball of an earlier job when one
is there, and leaves the whole work folder (sources, packages, build) as a tarball for the next
job; it says on GITHUB_OUTPUT whether the build is complete. `fast` runs the fast stage on the
honest project (stage.py) and packs the two exports for `full`, which runs `lake comparator` on
them. `doctored` runs both stages on one doctored copy (doctor_src.py, R3 `shadow`).
"""
from __future__ import annotations

import argparse
import json
import os
import signal
import subprocess
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import stage  # noqa: E402  (puts pf1 and pf2 on the path)
import doctor_src  # noqa: E402
from common import (comparator_config, export_targets, github_env, lean_env, sha256_file, tool,  # noqa: E402
                    tree_bytes, unpack_tar_zst, write_json)

try:
    import psutil
except ImportError:
    psutil = None


def pins() -> dict:
    out = {}
    with open(os.path.join(HERE, "pins.env"), encoding="utf-8") as handle:
        for line in handle:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                out[key.strip()] = value.strip()
    return out


P = pins()
THEOREMS = P["R3_THEOREMS"].split(",")


def toolchain(o) -> int:
    asset, pinned = P[f"LEAN__{o.version}__linux-x64"].split()
    url = f"https://github.com/leanprover/lean4/releases/download/v{o.version}/{asset}"
    dest = os.path.abspath(o.dest)
    os.makedirs(dest, exist_ok=True)
    archive = os.path.join(dest, asset)
    subprocess.run(["curl", "-fsSL", "--retry", "3", "--max-time", "1800", "-o", archive, url], check=True)
    digest = sha256_file(archive)
    if digest != pinned:
        os.remove(archive)
        raise SystemExit(f"HASH MISMATCH {asset}: pinned {pinned}, got {digest}")
    folder = os.path.join(dest, f"lean-{o.version}")
    unpack_tar_zst(archive, folder)
    os.remove(archive)
    tops = os.listdir(folder)
    root = (os.path.join(folder, tops[0]) if len(tops) == 1 else folder).replace("\\", "/")
    write_json(o.record, {"version": o.version, "asset": asset, "sha256": digest, "root": root})
    github_env(o.env_name, root)
    print(root)
    return 0


def project(work: str) -> str:
    return os.path.join(work, "repo", P["R3_FOLDER"])


def restore(o) -> dict:
    """The work folder from the tarball of an earlier job, at the same path."""
    if os.path.isdir(project(o.work)) or not o.tar or not os.path.isfile(o.tar):
        return {"restored": False}
    started = time.monotonic()
    os.makedirs(o.work, exist_ok=True)
    subprocess.run(f'zstd -dc -T0 "{o.tar}" | tar -xf - -C "{o.work}"', shell=True, check=True)
    os.remove(o.tar)
    return {"restored": True, "s": round(time.monotonic() - started, 1)}


def timed(cmd: list, env: dict, cwd: str, budget_s: float, log: str) -> dict:
    """A command to its end or to the budget (its whole process group stopped then), with the
    peak resident memory of its tree sampled every two seconds."""
    started = time.monotonic()
    with open(log, "ab") as out:
        proc = subprocess.Popen(cmd, env=env, cwd=cwd, stdout=out, stderr=subprocess.STDOUT,
                                stdin=subprocess.DEVNULL, start_new_session=True)
    peak = [0]
    stop = threading.Event()

    def sample() -> None:
        while not stop.is_set() and psutil is not None:
            try:
                root = psutil.Process(proc.pid)
                total = sum(p.memory_info().rss for p in [root] + root.children(recursive=True))
                peak[0] = max(peak[0], total)
            except psutil.Error:
                pass
            stop.wait(2)

    threading.Thread(target=sample, daemon=True).start()
    stopped = False
    try:
        code = proc.wait(timeout=budget_s)
    except subprocess.TimeoutExpired:
        stopped = True
        os.killpg(proc.pid, signal.SIGTERM)
        try:
            code = proc.wait(timeout=90)
        except subprocess.TimeoutExpired:
            os.killpg(proc.pid, signal.SIGKILL)
            code = proc.wait()
    stop.set()
    with open(log, "rb") as handle:
        handle.seek(max(0, os.path.getsize(log) - 6000))
        tail = handle.read().decode("utf-8", "replace").splitlines()[-25:]
    return {"exit": code, "wall_s": round(time.monotonic() - started, 1), "stopped_at_budget": stopped,
            "tree_rss_peak": peak[0], "tail": [line[:300] for line in tail]}


def build(o) -> int:
    started = time.monotonic()
    record = {"commit": P["R3_COMMIT"], "lean": P["R3_LEAN"]}
    record["restore"] = restore(o)
    work = os.path.abspath(o.work)
    repo = os.path.join(work, "repo")
    env = lean_env(o.root)
    env["GIT_TERMINAL_PROMPT"] = "0"
    log = os.path.join(o.out, "build.log")
    os.makedirs(o.out, exist_ok=True)
    if not record["restore"]["restored"]:
        os.makedirs(repo, exist_ok=True)
        for args in (["init", "-q"], ["remote", "add", "origin", P["R3_REPO"]],
                     ["fetch", "-q", "--depth", "1", "origin", P["R3_COMMIT"]], ["checkout", "-q", "FETCH_HEAD"]):
            subprocess.run(["git"] + args, cwd=repo, check=True)
        record["cache_get"] = timed([tool(o.root, "lake"), "exe", "cache", "get"], env, project(work), 3600, log)
    remaining = o.budget_min * 60 - (time.monotonic() - started)
    record["build"] = timed([tool(o.root, "lake"), "build"], env, project(work), max(60, remaining), log)
    done = record["build"]["exit"] == 0
    if done:
        record["build_challenge"] = timed([tool(o.root, "lake"), "build", P["R3_CHALLENGE"]], env, project(work), 3600, log)
        done = record["build_challenge"]["exit"] == 0
    record["done"] = done
    lib = os.path.join(project(work), ".lake", "build", "lib", "lean")
    record["build_dir_bytes"], record["build_dir_files"] = tree_bytes(lib) if os.path.isdir(lib) else (0, 0)
    record["oleans"] = len(stage.built_modules(project(work))) if os.path.isdir(lib) else 0
    packed = time.monotonic()
    subprocess.run(f'tar -C "{work}" -cf - repo | zstd -1 -T0 -q -f -o "{o.tar}"', shell=True, check=True)
    record["tar"] = {"bytes": os.path.getsize(o.tar), "s": round(time.monotonic() - packed, 1)}
    write_json(os.path.join(o.out, "build.json"), record)
    path = os.environ.get("GITHUB_OUTPUT")
    if path:
        with open(path, "a", encoding="utf-8") as handle:
            handle.write(f"done={'true' if done else 'false'}\n")
    print(json.dumps({k: record[k] for k in ("done", "oleans", "build_dir_bytes")}), record["build"]["tail"][-5:])
    return 0


def lean_path(root: str, folder: str) -> list:
    probe = "import json, os; print(json.dumps(os.environ.get('LEAN_PATH', '')))"
    out = subprocess.run([tool(root, "lake"), "env", sys.executable, "-c", probe], env=lean_env(root), cwd=folder,
                         capture_output=True, text=True, timeout=900)
    value = json.loads(out.stdout.strip().splitlines()[-1])
    return [p for p in value.split(os.pathsep) if p]


def published(key: str, row: dict) -> dict:
    size, digest = P[key].split()
    return {"bytes": int(size), "sha256": digest,
            "same_bytes": row.get("sha256") == digest and row.get("bytes") == int(size)}


class Context:
    def __init__(self, o):
        self.o = o
        self.record = {"restore": restore(o)}
        self.project = project(os.path.abspath(o.work))
        self.lean_path = lean_path(o.root, self.project)
        self.folder = os.path.join(os.path.abspath(o.work), "p3a")
        os.makedirs(self.folder, exist_ok=True)
        self.config = comparator_config(os.path.join(self.folder, "comparator.json"), THEOREMS)
        self.challenge = os.path.join(self.folder, "challenge.ndjson")
        self.names = export_targets(THEOREMS)
        self.out = os.path.join(o.out, "p3a.json")

    def save(self) -> None:
        write_json(self.out, self.record)

    def challenge_export(self) -> None:
        print("--- the trusted challenge's export", flush=True)
        row = stage.export(self.o.root, self.lean_path, P["R3_CHALLENGE"], self.names, self.challenge)
        row["published"] = published("R3_PUBLISHED_CHALLENGE", row)
        self.record["challenge_export"] = row
        self.save()

    def fast(self, label: str, modules: list, rec: dict) -> str:
        self.record[label] = rec
        print(f"--- {label}: leanchecker on {len(modules)} modules", flush=True)
        rec["replay"] = stage.replay(self.o.root, self.lean_path, modules, os.path.join(self.folder, label, "replay"),
                                     self.o.jobs, cap_min=120)
        self.save()
        solution = os.path.join(self.folder, label, "solution.ndjson")
        print(f"--- {label}: export", flush=True)
        rec["export"] = stage.export(self.o.root, self.lean_path, P["R3_SOLUTION"], self.names, solution, cap_min=180)
        if rec["export"].get("ending") == "memory_cap":
            rec["export_uncapped"] = stage.export(self.o.root, self.lean_path, P["R3_SOLUTION"], self.names, solution,
                                                  cap_min=180, capped=False)
        rec["export_published"] = published("R3_PUBLISHED_SOLUTION", rec.get("export_uncapped") or rec["export"])
        self.save()
        rec["precheck"] = stage.precheck(self.o.precheck.split(), solution, THEOREMS, cap_min=60)
        self.save()
        print(f"--- {label}: statement check without kernels", flush=True)
        rec["check"] = stage.check(self.o.check, self.o.pin, self.config, self.challenge, solution, cap_min=60)
        print(json.dumps({k: rec["check"].get(k) for k in ("verdict", "message", "wall_s", "tree_processes")}), flush=True)
        self.save()
        return solution


def fast(o) -> int:
    ctx = Context(o)
    modules, info = stage.closure(ctx.project, [P["R3_SOLUTION"]])
    ctx.record["modules"] = info
    ctx.challenge_export()
    solution = ctx.fast("honest", modules, {})
    os.makedirs(o.packed, exist_ok=True)
    for name, path in (("solution", solution), ("challenge", ctx.challenge)):
        target = os.path.join(o.packed, f"{name}.ndjson.zst")
        subprocess.run(["zstd", "-q", "-f", "-3", "-T0", path, "-o", target], check=True)
    write_json(os.path.join(o.packed, "exports.json"),
               {"solution": sha256_file(solution), "challenge": sha256_file(ctx.challenge)})
    ctx.save()
    return 0


def doctored(o) -> int:
    ctx = Context(o)
    ctx.challenge_export()
    before = stage.olean_digests(ctx.project)
    change = doctor_src.apply("R3", "shadow", ctx.project)
    log = os.path.join(o.out, "doctored-build.log")
    build = timed([tool(o.root, "lake"), "build"], lean_env(o.root), ctx.project, 3 * 3600, log)
    after = stage.olean_digests(ctx.project)
    changed = sorted(m for m in after if before.get(m) != after[m])
    modules, _ = stage.closure(ctx.project, [P["R3_SOLUTION"]])
    rec = {"change": change, "build": build, "changed_modules": changed, "closure_modules": len(modules)}
    ctx.record["doctored-shadow"] = rec
    ctx.save()
    if build["exit"] != 0:
        return 1
    solution = ctx.fast("doctored-shadow", stage.affected(ctx.project, [P["R3_SOLUTION"]], changed), rec)
    print("--- doctored-shadow: lake comparator (the full stage)", flush=True)
    rec["full"] = stage.full(o.pin, ctx.config, ctx.challenge, solution, cap_min=170)
    print(json.dumps({k: rec["full"].get(k) for k in ("verdict", "wall_s", "kernel_started", "says")}), flush=True)
    ctx.save()
    return 0


def full(o) -> int:
    folder = os.path.join(os.path.abspath(o.work), "full")
    os.makedirs(folder, exist_ok=True)
    sent = json.load(open(os.path.join(o.packed, "exports.json"), encoding="utf-8"))
    record = {}
    paths = {}
    for name in ("solution", "challenge"):
        paths[name] = os.path.join(folder, f"{name}.ndjson")
        subprocess.run(["zstd", "-q", "-d", "-f", os.path.join(o.packed, f"{name}.ndjson.zst"), "-o", paths[name]],
                       check=True)
        record[f"{name}_same_bytes"] = sha256_file(paths[name]) == sent[name]
    config = comparator_config(os.path.join(folder, "comparator.json"), THEOREMS)
    print("--- honest: lake comparator (the full stage)", flush=True)
    record["full"] = stage.full(o.pin, config, paths["challenge"], paths["solution"], cap_min=170)
    print(json.dumps({k: record["full"].get(k) for k in ("verdict", "wall_s", "kernel_started", "says")}), flush=True)
    write_json(os.path.join(o.out, "full.json"), record)
    return 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["toolchain", "build", "fast", "doctored", "full"])
    for name in ("version", "dest", "record", "env-name", "root", "pin", "check", "precheck", "work", "out",
                 "tar", "packed"):
        parser.add_argument(f"--{name}", default="")
    parser.add_argument("--budget-min", type=float, default=300)
    parser.add_argument("--jobs", type=int, default=4)
    o = parser.parse_args()
    if o.out:
        os.makedirs(o.out, exist_ok=True)
    return {"toolchain": toolchain, "build": build, "fast": fast, "doctored": doctored, "full": full}[o.command](o)


if __name__ == "__main__":
    sys.exit(main())
