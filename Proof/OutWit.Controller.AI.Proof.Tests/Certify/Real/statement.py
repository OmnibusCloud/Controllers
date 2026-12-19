#!/usr/bin/env python3
"""A theorem's statement as each export in a folder states it, one line an export. Run with python3 -I.

    statement.py <folder> <theorem>

Every lean4export NDJSON file of the folder (plain, or zstd when its name ends in .zst; zstd decompresses it) is read
once; where it declares the theorem, its type is written out whole: constants with their universe levels, binders
with their names and kinds, applications flattened. When the comparator says a challenge's statement and a solution's
do not match, two such lines show where they part. It runs no Lean and changes nothing.
"""

import glob
import json
import os
import subprocess
import sys

sys.setrecursionlimit(100000)
NAME, LEVEL, EXPR = "in", "il", "ie"


def entries(path):
    if path.endswith(".zst"):
        process = subprocess.Popen(["zstd", "-dcq", path], stdout=subprocess.PIPE)
        stream = process.stdout
    else:
        process = None
        stream = open(path, "rb")
    try:
        for raw in stream:
            if raw.strip():
                yield json.loads(raw)
    finally:
        stream.close()
        if process is not None:
            process.wait()


def read(path, theorem):
    names, levels, exprs, found = {0: ""}, {0: None}, {}, None
    for entry in entries(path):
        if NAME in entry:
            part = entry.get("str") or entry.get("num")
            prefix = names.get(part["pre"], "?")
            leaf = part["str"] if "str" in entry else str(part["i"])
            names[entry[NAME]] = leaf if not prefix else prefix + "." + leaf
        elif LEVEL in entry:
            levels[entry[LEVEL]] = entry
        elif EXPR in entry:
            exprs[entry[EXPR]] = entry
        elif "thm" in entry and names.get(entry["thm"]["name"]) == theorem:
            found = entry["thm"]["type"]
    return names, levels, exprs, found


def level(names, levels, index):
    entry = levels.get(index)
    if entry is None:
        return "0"
    if "succ" in entry:
        return "(" + level(names, levels, entry["succ"]) + "+1)"
    for kind in ("max", "imax"):
        if kind in entry and isinstance(entry[kind], list) and len(entry[kind]) == 2:
            left, right = entry[kind]
            return f"{kind}({level(names, levels, left)},{level(names, levels, right)})"
    if "param" in entry:
        return names.get(entry["param"], "?")
    return "?"


def expr(names, levels, exprs, index):
    entry = exprs[index]
    if "bvar" in entry:
        return f"#{entry['bvar']}"
    if "sort" in entry:
        return f"Sort({level(names, levels, entry['sort'])})"
    if "const" in entry:
        part = entry["const"]
        us = ",".join(level(names, levels, u) for u in part["us"])
        return names.get(part["name"], "?") + (f".{{{us}}}" if us else "")
    if "app" in entry:
        args = []
        while "app" in entry:
            args.append(entry["app"]["arg"])
            entry = exprs[entry["app"]["fn"]]
        head = expr(names, levels, exprs, entry[EXPR])
        return "(" + " ".join([head] + [expr(names, levels, exprs, arg) for arg in reversed(args)]) + ")"
    for kind in ("lam", "forallE"):
        if kind in entry:
            part = entry[kind]
            return (f"({kind} {part['binderInfo']} {names.get(part['name'], '?')} : {expr(names, levels, exprs, part['type'])}, "
                    f"{expr(names, levels, exprs, part['body'])})")
    if "letE" in entry:
        part = entry["letE"]
        return (f"(let {names.get(part['name'], '?')} : {expr(names, levels, exprs, part['type'])} := {expr(names, levels, exprs, part['value'])}; "
                f"{expr(names, levels, exprs, part['body'])})")
    if "mdata" in entry:
        return "(mdata " + expr(names, levels, exprs, entry["mdata"]["expr"]) + ")"
    if "proj" in entry:
        part = entry["proj"]
        return f"({names.get(part['typeName'], '?')}.{part['idx']} {expr(names, levels, exprs, part['struct'])})"
    if "natVal" in entry:
        return str(entry["natVal"])
    if "strVal" in entry:
        return json.dumps(entry["strVal"])
    return "?"


def main():
    folder, theorem = sys.argv[1], sys.argv[2]
    paths = sorted(glob.glob(os.path.join(folder, "**", "*.zst"), recursive=True) + glob.glob(os.path.join(folder, "**", "*.ndjson"), recursive=True))
    seen = {}
    for path in paths:
        try:
            names, levels, exprs, found = read(path, theorem)
        except (ValueError, KeyError, OSError) as error:
            print(f"{os.path.basename(path)}: not an export ({type(error).__name__})")
            continue
        if found is None:
            continue
        text = expr(names, levels, exprs, found)
        seen.setdefault(text, []).append(f"{os.path.basename(path)} ({os.path.getsize(path)} bytes)")
    for number, (text, files) in enumerate(seen.items(), 1):
        print(f"== statement {number} of {len(seen)}, in {', '.join(files)}:")
        print(text)


if __name__ == "__main__":
    main()
