"""P3a spike: the compiled form's fast stage, step by step, with the full stage beside it.

    stage.py pool --root <lean root> --lean-path-file <file> --modules-file <file> --jobs N --out <json>
                  [--cap-min M]

Shared by kits.py (kits R1, R2) and rh.py (R3). Each step is one command run to its end with the
peak of its whole process tree measured (pf2/tree.py), inside a 13 GiB systemd scope on Linux
when PF1_CGROUP=1, as the earlier spikes measured:

  replay    `leanchecker <module>`, one process per module of the solution module's import
            closure within the submitted packages, on top of the compiled files of the profile;
            `jobs` processes at a time (the `pool` command, itself run as one measured step)
  export    the revision's `leanexport <solution module> -- <names>` from the same files, the
            names as `lake comparator` exports them (theorems, permitted axioms, Quot, primitives)
  precheck  the structural pre-check (the prototype in pf2/precheck)
  check     comparator's own statement check and axiom audit without its kernels (check/)
  full      `lake comparator` of the pinned toolchain (Lean's kernel only) on the same two exports
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import sys
import threading
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
SPIKE = os.path.dirname(HERE)
for folder in (os.path.join(SPIKE, "pf2"), os.path.join(SPIKE, "pf1")):
    if folder not in sys.path:
        sys.path.insert(0, folder)

from common import (comparator_command, lean_env, read_export_summary, run_measured, tool,  # noqa: E402
                    write_json)
from tree import run_tree  # noqa: E402

CAP_GIB = float(os.environ.get("CAP_GIB", "13"))
HEADER_IMPORT = re.compile(r"^(?:public\s+)?(?:meta\s+)?import\s+(?:all\s+)?([^\s]+)")


# --------------------------------------------------------------------------------------------
# Which modules a project submits, and which of them the claim rests on
# --------------------------------------------------------------------------------------------

def trusted_packages(project: str) -> set:
    """Mathlib and the packages its manifest names: what the profile (Mathlib's cache) supplies."""
    manifest = os.path.join(project, ".lake", "packages", "mathlib", "lake-manifest.json")
    with open(manifest, encoding="utf-8") as handle:
        names = {p["name"] for p in json.load(handle).get("packages", [])}
    return {"mathlib"} | names


def submitted_packages(project: str) -> list:
    """The project's own package and every dependency the profile does not supply."""
    trusted = trusted_packages(project)
    out = [("<root>", project)]
    packages = os.path.join(project, ".lake", "packages")
    for name in sorted(os.listdir(packages)) if os.path.isdir(packages) else []:
        if name not in trusted:
            out.append((name, os.path.join(packages, name)))
    return out


def built_modules(project: str) -> dict:
    """Every compiled module of the submitted packages: module name -> its .olean path."""
    out = {}
    for _, folder in submitted_packages(project):
        lib = os.path.join(folder, ".lake", "build", "lib", "lean")
        for base, _, names in os.walk(lib):
            for name in names:
                if name.endswith(".olean"):
                    rel = os.path.relpath(os.path.join(base, name), lib)[:-len(".olean")]
                    out[rel.replace(os.sep, ".").replace("/", ".")] = os.path.join(base, name)
    return out


def _sources(project: str) -> dict:
    """Every .lean file of the submitted packages, by its path relative to its package."""
    out = {}
    for _, folder in submitted_packages(project):
        for base, dirs, names in os.walk(folder):
            dirs[:] = [d for d in dirs if d not in (".git", ".lake")]
            for name in names:
                if name.endswith(".lean"):
                    path = os.path.join(base, name)
                    out[os.path.relpath(path, folder).replace(os.sep, "/")] = path
    return out


def header_imports(path: str) -> list:
    """The modules a file's header imports (the header ends at its first other command)."""
    found = []
    depth = 0
    with open(path, encoding="utf-8", errors="replace") as handle:
        for raw in handle:
            line = raw.strip()
            if depth:
                depth += line.count("/-") - line.count("-/")
                continue
            if not line or line.startswith("--") or line in ("module", "prelude"):
                continue
            if line.startswith("/-"):
                depth = line.count("/-") - line.count("-/")
                continue
            match = HEADER_IMPORT.match(line)
            if not match:
                break
            found.append(match.group(1))
    return found


def closure(project: str, roots: list, graph: dict | None = None) -> tuple[list, dict]:
    """The submitted modules the roots import, directly or not (the roots included). When
    `graph` is given it receives each module's imports among the submitted modules."""
    built = built_modules(project)
    sources = _sources(project)
    seen, todo, missing = set(), list(roots), []
    while todo:
        module = todo.pop()
        if module in seen or module not in built:
            continue
        seen.add(module)
        suffix = module.replace(".", "/") + ".lean"
        candidates = sorted((p for r, p in sources.items() if r == suffix or r.endswith("/" + suffix)), key=len)
        if not candidates:
            missing.append(module)
            continue
        imports = header_imports(candidates[0])
        if graph is not None:
            graph[module] = [m for m in imports if m in built]
        todo.extend(imports)
    info = {"built_modules": len(built), "closure_modules": len(seen), "no_source": missing,
            "submitted_packages": [name for name, _ in submitted_packages(project)]}
    return sorted(seen), info


def affected(project: str, roots: list, changed: list) -> list:
    """The modules of the roots' closure whose compiled file changed or that import such a module,
    directly or not: what module replay must check again after a change. Every other module and
    every module it imports are the same files as before, so its replay cannot differ."""
    graph: dict = {}
    modules, _ = closure(project, roots, graph)
    hit = set(changed)
    grew = True
    while grew:
        grew = False
        for module in modules:
            if module not in hit and any(m in hit for m in graph.get(module, [])):
                hit.add(module)
                grew = True
    return [m for m in modules if m in hit]


def covered_by(module: str, modules: list) -> list:
    """`leanchecker <m>` replays every compiled module whose name has `m` as a prefix."""
    parts = module.split(".")
    return [m for m in modules if m.split(".")[:len(parts)] == parts]


def olean_digests(project: str) -> dict:
    out = {}
    for module, path in built_modules(project).items():
        digest = hashlib.sha256()
        for part in (path, path + ".server", path + ".private"):
            if os.path.isfile(part):
                with open(part, "rb") as handle:
                    for chunk in iter(lambda: handle.read(1 << 22), b""):
                        digest.update(chunk)
        out[module] = digest.hexdigest()
    return out


# --------------------------------------------------------------------------------------------
# The steps
# --------------------------------------------------------------------------------------------

def _keep(row: dict) -> dict:
    keys = ("exit", "ending", "wall_s", "cpu", "tree_rss", "tree_private", "tree_processes", "scope_anon",
            "cap", "cap_gib", "killed", "says", "first", "error")
    return {k: row.get(k) for k in keys if k in row}


def last_json(text: str):
    for line in reversed((text or "").splitlines()):
        line = line.strip()
        if line.startswith("{"):
            try:
                return json.loads(line)
            except ValueError:
                return None
    return None


def step(cmd: list, env: dict | None = None, cwd: str | None = None, cap_min: float = 120,
         stdout_path: str | None = None, capped: bool = True) -> dict:
    row = run_tree(cmd, env=env, cwd=cwd, timeout=cap_min * 60, memory_gib=CAP_GIB if capped else None,
                   stdout_path=stdout_path, stack_unlimited=True)
    out = _keep(row)
    out["result"] = last_json(row.get("stdout_tail", ""))
    out["stdout_tail"] = (row.get("stdout_tail") or "")[-1500:]
    return out


def replay(root: str, lean_path: list, modules: list, folder: str, jobs: int, cap_min: float = 60) -> dict:
    """The pool, as one measured step: every leanchecker process inside the same scope."""
    os.makedirs(folder, exist_ok=True)
    modules_file = os.path.join(folder, "modules.txt")
    path_file = os.path.join(folder, "lean-path.txt")
    pool_out = os.path.join(folder, "pool.json")
    with open(modules_file, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(modules) + "\n")
    with open(path_file, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(lean_path) + "\n")
    cmd = [sys.executable, os.path.abspath(__file__), "pool", "--root", root, "--lean-path-file", path_file,
           "--modules-file", modules_file, "--jobs", str(jobs), "--out", pool_out, "--cap-min", str(cap_min)]
    out = step(cmd, env=lean_env(root, lean_path), cwd=folder, cap_min=max(cap_min, 30) * 4)
    pool = json.load(open(pool_out, encoding="utf-8")) if os.path.isfile(pool_out) else {}
    rows = pool.get("modules", [])
    out["modules"] = len(modules)
    out["accepted"] = sum(1 for r in rows if r.get("exit") == 0)
    out["not_accepted"] = [{"module": r["module"], "exit": r.get("exit"), "says": r.get("says")}
                           for r in rows if r.get("exit") != 0][:20]
    walls = sorted((r.get("wall_s") or 0.0) for r in rows)
    out["per_module_s"] = {"sum": round(sum(walls), 1), "max": walls[-1] if walls else None,
                           "median": walls[len(walls) // 2] if walls else None}
    out["per_module_peak_rss_max"] = max((r.get("peak_rss") or 0) for r in rows) if rows else None
    out["covering_more_than_one"] = pool.get("covering_more_than_one")
    out["jobs"] = jobs
    out["verdict"] = "accepted" if rows and out["accepted"] == len(modules) else "not_accepted"
    return out


def export(root: str, lean_path: list, module: str, names: list, target: str, ignore_missing: bool = False,
           cap_min: float = 120, capped: bool = True) -> dict:
    cmd = [tool(root, "leanexport")] + (["--ignore-missing"] if ignore_missing else []) + [module, "--"] + names
    os.makedirs(os.path.dirname(target), exist_ok=True)
    out = step(cmd, env=lean_env(root, lean_path), cwd=os.path.dirname(target), cap_min=cap_min,
               stdout_path=target, capped=capped)
    if out.get("exit") == 0 and os.path.isfile(target):
        summary = read_export_summary(target)
        out.update({k: summary.get(k) for k in ("bytes", "lines", "sha256", "meta", "longest_line")})
    out["ignore_missing"] = ignore_missing
    return out


def precheck(command: list, export_path: str, theorems: list, cap_min: float = 60) -> dict:
    out = step(command + [export_path, "--theorems", ",".join(theorems), "--sha256"], cap_min=cap_min)
    result = out.get("result") or {}
    out["verdict"] = result.get("verdict")
    out["code"] = result.get("code")
    return out


def check(exe: str, pin_root: str, config: str, challenge: str, solution: str, cap_min: float = 60) -> dict:
    cmd = [exe, "--config", config, "--challenge-from-export", challenge, "--solution-from-export", solution]
    out = step(cmd, env=lean_env(pin_root, []), cwd=os.path.dirname(config), cap_min=cap_min)
    result = out.get("result") or {}
    out["verdict"] = result.get("verdict")
    out["message"] = result.get("message")
    return out


def full(pin_root: str, config: str, challenge: str, solution: str, cap_min: float = 120) -> dict:
    cmd = comparator_command(pin_root, config, challenge, solution, sandbox=False)
    out = step(cmd, env=lean_env(pin_root, []), cwd=os.path.dirname(config), cap_min=cap_min)
    text = out.get("stdout_tail", "") + " " + (out.get("says") or "")
    out["verdict"] = "accepted" if out.get("exit") == 0 else ("refused" if out.get("exit") == 1 else out.get("ending"))
    out["kernel_started"] = "Running Lean default kernel" in text
    return out


# --------------------------------------------------------------------------------------------
# The pool
# --------------------------------------------------------------------------------------------

def pool(options) -> int:
    lean_path = [p for p in open(options.lean_path_file, encoding="utf-8").read().splitlines() if p]
    modules = [m for m in open(options.modules_file, encoding="utf-8").read().splitlines() if m]
    env = lean_env(options.root, lean_path)
    exe = tool(options.root, "leanchecker")
    rows, lock = [], threading.Lock()
    covering = {m: len(covered_by(m, modules)) for m in modules}

    def one(module: str) -> None:
        row = run_measured([exe, module], env=env, cwd=os.path.dirname(options.out),
                           timeout=options.cap_min * 60)
        text = ((row.get("stdout") or "") + "\n" + (row.get("stderr") or "")).strip().splitlines()
        item = {"module": module, "exit": row.get("exit"), "wall_s": row.get("wall_s"),
                "user_s": row.get("user_s"), "peak_rss": row.get("peak_rss"), "killed": row.get("killed"),
                "says": " / ".join(text[-3:])[-400:]}
        with lock:
            rows.append(item)

    with ThreadPoolExecutor(max_workers=max(1, options.jobs)) as executor:
        list(executor.map(one, modules))
    rows.sort(key=lambda r: r["module"])
    write_json(options.out, {"modules": rows,
                             "covering_more_than_one": {m: n for m, n in covering.items() if n > 1}})
    return 0 if all(r.get("exit") == 0 for r in rows) else 1


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["pool"])
    parser.add_argument("--root", required=True)
    parser.add_argument("--lean-path-file", required=True)
    parser.add_argument("--modules-file", required=True)
    parser.add_argument("--jobs", type=int, default=4)
    parser.add_argument("--out", required=True)
    parser.add_argument("--cap-min", type=float, default=60)
    return pool(parser.parse_args())


if __name__ == "__main__":
    sys.exit(main())
