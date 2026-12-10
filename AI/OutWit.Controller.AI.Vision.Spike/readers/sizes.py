"""What each reader adds to a deployment, in bytes.

    python sizes.py <published folder> <native shim> <out.json>

- In the program published for this runner's platform: the files each reader brings.
- In the NuGet cache: Magick.NET's native libraries for every platform it ships.
"""

import glob
import json
import os
import sys


def size_of(paths):
    return sum(os.path.getsize(path) for path in paths if os.path.isfile(path))


def listing(paths):
    return {os.path.basename(path): os.path.getsize(path) for path in paths if os.path.isfile(path)}


def main():
    published, native, out = sys.argv[1:4]
    files = [os.path.join(published, name) for name in os.listdir(published)]
    managed = [path for path in files if os.path.basename(path).startswith("TinyEXR.NET")]
    magick = [path for path in files if os.path.basename(path).lower().startswith("magick.")]
    runtimes = glob.glob(os.path.join(published, "runtimes", "**", "*"), recursive=True)
    magick += [path for path in runtimes if "magick" in os.path.basename(path).lower()]

    result = {
        "published": {
            "tinyexr-net-managed": {"bytes": size_of(managed), "files": listing(managed)},
            "tinyexr-native": {"bytes": os.path.getsize(native), "files": {os.path.basename(native): os.path.getsize(native)}},
            "magick-net": {"bytes": size_of(magick), "files": listing(magick)},
        },
        "magick_package_natives": {},
    }

    cache = os.environ.get("NUGET_PACKAGES") or os.path.join(os.path.expanduser("~"), ".nuget", "packages")
    for folder in glob.glob(os.path.join(cache, "magick.net-q16-hdri-anycpu", "*", "runtimes", "*", "native")):
        rid = os.path.basename(os.path.dirname(folder))
        natives = glob.glob(os.path.join(folder, "*"))
        result["magick_package_natives"][rid] = {"bytes": size_of(natives), "files": listing(natives)}

    with open(out, "w", encoding="utf-8") as handle:
        json.dump(result, handle, indent=2)
    print(json.dumps({key: value["bytes"] for key, value in result["published"].items()}))


if __name__ == "__main__":
    main()
