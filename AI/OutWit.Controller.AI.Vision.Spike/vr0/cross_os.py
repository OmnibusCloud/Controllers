"""The object index of the same frames on different runners, pixel by pixel, and why it differs.

    python cross_os.py <folder with vr0-report-<runner> folders> <out.json> [<markdown to append to>]

For every pair of runners and every set of frames (index.npz of each runner): the frames whose index
differs, the pixels, whether every differing pixel lies on a boundary (a 4-neighbour holds another
value), and the objects whose pixel count changes. Then the transforms each runner's Blender evaluated
for the same frames (configure-*.json, exact hex floats): which frames have an object whose location,
rotation or world matrix is not the same bits, and whether the index differs only where they do.
"""

import glob
import itertools
import json
import os
import sys

import numpy as np

CONFIGURE = {"q1": "configure-exr.json", "rle256": "configure-rle-rle256.json", "x512": "configure-rle-x512.json",
             "x1024": "configure-rle-x1024.json"}


def boundary(index, ys, xs):
    height, width = index.shape
    result = []
    for y, x in zip(ys, xs):
        value = index[y, x]
        around = [index[j, i] for j, i in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)) if 0 <= j < height and 0 <= i < width]
        result.append(any(v != value for v in around))
    return result


def load_transforms(folder, name):
    path = os.path.join(folder, CONFIGURE.get(name, ""))
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8") as handle:
        data = json.load(handle)
    return {item["frame"]: item["objects"] for item in data.get("transforms") or []}


def transform_delta(a, b):
    """Per object: which parts differ, and the largest difference of a world-matrix entry."""
    changed = {}
    for name in sorted(set(a) & set(b)):
        parts = [part for part in ("location", "rotation", "matrix") if a[name][part] != b[name][part]]
        if parts:
            delta = max(abs(float.fromhex(p) - float.fromhex(q)) for p, q in zip(a[name]["matrix"], b[name]["matrix"]))
            changed[name] = {"parts": parts, "matrix_max_abs": delta}
    return changed


def compare(folder_a, folder_b):
    index_a = np.load(os.path.join(folder_a, "index.npz"))
    index_b = np.load(os.path.join(folder_b, "index.npz"))
    sets = {}
    for key in sorted(set(index_a.files) & set(index_b.files)):
        name, frame = key.split("/")
        frame = int(frame)
        entry = sets.setdefault(name, {"frames": 0, "frames_differ": 0, "pixels_differ": 0, "max_pixels_in_a_frame": 0,
                                       "boundary_only": True, "differing_frames": {}})
        a = index_a[key]
        b = index_b[key]
        entry["frames"] += 1
        if a.shape != b.shape:
            entry["differing_frames"][frame] = "shape"
            continue
        ys, xs = np.nonzero(a != b)
        if len(ys) == 0:
            continue
        entry["frames_differ"] += 1
        entry["pixels_differ"] += int(len(ys))
        entry["max_pixels_in_a_frame"] = max(entry["max_pixels_in_a_frame"], int(len(ys)))
        on_boundary = boundary(a, ys, xs)
        entry["boundary_only"] = entry["boundary_only"] and all(on_boundary)
        entry["differing_frames"][frame] = {
            "pixels": int(len(ys)),
            "values": sorted({(int(a[y, x]), int(b[y, x])) for y, x in zip(ys, xs)})[:12],
            "on_boundary": int(sum(on_boundary)),
        }
    for name, entry in sets.items():
        transforms_a = load_transforms(folder_a, name)
        transforms_b = load_transforms(folder_b, name)
        if not transforms_a or not transforms_b:
            continue
        frames_changed = {}
        for frame in sorted(set(transforms_a) & set(transforms_b)):
            delta = transform_delta(transforms_a[frame], transforms_b[frame])
            if delta:
                frames_changed[frame] = delta
        differing = set(f for f in entry["differing_frames"])
        changed = set(frames_changed)
        entry["transforms"] = {
            "frames": len(set(transforms_a) & set(transforms_b)),
            "frames_with_a_changed_transform": len(changed),
            "objects_changed": sum(len(v) for v in frames_changed.values()),
            "parts_changed": sorted({part for v in frames_changed.values() for o in v.values() for part in o["parts"]}),
            "matrix_max_abs": max((o["matrix_max_abs"] for v in frames_changed.values() for o in v.values()), default=0.0),
            "index_differs_where_transforms_equal": sorted(differing - changed),
            "index_equal_where_transforms_differ": len(changed - differing),
            "examples": {str(f): v for f, v in list(frames_changed.items())[:3]},
        }
    return sets


def main():
    root, out = sys.argv[1:3]
    markdown = sys.argv[3] if len(sys.argv) > 3 else None
    folders = {os.path.basename(p)[len("vr0-report-"):]: p for p in sorted(glob.glob(os.path.join(root, "vr0-report-*")))
               if os.path.isfile(os.path.join(p, "index.npz"))}
    report = {"runners": sorted(folders), "pairs": {}}
    lines = ["## The object index across runners", "",
             "| pair | set | frames | frames differ | pixels differ | most in a frame | boundary only | frames with a changed transform | index differs with equal transforms |",
             "|---|---|---|---|---|---|---|---|---|"]
    for a, b in itertools.combinations(sorted(folders), 2):
        sets = compare(folders[a], folders[b])
        report["pairs"]["%s vs %s" % (a, b)] = sets
        for name, entry in sets.items():
            transforms = entry.get("transforms") or {}
            lines.append("| %s vs %s | %s | %d | %d | %d | %d | %s | %s | %s |" % (
                a, b, name, entry["frames"], entry["frames_differ"], entry["pixels_differ"], entry["max_pixels_in_a_frame"],
                entry["boundary_only"], transforms.get("frames_with_a_changed_transform", ""),
                transforms.get("index_differs_where_transforms_equal", "")))
    with open(out, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2, default=str)
    text = "\n".join(lines) + "\n"
    print(text)
    if markdown:
        with open(markdown, "a", encoding="utf-8") as handle:
            handle.write("\n" + text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
