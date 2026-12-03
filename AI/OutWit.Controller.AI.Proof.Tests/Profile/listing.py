#!/usr/bin/env python3
"""What a preparation wrote outside the folder it was given.

    listing.py take <listing.json> <folder>...     list every file below the folders
    listing.py compare <listing.json> [<skip>...]  list them again and compare

A file is listed by its path with its size and the time of its last change; links are listed and not
followed. The comparison prints every file that is new or changed, and fails when there is one. A
<skip> is a path prefix, with forward slashes, that is not compared: the folder that was given, and
the folders the build server's own agent and system services write while a job runs. What is left
out is printed too, by its prefix and count, so nothing is passed over in silence.

Run with python3 -I.
"""

import json
import os
import sys


def listed(folders):
    """Every file below the folders: path with forward slashes -> [size, time]."""
    found = {}
    for folder in folders:
        for where, inner, names in os.walk(folder, onerror=None, followlinks=False):
            inner[:] = [name for name in inner if not os.path.islink(os.path.join(where, name))]
            for name in names:
                path = os.path.join(where, name)
                try:
                    state = os.lstat(path)
                except OSError:
                    continue
                found[path.replace(os.sep, "/")] = [state.st_size, state.st_mtime_ns]
    return found


def main():
    if len(sys.argv) >= 4 and sys.argv[1] == "take":
        folders = [os.path.abspath(folder) for folder in sys.argv[3:]]
        found = listed(folders)
        with open(sys.argv[2], "w", encoding="utf-8", errors="surrogatepass") as handle:
            json.dump({"folders": folders, "files": found}, handle)
        print(f"{len(found)} files below {', '.join(folders)}")
        return 0
    if len(sys.argv) < 3 or sys.argv[1] != "compare":
        print(__doc__, file=sys.stderr)
        return 64

    with open(sys.argv[2], encoding="utf-8", errors="surrogatepass") as handle:
        before = json.load(handle)
    skips = [os.path.abspath(skip).replace(os.sep, "/") for skip in sys.argv[3:]]
    after = listed(before["folders"])
    skipped, written = {}, []
    for path, state in sorted(after.items()):
        if before["files"].get(path) == state:
            continue
        prefix = next((skip for skip in skips if path == skip or path.startswith(skip.rstrip("/") + "/") or (skip.endswith("*") and path.startswith(skip[:-1]))), None)
        if prefix is None:
            written.append(path)
        else:
            skipped[prefix] = skipped.get(prefix, 0) + 1
    for prefix, count in sorted(skipped.items()):
        print(f"not compared: {count} files new or changed under {prefix}")
    for path in written:
        print(f"::error::written outside the given folder: {path} ({after[path][0]} bytes, {'changed' if path in before['files'] else 'new'})")
    print(f"{len(after)} files; {len(written)} new or changed outside the given folder")
    return 1 if written else 0


if __name__ == "__main__":
    sys.exit(main())
