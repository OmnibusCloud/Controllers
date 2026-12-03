#!/usr/bin/env python3
"""The manifest of the check profile's environment: the files Lean reads.

    manifest.py make <folder> <manifest.tsv>     write the manifest of an unpacked environment
    manifest.py hold <folder> <manifest.tsv>     hold an unpacked environment to a manifest
    manifest.py facts <manifest.tsv>             print what pins.env states about a manifest

One line a file, sorted by path: its path below the folder with forward slashes, its size in
bytes and its SHA-256 in lower-case hex, separated by tabs, each line ended by a line feed.
The files are those Lean reads of a compiled module, five of each: .olean, .olean.server and
.olean.private, and the code its interpreter runs, .ir with its signatures in .ir.sig (without the
second Lean takes no notice of the first, and what a module registers when it is loaded fails), under
a library folder (.lake/build/lib/lean of Mathlib and of each of its packages). What the archives
hold beside them (the language server's .ilean, the C files, Lake's traces and hashes) is not read
when a file is checked and is not listed.

The profile's identity is the SHA-256 of these bytes. Run with python3 -I.
"""

import concurrent.futures
import hashlib
import os
import sys
import time

KINDS = (("olean_server", (".olean.server",)), ("olean_private", (".olean.private",)), ("olean", (".olean",)), ("ir", (".ir", ".ir.sig")))
LIBRARY = "/build/lib/lean/"


def kind_of(path):
    """The kind of a file Lean reads, or None."""
    if LIBRARY not in "/" + path:
        return None
    for kind, suffixes in KINDS:
        if path.endswith(suffixes):
            return kind
    return None


def digest(path):
    with open(path, "rb") as handle:
        return hashlib.file_digest(handle, "sha256").hexdigest() if hasattr(hashlib, "file_digest") else slow_digest(handle)


def slow_digest(handle):
    value = hashlib.sha256()
    for block in iter(lambda: handle.read(1 << 20), b""):
        value.update(block)
    return value.hexdigest()


def files_of(folder):
    """Every file below a folder: its path with forward slashes, its size; a link is an error."""
    found = []
    stack = [folder]
    while stack:
        with os.scandir(stack.pop()) as entries:
            for entry in entries:
                if entry.is_symlink():
                    raise SystemExit("a link in the unpacked environment: " + entry.path)
                if entry.is_dir(follow_symlinks=False):
                    stack.append(entry.path)
                else:
                    relative = os.path.relpath(entry.path, folder).replace(os.sep, "/")
                    found.append((relative, entry.stat(follow_symlinks=False).st_size))
    return found


def lines_of(folder):
    """The manifest's lines of an unpacked environment, and the figures of everything in it."""
    files = files_of(folder)
    read = sorted(((path, size) for path, size in files if kind_of(path)), key=lambda file: file[0].encode("utf-8"))
    with concurrent.futures.ThreadPoolExecutor(os.cpu_count() or 1) as pool:
        digests = list(pool.map(lambda file: digest(os.path.join(folder, *file[0].split("/"))), read))
    lines = [f"{path}\t{size}\t{value}\n" for (path, size), value in zip(read, digests)]
    return lines, {"UNPACKED_BYTES": sum(size for _path, size in files), "UNPACKED_FILES": len(files), "UNPACKED_LONGEST": max((len(path) for path, _size in files), default=0)}


def facts(lines):
    """What pins.env states about a manifest, by name."""
    rows = [line.rstrip("\n").split("\t") for line in lines]
    values = {
        "MANIFEST_SHA256": hashlib.sha256("".join(lines).encode("utf-8")).hexdigest(),
        "MANIFEST_FILES": len(rows),
        "MANIFEST_BYTES": sum(int(row[1]) for row in rows),
        "MANIFEST_LONGEST": max((len(row[0]) for row in rows), default=0),
    }
    for kind, _suffixes in KINDS:
        own = "".join(line for line, row in zip(lines, rows) if kind_of(row[0]) == kind)
        values[f"MANIFEST_{kind.upper()}_SHA256"] = hashlib.sha256(own.encode("utf-8")).hexdigest()
    return values


def main():
    if len(sys.argv) == 3 and sys.argv[1] == "facts":
        with open(sys.argv[2], encoding="utf-8", newline="") as handle:
            for name, value in facts(handle.readlines()).items():
                print(f"{name}={value}")
        return 0
    if len(sys.argv) != 4 or sys.argv[1] not in ("make", "hold"):
        print(__doc__, file=sys.stderr)
        return 64

    folder, manifest = os.path.abspath(sys.argv[2]), sys.argv[3]
    started = time.monotonic()
    lines, everything = lines_of(folder)
    seconds = time.monotonic() - started
    if sys.argv[1] == "make":
        with open(manifest, "w", encoding="utf-8", newline="") as handle:
            handle.writelines(lines)
        for name, value in facts(lines).items():
            print(f"{name}={value}")
        for name, value in everything.items():
            print(f"{name}={value}")
        print(f"hashed in {seconds:.1f} s", file=sys.stderr)
        return 0

    with open(manifest, encoding="utf-8", newline="") as handle:
        listed = handle.readlines()
    missing, other = sorted(set(listed) - set(lines)), sorted(set(lines) - set(listed))
    for line in missing[:20]:
        print("listed, and not so on this machine: " + line.rstrip("\n"))
    for line in other[:20]:
        print("on this machine, and not so listed: " + line.rstrip("\n"))
    print(f"{len(lines)} files read in {seconds:.1f} s; {len(missing)} listed and not found so, {len(other)} found and not listed so; {everything['UNPACKED_BYTES']} bytes unpacked in all")
    return 0 if listed == lines else 1


if __name__ == "__main__":
    sys.exit(main())
