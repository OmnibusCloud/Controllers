#!/usr/bin/env python3
"""The notices that travel with Mathlib's compiled files in the asset of the check profile.

    notices.py <mathlib checkout> <manifest.tsv> <out.txt>

The archive passes on compiled files of Mathlib and of the packages Mathlib is built on, as
Mathlib's cache serves them. The file this writes names each of them with its commit and its
licence, and what one of them carries of others: ProofWidgets4 embeds in its compiled modules
the JavaScript of its widgets, bundled from packages of the npm registry.

No text is written from memory. Which packages the archive holds files of is read from the
manifest; their commits are those of Mathlib's lake-manifest.json; their licence texts are the
files LICENSE of their checkouts. The npm packages are those the lock file of ProofWidgets4's
checkout gives for use and not for development; each is fetched at the address the lock gives,
held to the SHA-512 the lock gives, and the licence and notice files at its top are taken from
it. (A bundle holds what of those packages its widget uses: the list errs to the long side.) A
package without such a file is named with the licence its own description states.

The output is a function of the checkout and of this file: LF line ends, every text once.
Needs the network. Run with python3 -I.
"""

import base64
import concurrent.futures
import hashlib
import io
import json
import os
import re
import subprocess
import sys
import tarfile
import time
import urllib.request

RULE = "=" * 80
TEXT_FILE = re.compile(r"^(licen[cs]e|copying|notice|copyright)([.\-_].*)?$", re.IGNORECASE)
PACKAGES = ".lake/packages/"
WIDGETS = "proofwidgets"


class Texts:
    """The licence texts, each once, numbered in the order they are first named."""

    def __init__(self):
        self.numbers = {}
        self.texts = []

    def number(self, raw):
        text = raw.decode("utf-8", "replace").replace("\r\n", "\n").replace("\r", "\n").strip("\n") + "\n"
        if text not in self.numbers:
            self.numbers[text] = len(self.texts) + 1
            self.texts.append(text)
        return self.numbers[text]


def fetch(url):
    """The bytes at an address, tried a few times."""
    for attempt in range(5):
        try:
            with urllib.request.urlopen(url, timeout=120) as answer:
                return answer.read()
        except OSError:
            if attempt == 4:
                raise
            time.sleep(5 * (attempt + 1))


def npm_texts(package):
    """The licence and notice files at the top of an npm package, held to the lock's digest."""
    path, entry = package
    raw = fetch(entry["resolved"])
    algorithm, _dash, value = entry["integrity"].partition("-")
    if algorithm != "sha512" or base64.b64encode(hashlib.sha512(raw).digest()).decode("ascii") != value:
        raise SystemExit(f"{entry['resolved']} is not the file the lock of ProofWidgets4 names")
    found = {}
    with tarfile.open(fileobj=io.BytesIO(raw), mode="r:gz") as tar:
        for member in tar:
            parts = member.name.split("/")
            if member.isfile() and len(parts) == 2 and TEXT_FILE.match(parts[1]):
                found[parts[1]] = tar.extractfile(member).read()
    return path.split("node_modules/")[-1], entry["version"], entry.get("license", ""), entry["resolved"], [found[name] for name in sorted(found)]


def main():
    if len(sys.argv) != 4:
        print(__doc__, file=sys.stderr)
        return 64
    checkout, manifest, target = sys.argv[1:]
    with open(os.path.join(checkout, "lake-manifest.json"), encoding="utf-8") as handle:
        pinned = {package["name"]: package for package in json.load(handle)["packages"]}
    with open(manifest, encoding="utf-8") as handle:
        held = sorted({line[len(PACKAGES):].split("/")[0] for line in handle if line.startswith(PACKAGES)}, key=str.lower)
    commit = subprocess.run(["git", "-C", checkout, "rev-parse", "HEAD"], capture_output=True, text=True, check=True).stdout.strip()

    texts = Texts()
    with open(os.path.join(checkout, "LICENSE"), "rb") as handle:
        own = texts.number(handle.read())
    lines = [
        "THIRD-PARTY NOTICES",
        "Mathlib's compiled files, as the check profile of the OmnibusCloud Proof controller takes them",
        "",
        "The folder ltar holds the compiled files of Mathlib and of the packages Mathlib is built on, as",
        "Mathlib's own cache serves them for the commit below, unchanged. They are the work of the authors",
        "of those projects, each under the licence named. The texts are at the end, each once, by number.",
        "",
        "Compiled files of",
        "-----------------",
        f"Mathlib  https://github.com/leanprover-community/mathlib4 at {commit}",
        f"  Apache-2.0: text {own} (also the file LICENSE beside this one)",
    ]
    for name in held:
        package = pinned[name]
        with open(os.path.join(checkout, ".lake", "packages", name, "LICENSE"), "rb") as handle:
            raw = handle.read()
        if b"Apache License" not in raw or b"Version 2.0, January 2004" not in raw:
            raise SystemExit(f"{name}: its LICENSE is not the Apache License 2.0")
        lines += [f"{name}  {package['url']} at {package['rev']}", f"  Apache-2.0: text {texts.number(raw)}"]

    if WIDGETS in held:
        with open(os.path.join(checkout, ".lake", "packages", WIDGETS, "widget", "package-lock.json"), encoding="utf-8") as handle:
            lock = json.load(handle)["packages"]
        wanted = [(path, entry) for path, entry in lock.items()
                  if path and not entry.get("dev") and not path.split("node_modules/")[-1].startswith("@types/")]
        with concurrent.futures.ThreadPoolExecutor(8) as pool:
            packages = sorted(pool.map(npm_texts, wanted), key=lambda package: package[:2])
        lines += [
            "",
            "JavaScript inside the compiled files of proofwidgets",
            "----------------------------------------------------",
            "The widgets' scripts, as ProofWidgets4 bundles them, are texts inside its compiled modules. They",
            "are bundled from these packages of the npm registry (what its lock file gives for use; a bundle",
            "holds what of them its widget uses):",
        ]
        for name, version, licence, url, found in packages:
            stated = licence or "no licence stated in its description"
            given = "text " + ", ".join(str(texts.number(raw)) for raw in found) if found else "the package carries no licence file"
            lines += [f"{name} {version}  {url}", f"  {stated}: {given}"]

    lines += ["", "Texts", "-----"]
    for number, text in enumerate(texts.texts, 1):
        lines += ["", RULE, f"Text {number}", RULE, "", text.rstrip("\n")]
    with open(target, "w", encoding="utf-8", newline="") as handle:
        handle.write("\n".join(lines) + "\n")
    print(f"{len(held) + 1} projects, {len(texts.texts)} texts, {os.path.getsize(target)} bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
