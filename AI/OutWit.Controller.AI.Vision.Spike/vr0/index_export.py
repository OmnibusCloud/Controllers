"""Saves the object index of every frame of the given folders in one compressed file.

    python index_export.py --exr <name>=<folder> [--exr ...] --out <index.npz>

Keys are "<name>/<frame, 4 digits>", values the index as uint16 (H, W), read by the reference OpenEXR
library: the object index channel of a multilayer file, or R of the GPU job's single-layer frames.
cross_os.py compares these files between runners pixel by pixel.
"""

import argparse
import glob
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "passes"))
import exrfile  # noqa: E402


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--exr", action="append", default=[])
    parser.add_argument("--out", required=True)
    args = parser.parse_args()
    arrays = {}
    for spec in args.exr:
        name, folder = spec.split("=", 1)
        for path in sorted(glob.glob(os.path.join(folder, "f_*.exr"))):
            channels = exrfile.read_pixels(path)
            channel = exrfile.find_index(channels)
            if channel is None:
                # The GPU job's template: the index is the frame itself, in R.
                channel = next((name for name in channels if name == "R" or name.endswith(".R")), None)
            if channel is None:
                continue
            values = channels[channel]
            if not (np.all(values == np.floor(values)) and values.min() >= 0 and values.max() < 65536):
                raise SystemExit("%s: the index is not a small whole number" % path)
            frame = int(re.findall(r"(\d+)", os.path.basename(path))[-1])
            arrays["%s/%04d" % (name, frame)] = values.astype(np.uint16)
    np.savez_compressed(args.out, **arrays)
    print("index: %d frames -> %s" % (len(arrays), args.out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
