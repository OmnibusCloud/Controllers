"""Holds the object index of one set of frames to another's, bit for bit.

    python gpu_check.py --reference <folder> --candidate <folder> --out <json> [--frames 1-4]

A frame is an EXR named with its frame number (f_0001.exr, or whatever the job's blobs are saved as:
the last number in the name is the frame). Its object index is the "<layer>.Object Index.X" channel of
a multilayer file, or, for the GPU job's template (the pass sent to the output by the compositor), the
R channel of a single-layer file, whose G and B must equal R.

Equality: every pixel's float32 value has the same bits. Where they differ, the report counts the pixels,
the objects whose pixel count or box changed, and by how much.
"""

import argparse
import glob
import json
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "passes"))
import exrfile  # noqa: E402


def frames(folder):
    found = {}
    for path in glob.glob(os.path.join(folder, "**", "*.exr"), recursive=True):
        numbers = re.findall(r"(\d+)", os.path.basename(path))
        if numbers:
            found[int(numbers[-1])] = path
    return found


def index_of(path):
    channels = exrfile.read_pixels(path)
    name = exrfile.find_index(channels)
    if name is not None:
        return channels[name].astype(np.float32), {"channel": name}
    red = next((n for n in channels if n == "R" or n.endswith(".R")), None)
    if red is None:
        raise ValueError("no object index and no R channel: %s" % sorted(channels))
    prefix = red[:-1]
    values = channels[red].astype(np.float32)
    info = {"channel": red}
    for other in ("G", "B"):
        if prefix + other in channels:
            info["r_equals_" + other.lower()] = bool(np.array_equal(values, channels[prefix + other].astype(np.float32)))
    return values, info


def compare(reference, candidate):
    a, info_a = index_of(reference)
    b, info_b = index_of(candidate)
    result = {"reference": info_a, "candidate": info_b}
    if a.shape != b.shape:
        result["equal"] = False
        result["error"] = "shape %s vs %s" % (a.shape, b.shape)
        return result
    same = a.view(np.uint32) == b.view(np.uint32)
    result["equal"] = bool(same.all())
    result["pixels_differ"] = int((~same).sum())
    result["integral"] = bool(np.all(np.isfinite(b)) and np.all(b == np.floor(b)))
    if not result["equal"]:
        boxes_a = exrfile.boxes(a.astype(np.float64))
        boxes_b = exrfile.boxes(b.astype(np.float64))
        changed = {}
        for key in sorted(set(boxes_a) | set(boxes_b)):
            if key not in boxes_a or key not in boxes_b:
                changed[key] = "present in one only"
                continue
            delta_box = max(abs(p - q) for p, q in zip(boxes_a[key]["box"], boxes_b[key]["box"]))
            delta_pixels = boxes_b[key]["pixels"] - boxes_a[key]["pixels"]
            if delta_box or delta_pixels:
                changed[key] = {"box_delta": delta_box, "pixels_delta": delta_pixels}
        result["objects_changed"] = changed
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--reference", required=True)
    parser.add_argument("--candidate", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--frames")
    args = parser.parse_args()
    reference = frames(args.reference)
    candidate = frames(args.candidate)
    wanted = sorted(set(reference) & set(candidate))
    if args.frames:
        first, last = (int(v) for v in args.frames.split("-"))
        wanted = [f for f in wanted if first <= f <= last]
    report = {"frames": {}, "missing_in_candidate": sorted(set(reference) - set(candidate))[:50]}
    for frame in wanted:
        report["frames"][frame] = compare(reference[frame], candidate[frame])
    equal = [f for f, r in report["frames"].items() if r.get("equal")]
    report["compared"] = len(wanted)
    report["equal"] = len(equal)
    report["differ"] = sorted(f for f, r in report["frames"].items() if not r.get("equal"))
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("index: %d frames compared, %d bit-identical, differ: %s" % (len(wanted), len(equal), report["differ"][:20]))
    return 0 if wanted and len(equal) == len(wanted) else 1


if __name__ == "__main__":
    sys.exit(main())
