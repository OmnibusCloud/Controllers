#!/usr/bin/env python3
"""What a preparation wrote outside the folder it was given.

    listing.py take <listing.json> <folder>...
    listing.py compare <listing.json> [given=<folder>...] [system=<folder>...]

"take" lists every file below the folders: its path with its size and the time of its last change; a
link is listed and not followed. "compare" lists them again and prints every file that is new or
changed, and fails when there is one. Not compared are:

  given    a folder the preparation may write;
  system   a folder the build server's own agent, the system's services and the programs of its image
           write while any job runs (the real home and the real temporary folder are such). A file in
           there whose path names Lean, lake, elan, Mathlib or the controller's own is compared all the
           same: what the toolchain keeps in a home (.elan, .cache/lake) has such a name.

The longest folder decides. What is left out is printed by its folder and count.

Run with python3 -I.
"""

import json
import os
import re
import sys

OURS = re.compile(r"(^|[^a-z])(lean|lake|elan|leantar|mathlib|witproof|repl|proof)([^a-z]|$)", re.IGNORECASE)


def listed(folders):
    """Every file below the folders: path with forward slashes -> [size, time]."""
    found = {}
    stack = list(folders)
    while stack:
        try:
            with os.scandir(stack.pop()) as entries:
                for entry in entries:
                    try:
                        if entry.is_dir(follow_symlinks=False) and not getattr(entry, "is_junction", bool)():
                            stack.append(entry.path)
                            continue
                        state = entry.stat(follow_symlinks=False)
                    except OSError:
                        continue
                    found[entry.path.replace(os.sep, "/")] = [state.st_size, state.st_mtime_ns]
        except OSError:
            continue
    return found


def rule(text):
    """One rule: its folder with a slash at its end, in lower case, and its kind."""
    kind, _equals, folder = text.partition("=")
    return os.path.abspath(folder).replace(os.sep, "/").rstrip("/").lower() + "/", kind


def passed_over(path, rules):
    """The folder a path is not compared by; None when it is compared."""
    seen = path.lower()
    folder, kind = max(((folder, kind) for folder, kind in rules if seen.startswith(folder)), key=lambda one: len(one[0]), default=(None, ""))
    return None if kind == "system" and OURS.search(seen[len(folder):]) else folder


def main():
    if len(sys.argv) >= 4 and sys.argv[1] == "take":
        folders = [os.path.abspath(folder) for folder in sys.argv[3:]]
        found = listed(folders)
        with open(sys.argv[2], "w", encoding="utf-8", errors="surrogatepass") as handle:
            json.dump({"folders": folders, "files": found}, handle)
        print(f"{len(found)} files below {', '.join(folders)}")
        return 0
    if len(sys.argv) < 3 or sys.argv[1] != "compare" or any(not text.startswith(("given=", "system=")) for text in sys.argv[3:]):
        print(__doc__, file=sys.stderr)
        return 64

    with open(sys.argv[2], encoding="utf-8", errors="surrogatepass") as handle:
        before = json.load(handle)
    rules = [rule(text) for text in sys.argv[3:]]
    after = listed(before["folders"])
    skipped, written = {}, []
    for path, state in sorted(after.items()):
        if before["files"].get(path) == state:
            continue
        folder = passed_over(path, rules)
        if folder is None:
            written.append(path)
        else:
            skipped[folder] = skipped.get(folder, 0) + 1
    for folder, count in sorted(skipped.items()):
        print(f"not compared: {count} files new or changed in {folder}")
    for path in written:
        print(f"::error::written outside the given folder: {path} ({after[path][0]} bytes, {'changed' if path in before['files'] else 'new'})")
    print(f"{len(after)} files; {len(written)} new or changed outside the given folder")
    return 1 if written else 0


if __name__ == "__main__":
    sys.exit(main())
