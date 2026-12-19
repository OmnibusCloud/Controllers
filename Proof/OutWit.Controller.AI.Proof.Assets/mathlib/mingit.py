#!/usr/bin/env python3
"""The files of MinGit, the portable build of Git for Windows, listed from its archive without unpacking it.

    mingit.py <platform> <archive.zip> [<list.tsv>]

<platform> is WIN_X64, as pins.env names it. Prints what pins.env states about the archive's files
(GIT_<platform>_TREE_...), and writes the list when a path is given.

The list is what the controller makes of the folder it unpacked: one line a file, sorted by path:
the path, the size in bytes, the SHA-256 in lower-case hex, separated by tabs, each line ended by a
line feed. The archive has no top folder, no link and no mark of a program: it is unpacked on Windows
alone. This program reads the archive with Python's own reader, and the controller with .NET's: two
readers, one list.

Run with python3 -I.
"""

import collections
import hashlib
import sys
import zipfile


def list_of(archive):
    """The lines of the list, and the length of the longest path."""
    lines, longest = [], 0
    with zipfile.ZipFile(archive) as files:
        for member in files.infolist():
            if member.is_dir():
                continue
            if member.flag_bits & 1:
                raise SystemExit("an encrypted entry: " + member.filename)
            digest, size = hashlib.sha256(), 0
            with files.open(member) as source:
                for block in iter(lambda: source.read(1 << 20), b""):
                    digest.update(block)
                    size += len(block)
            lines.append((member.filename, size, digest.hexdigest()))
            longest = max(longest, len(member.filename))
    lines.sort(key=lambda line: line[0].encode("utf-8"))
    return lines, longest


def main():
    if len(sys.argv) not in (3, 4):
        print(__doc__, file=sys.stderr)
        return 64
    platform, archive = sys.argv[1], sys.argv[2]
    lines, longest = list_of(archive)
    folded = collections.Counter(path.lower() for path, _size, _value in lines)
    if any(count > 1 for count in folded.values()):
        raise SystemExit("two paths of the archive are one file on Windows")
    text = "".join(f"{path}\t{size}\t{value}\n" for path, size, value in lines).encode("utf-8")
    if len(sys.argv) == 4:
        with open(sys.argv[3], "wb") as handle:
            handle.write(text)
    print(f"GIT_{platform}_TREE_FILES={len(lines)}")
    print(f"GIT_{platform}_TREE_BYTES={sum(size for _path, size, _value in lines)}")
    print(f"GIT_{platform}_TREE_LONGEST={longest}")
    print(f"GIT_{platform}_TREE_SHA256={hashlib.sha256(text).hexdigest()}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
