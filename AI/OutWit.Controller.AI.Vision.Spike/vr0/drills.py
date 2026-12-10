"""How far honest copies are apart across runners, against how far the drills' lies are, per measure.

    python drills.py <folder with vr0-report-<runner> folders> <out.json> [<markdown to append to>]

Every frame of every set in the runners' index.npz files. The honest pairs are the same frame from two
runners. The lies are made here from one runner's frame, the way a node that does not render honestly
could answer, keeping each row self-consistent (box and pixel count from its own mask, as the host checks):

    shift-all-1px        every object's mask moved one pixel right (the "shifted boxes" drill, masks kept consistent)
    shift-one-1px        only the smallest object moved one pixel right
    shift-one-1px-large  only the largest object moved one pixel right
    dilate-one-1px       the smallest object grown by one pixel into the background
    drop-smallest        the smallest object left out
    swap-two             the two largest objects' values swapped
    empty                no object (the "empty labels" drill)
    other-frame          the rows of another frame of the set (the "another chunk's rows" drill)

The measures, per frame (an object is a non-zero index value):

    objects_differ        objects present in one copy only
    pixels_differ         pixels whose index differs
    non_boundary          differing pixels that are not on a boundary in both copies (no 4-neighbour with another value)
    max_count_delta       the largest change of an object's pixel count
    max_box_delta         the largest change of a box coordinate (x, y, w or h), in pixels
    min_iou               the smallest IoU of an object's two masks

For a rule to tell lies from honest copies, the honest maximum must sit below every lie's minimum.
"""

import glob
import itertools
import json
import os
import sys

import numpy as np


def objects(index):
    found = {}
    for value in np.unique(index):
        if value == 0:
            continue
        ys, xs = np.nonzero(index == value)
        found[int(value)] = {"pixels": int(len(xs)),
                             "box": (int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1))}
    return found


def interior(index):
    """True where all four neighbours hold the same value (frame edges count as the same)."""
    same = np.ones(index.shape, dtype=bool)
    same[1:, :] &= index[1:, :] == index[:-1, :]
    same[:-1, :] &= index[:-1, :] == index[1:, :]
    same[:, 1:] &= index[:, 1:] == index[:, :-1]
    same[:, :-1] &= index[:, :-1] == index[:, 1:]
    return same


def measures(a, b):
    objects_a = objects(a)
    objects_b = objects(b)
    differ = a != b
    non_boundary = differ & interior(a) & interior(b)
    count_delta = 0
    box_delta = 0
    min_iou = 1.0
    for value in set(objects_a) & set(objects_b):
        count_delta = max(count_delta, abs(objects_a[value]["pixels"] - objects_b[value]["pixels"]))
        box_delta = max(box_delta, max(abs(p - q) for p, q in zip(objects_a[value]["box"], objects_b[value]["box"])))
        mask_a = a == value
        mask_b = b == value
        union = int((mask_a | mask_b).sum())
        if union:
            min_iou = min(min_iou, int((mask_a & mask_b).sum()) / union)
    return {
        "boundary": int((~interior(a)).sum()),
        "objects_differ": len(set(objects_a) ^ set(objects_b)),
        "pixels_differ": int(differ.sum()),
        "non_boundary": int(non_boundary.sum()),
        "max_count_delta": count_delta,
        "max_box_delta": box_delta,
        "min_iou": min_iou,
    }


def shifted(index, value=None):
    out = index.copy()
    if value is None:
        out[:, 1:] = index[:, :-1]
        out[:, 0] = 0
        return out
    mask = index == value
    out[mask] = 0
    moved = np.zeros_like(mask)
    moved[:, 1:] = mask[:, :-1]
    out[moved] = value
    return out


def lies(index, other):
    found = objects(index)
    result = {"empty": np.zeros_like(index), "other-frame": other}
    if found:
        smallest = min(found, key=lambda v: found[v]["pixels"])
        largest = max(found, key=lambda v: found[v]["pixels"])
        result["shift-all-1px"] = shifted(index)
        result["shift-one-1px"] = shifted(index, smallest)
        result["shift-one-1px-large"] = shifted(index, largest)
        grown = index.copy()
        mask = index == smallest
        ring = np.zeros_like(mask)
        ring[1:, :] |= mask[:-1, :]
        ring[:-1, :] |= mask[1:, :]
        ring[:, 1:] |= mask[:, :-1]
        ring[:, :-1] |= mask[:, 1:]
        grown[ring & (index == 0)] = smallest
        result["dilate-one-1px"] = grown
        dropped = index.copy()
        dropped[mask] = 0
        result["drop-smallest"] = dropped
        if len(found) > 1:
            first, second = sorted(found, key=lambda v: -found[v]["pixels"])[:2]
            swapped = index.copy()
            swapped[index == first] = second
            swapped[index == second] = first
            result["swap-two"] = swapped
    return result


# Candidate rules for "two copies agree", per frame. Each takes the measures of the pair.
RULES = {
    "exact": lambda m: m["pixels_differ"] == 0,
    "count2-box1": lambda m: m["objects_differ"] == 0 and m["max_count_delta"] <= 2 and m["max_box_delta"] <= 1,
    "iou0.95": lambda m: m["objects_differ"] == 0 and m["min_iou"] >= 0.95,
    "boundary-only": lambda m: m["objects_differ"] == 0 and m["non_boundary"] == 0,
    "flips16": lambda m: (m["objects_differ"] == 0 and m["pixels_differ"] <= 16 and m["non_boundary"] == 0
                          and m["max_count_delta"] <= 4 and m["max_box_delta"] <= 1),
    "flips16-box0": lambda m: (m["objects_differ"] == 0 and m["pixels_differ"] <= 16 and m["non_boundary"] == 0
                               and m["max_count_delta"] <= 4 and m["max_box_delta"] == 0),
    "flips8": lambda m: (m["objects_differ"] == 0 and m["pixels_differ"] <= 8 and m["non_boundary"] == 0
                         and m["max_count_delta"] <= 2 and m["max_box_delta"] <= 1),
    "flips4": lambda m: (m["objects_differ"] == 0 and m["pixels_differ"] <= 4 and m["non_boundary"] == 0
                         and m["max_count_delta"] <= 2 and m["max_box_delta"] <= 1),
    "flips-boundary": lambda m: (m["objects_differ"] == 0 and m["pixels_differ"] <= max(4, m["boundary"] // 1000)
                                 and m["non_boundary"] == 0 and m["max_count_delta"] <= 2 and m["max_box_delta"] <= 1),
}


def worst(items, key, largest=True):
    values = [item[key] for item in items]
    if not values:
        return None
    return max(values) if largest else min(values)


def main():
    root, out = sys.argv[1:3]
    markdown = sys.argv[3] if len(sys.argv) > 3 else None
    folders = {os.path.basename(p)[len("vr0-report-"):]: p for p in sorted(glob.glob(os.path.join(root, "vr0-report-*")))
               if os.path.isfile(os.path.join(p, "index.npz"))}
    if not folders:
        print("drills: no index.npz")
        return 0
    loaded = {name: np.load(os.path.join(path, "index.npz")) for name, path in folders.items()}

    honest = []
    for a, b in itertools.combinations(sorted(loaded), 2):
        for key in sorted(set(loaded[a].files) & set(loaded[b].files)):
            item = measures(loaded[a][key], loaded[b][key])
            item.update({"pair": "%s vs %s" % (a, b), "frame": key})
            honest.append(item)

    first = loaded[sorted(loaded)[0]]
    keys = sorted(first.files)
    lied = {}
    for position, key in enumerate(keys):
        name = key.split("/")[0]
        same_set = [k for k in keys if k.split("/")[0] == name and k != key]
        other = first[same_set[(position * 7) % len(same_set)]] if same_set else np.zeros_like(first[key])
        index = first[key]
        for lie, lied_index in lies(index, other).items():
            item = measures(index, lied_index)
            item["frame"] = key
            lied.setdefault(lie, []).append(item)

    names = ["objects_differ", "pixels_differ", "non_boundary", "max_count_delta", "max_box_delta", "min_iou"]
    table = {"honest": {n: worst(honest, n, n != "min_iou") for n in names},
             "honest_frames": len(honest),
             "honest_frames_differ": sum(1 for item in honest if item["pixels_differ"] > 0)}
    for lie, items in lied.items():
        table[lie] = {n: worst(items, n, n == "min_iou") for n in names}
        table[lie]["frames"] = len(items)
        table[lie]["frames_identical"] = sum(1 for item in items if item["pixels_differ"] == 0)
    rules = {"honest_rejected": {name: sum(1 for item in honest if not rule(item)) for name, rule in RULES.items()}}
    for lie, items in lied.items():
        rules[lie + "_accepted"] = {name: sum(1 for item in items if rule(item)) for name, rule in RULES.items()}
    with open(out, "w", encoding="utf-8") as handle:
        json.dump({"table": table, "rules": rules, "honest_differing": [h for h in honest if h["pixels_differ"]]}, handle, indent=2)

    lines = ["## Honest copies against the drills' lies", "",
             "Honest: the largest value over every frame compared between runners. A lie: its smallest value over every frame (largest for IoU).", "",
             "| | frames | objects differ | pixels differ | non-boundary pixels | count delta | box delta | IoU |",
             "|---|---|---|---|---|---|---|---|"]
    row = table["honest"]
    lines.append("| honest (max) | %d (%d differ) | %s | %s | %s | %s | %s | %.4f |" % (
        table["honest_frames"], table["honest_frames_differ"], row["objects_differ"], row["pixels_differ"],
        row["non_boundary"], row["max_count_delta"], row["max_box_delta"], row["min_iou"]))
    for lie in lied:
        row = table[lie]
        lines.append("| %s (min; %d of %d frames unchanged) | %d | %s | %s | %s | %s | %s | %.4f |" % (
            lie, row["frames_identical"], row["frames"], row["frames"], row["objects_differ"], row["pixels_differ"],
            row["non_boundary"], row["max_count_delta"], row["max_box_delta"], row["min_iou"]))
    lines += ["", "Frames each rule gets wrong: honest pairs it calls a disagreement, lies it calls an agreement.", "",
              "| | frames | " + " | ".join(RULES) + " |", "|---|---|" + "---|" * len(RULES)]
    lines.append("| honest pairs rejected | %d | %s |" % (len(honest), " | ".join(str(rules["honest_rejected"][n]) for n in RULES)))
    for lie, items in lied.items():
        lines.append("| %s accepted | %d | %s |" % (lie, len(items), " | ".join(str(rules[lie + "_accepted"][n]) for n in RULES)))
    text = "\n".join(lines) + "\n"
    print(text)
    if markdown:
        with open(markdown, "a", encoding="utf-8") as handle:
            handle.write("\n" + text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
