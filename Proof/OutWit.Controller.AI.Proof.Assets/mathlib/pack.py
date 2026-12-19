#!/usr/bin/env python3
"""The asset of the check profile: Mathlib's compiled files in one archive.

    pack.py <ltar-dir> <manifest.tsv> <LICENSE> <THIRD-PARTY-NOTICES.txt> <out.tar>

The archive is a plain tar of:

    LICENSE                   Mathlib's licence
    THIRD-PARTY-NOTICES.txt   Mathlib and its packages, and what the packages carry of others
    ltar/<key>.ltar           every file of Mathlib's cache for the commit, as the cache serves it
    manifest.tsv              the files Lean reads once those are unpacked, each with its size and
                              its SHA-256 (manifest.py)

in the order of their names, every entry a plain file with the mode 0644, the owner and the
group 0 without names, and the time 1980-01-01: the same files give the same bytes on every
machine. Nothing is compressed again (the .ltar files are compressed by their own means). The
headers are written here, field by field, so that no tar program's version has a say in them.

Run with python3 -I.
"""

import hashlib
import os
import shutil
import sys

BLOCK = 512
TIME = 315532800  # 1980-01-01T00:00:00Z


def header(name, size):
    """The ustar header of a plain file."""
    encoded = name.encode("ascii")
    if len(encoded) > 100:
        raise SystemExit("a name too long for the header: " + name)
    fields = [
        encoded.ljust(100, b"\0"), b"0000644\0", b"0000000\0", b"0000000\0", b"%011o\0" % size, b"%011o\0" % TIME,
        b" " * 8, b"0", b"\0" * 100, b"ustar\0", b"00", b"\0" * 32, b"\0" * 32, b"0000000\0", b"0000000\0", b"\0" * 155, b"\0" * 12,
    ]
    block = b"".join(fields)
    if len(block) != BLOCK:
        raise SystemExit("a header of %d bytes" % len(block))
    return block[:148] + b"%06o\0 " % sum(block) + block[156:]


def main():
    if len(sys.argv) != 6:
        print(__doc__, file=sys.stderr)
        return 64
    folder, manifest, licence, notices, target = sys.argv[1:]
    entries = {"LICENSE": licence, "THIRD-PARTY-NOTICES.txt": notices, "manifest.tsv": manifest}
    ltars = [name for name in os.listdir(folder) if name.endswith(".ltar")]
    for name in ltars:
        entries["ltar/" + name] = os.path.join(folder, name)

    with open(target, "wb") as archive:
        for name in sorted(entries, key=lambda entry: entry.encode("ascii")):
            size = os.path.getsize(entries[name])
            archive.write(header(name, size))
            with open(entries[name], "rb") as source:
                shutil.copyfileobj(source, archive, 1 << 20)
            archive.write(b"\0" * (-size % BLOCK))
        archive.write(b"\0" * (2 * BLOCK))

    digest = hashlib.sha256()
    with open(target, "rb") as archive:
        for block in iter(lambda: archive.read(1 << 20), b""):
            digest.update(block)
    print(f"LTAR_FILES={len(ltars)}")
    print(f"LTAR_BYTES={sum(os.path.getsize(os.path.join(folder, name)) for name in ltars)}")
    print(f"ASSET_SHA256={digest.hexdigest()}")
    print(f"ASSET_BYTES={os.path.getsize(target)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
