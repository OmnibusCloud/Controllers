"""The Blender the Render controller pins: its data asset, read from the controller's project file.

    python fetch_blender.py pin   <csproj> <asset id>            -> prints "<sha256> <size> <url>"
    python fetch_blender.py fetch <csproj> <asset id> <zip path> -> downloads unless the file is there
                                                                   and already matches; checks it

The project file names the asset as gh-release://<owner>/<repo>/<tag>/<file> with its SHA-256 and
its size; a file that does not match the pin stops the job (exit 3).
"""

import hashlib
import os
import re
import sys
import urllib.request


def pin(project, asset):
    with open(project, encoding="utf-8") as handle:
        text = handle.read()
    block = re.search(r'<ControllerDataAsset Include="%s">(.*?)</ControllerDataAsset>' % re.escape(asset), text, re.S)
    if block is None:
        raise SystemExit("no data asset %s in %s" % (asset, project))
    uri = re.search(r"<Uri>(.*?)</Uri>", block.group(1)).group(1).strip()
    sha = re.search(r"<Sha256>(.*?)</Sha256>", block.group(1)).group(1).strip().lower()
    size = int(re.search(r"<Size>(.*?)</Size>", block.group(1)).group(1).strip())
    owner, repo, tag, name = uri[len("gh-release://"):].split("/", 3)
    url = "https://github.com/%s/%s/releases/download/%s/%s" % (owner, repo, tag, name)
    return sha, size, url


def digest(path):
    hasher = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1 << 20), b""):
            hasher.update(chunk)
    return hasher.hexdigest()


def main():
    command, project, asset = sys.argv[1:4]
    sha, size, url = pin(project, asset)
    if command == "pin":
        print("%s %d %s" % (sha, size, url))
        return 0

    path = sys.argv[4]
    if not (os.path.exists(path) and os.path.getsize(path) == size and digest(path) == sha):
        os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
        with urllib.request.urlopen(url, timeout=600) as response, open(path, "wb") as handle:
            for chunk in iter(lambda: response.read(1 << 20), b""):
                handle.write(chunk)
    seen = digest(path)
    if seen != sha or os.path.getsize(path) != size:
        print("UNPINNED %s: %s, %d bytes (pin %s, %d bytes)" % (asset, seen, os.path.getsize(path), sha, size))
        return 3
    print("pinned %s: %s, %d bytes, %s" % (asset, seen, size, url))
    return 0


if __name__ == "__main__":
    sys.exit(main())
