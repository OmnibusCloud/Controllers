#!/usr/bin/env python3
"""The files of an official Lean release, listed from its archive without unpacking it.

    toolchains.py <platform> <archive.tar.zst> [<list.tsv>]

<platform> is LINUX_X64, WIN_X64 or OSX_ARM64, as pins.env names it. Prints what pins.env states
about the archive's files (LEAN_<platform>_TREE_...), and writes the list when a path is given.

The list is what the controller makes of the folder it unpacked: one line a file, sorted by
path: the path below the archive's one top folder, the size in bytes, the SHA-256 in lower-case
hex, separated by tabs, each line ended by a line feed. On Linux and macOS a file its owner may
run ends with a fourth field, x. A symbolic link is listed as a file whose contents are the text
of its target, with the fourth field l. A hard link is the file it names once more. This
program reads the archive with Python's own reader, and the controller with .NET's: two readers,
one list.

Needs the zstd program. Run with python3 -I.
"""

import collections
import hashlib
import subprocess
import sys
import tarfile


def list_of(archive, windows):
    """The lines of the list, and how many entries of each kind the archive holds."""
    lines, kinds, files, tops, longest = [], collections.Counter(), {}, set(), 0
    unpack = subprocess.Popen(["zstd", "-dc", archive], stdout=subprocess.PIPE)
    with tarfile.open(fileobj=unpack.stdout, mode="r|") as tar:
        for member in tar:
            top, _slash, path = member.name.rstrip("/").partition("/")
            tops.add(top)
            if member.isdir():
                kinds["folder"] += 1
                continue
            if not path:
                raise SystemExit("a file beside the top folder: " + member.name)
            if member.issym():
                kinds["symbolic link"] += 1
                target = member.linkname.encode("utf-8")
                size, value, mark = len(target), hashlib.sha256(target).hexdigest(), "l"
            elif member.islnk():
                kinds["hard link"] += 1
                size, value, mark = files[member.linkname]
            elif member.isfile():
                kinds["file"] += 1
                digest, size = hashlib.sha256(), 0
                source = tar.extractfile(member)
                for block in iter(lambda: source.read(1 << 20), b""):
                    digest.update(block)
                    size += len(block)
                value, mark = digest.hexdigest(), "x" if member.mode & 0o100 and not windows else ""
                files[member.name] = (size, value, mark)
            else:
                raise SystemExit(f"an entry of type {member.type!r}: {member.name}")
            lines.append((path, size, value, mark))
            longest = max(longest, len(path))
    if unpack.wait() != 0:
        raise SystemExit("zstd failed")
    if len(tops) != 1:
        raise SystemExit("more than one top folder: " + ", ".join(sorted(tops)))
    lines.sort(key=lambda line: line[0].encode("utf-8"))
    return lines, kinds, longest


def main():
    if len(sys.argv) not in (3, 4):
        print(__doc__, file=sys.stderr)
        return 64
    platform, archive = sys.argv[1], sys.argv[2]
    lines, kinds, longest = list_of(archive, platform.startswith("WIN"))
    text = "".join(f"{path}\t{size}\t{value}{chr(9) + mark if mark else ''}\n" for path, size, value, mark in lines).encode("utf-8")
    if len(sys.argv) == 4:
        with open(sys.argv[3], "wb") as handle:
            handle.write(text)
    folded = collections.Counter(path.lower() for path, _size, _value, _mark in lines)
    print(f"LEAN_{platform}_TREE_FILES={len(lines)}")
    print(f"LEAN_{platform}_TREE_BYTES={sum(line[1] for line in lines)}")
    print(f"LEAN_{platform}_TREE_LONGEST={longest}")
    print(f"LEAN_{platform}_TREE_SHA256={hashlib.sha256(text).hexdigest()}")
    print("entries: " + ", ".join(f"{count} {kind}" for kind, count in sorted(kinds.items())), file=sys.stderr)
    print(f"paths that differ only by case: {sum(1 for count in folded.values() if count > 1)}", file=sys.stderr)
    for path, _size, _value, mark in lines:
        if mark == "l":
            print("link: " + path, file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main())
