"""Fetches the tinyexr 1.0.13 sources the shim is built from, each held to its SHA-256.

    python fetch_tinyexr.py <destination folder>

A file whose hash is not the pinned one stops the build before anything is compiled.
"""

import hashlib
import os
import sys
import urllib.request

COMMIT = "4946b5d92e13bcc8102ac2c8efd129596a90bf75"  # tag v1.0.13
BASE = "https://raw.githubusercontent.com/syoyo/tinyexr/" + COMMIT + "/"

PINS = {
    "tinyexr.h": "56e041e8ca7e76748d1730790b11c5f5daa5fe03c18cf371ded1e672bec49dbb",
    "exr_reader.hh": "9e0bfef0487b9c3082165b2a637c75ef91d9fcc4aa55a5f32eb97f77db19f99b",
    "streamreader.hh": "81f2d1502930ca9ca9957e7607c2a7924d3ef2fe4b08b1a4001245dc6d3fefb6",
    "LICENSE": "b90388aaadc2b6f77a5c01278697a2a0539eab471a3befc6a081728becdc3390",
    "deps/miniz/miniz.c": "8756860e8ab4d8c6942e12496b8081cfd291442cdbc6d13dba4b993905128872",
    "deps/miniz/miniz.h": "295d1a0041aea09609598c0f1f35c1977ca05ad662acbadcfdaac44c140af37b",
    "deps/miniz/LICENSE": "0115478d567121238cf6cc1c0c361926cf07a49d9e4c9e66da97fac6a01646b3",
}


def main():
    destination = sys.argv[1]
    for name, pin in PINS.items():
        with urllib.request.urlopen(BASE + name, timeout=60) as response:
            data = response.read()
        seen = hashlib.sha256(data).hexdigest()
        if seen != pin:
            print("UNPINNED %s: %s (pin %s)" % (name, seen, pin))
            return 3
        path = os.path.join(destination, *name.split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as handle:
            handle.write(data)
        print("fetched %s %s" % (name, seen))
    return 0


if __name__ == "__main__":
    sys.exit(main())
