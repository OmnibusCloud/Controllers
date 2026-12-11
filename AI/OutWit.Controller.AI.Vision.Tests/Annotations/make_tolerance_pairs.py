"""The vectors of the tolerance comparison: pairs of render-annotations/1 rows and what Render's
annotations.compare_rows says of each.

    python make_tolerance_pairs.py [--check]

Writes Fixtures/tolerance-pairs.jsonl beside this script: one JSON line a pair,
{"name": ..., "a": <row line>, "b": <row line>, "python": <compare_rows' result>}, each row line written as
Render writes one (its keys in order, compact, its label digest recomputed by annotations.frame_digest).
With --check it writes nothing and exits 1 when the committed file is not what this script writes now
(the C# tests hold VisionRowComparison to the committed file; this holds the file to Python).

The pairs:

- the three platforms' renders of frame 1 of Render's rig (Render's Fixtures/golden.json), each pair;
- the real pairs: Render's rows of frames 5 and 33 of its Blender workflow's 22-object rig at 256x256, as
  Linux, Windows and macOS wrote them (Render's Fixtures/cross-platform-rows.jsonl), each pair: Linux and
  Windows equal, macOS one pixel apart on a boundary, within the tolerance. Each row is taken as Render
  wrote it: the line Python writes back is that line, and its digest is the one Python computes;
- crafted from the Linux render's object index, each changed so that one clause of the rule breaks and
  no other (a search over changes of pixels on object boundaries, in a fixed order), and the changes
  within the rule (one pixel; exactly as many pixels as the limit allows);
- the same labels with another image (equal digests), another status, another size, an object missing,
  an object added;
- a frame of thin stripes whose boundary pixels raise the limit above 4 (boundary pixels / 1000), with a
  change at the limit and one past it.

Render's annotations.py is imported from its tests (Render/OutWit.Controller.Render.Tests/Annotations);
numpy and pycocotools 2.0.11 do the masks.
"""

import argparse
import hashlib
import itertools
import json
import os
import sys

import numpy as np
from pycocotools import mask as coco_mask

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
RENDER = os.path.join(ROOT, "Render", "OutWit.Controller.Render.Tests", "Annotations")
sys.path.insert(0, RENDER)
import annotations  # noqa: E402

OUTPUT = os.path.join(HERE, "Fixtures", "tolerance-pairs.jsonl")
CLAUSES = ("objects", "pixels", "boundary", "count", "box")


def full_row(frame, labels, status="ok", image="a"):
    """A row as Render writes it for an object index (height x width, 0 the background)."""
    height, width = labels.shape
    objects = []
    if status == "ok":
        for value in sorted(set(np.unique(labels).tolist()) - {0}):
            mask = labels == value
            rle = coco_mask.encode(np.asfortranarray(mask.astype(np.uint8)))
            objects.append({
                "pass_index": int(value),
                "pixels": int(mask.sum()),
                "box": [int(round(x)) for x in coco_mask.toBbox(rle).tolist()],
                "rle": rle["counts"].decode("ascii"),
            })
    background = int((labels == 0).sum()) if status == "ok" else 0
    values = (([0] if background else []) + [item["pass_index"] for item in objects]) if status == "ok" else []
    row = {
        "schema": annotations.SCHEMA,
        "frame": frame,
        "width": width,
        "height": height,
        "status": status,
        "layer": "ViewLayer",
        "image": annotations.entry_name(frame) if status == "ok" else None,
        "image_sha256": hashlib.sha256(("%s-%d" % (image, frame)).encode("ascii")).hexdigest() if status == "ok" else None,
        "index": {"integral": True, "values": values, "background_pixels": background},
        "objects": objects,
    }
    row["label_digest"] = annotations.frame_digest(row)
    return row


def line(row):
    return json.dumps(row, separators=(",", ":"))


def measures(a, b):
    """compare_rows' measures straight from two label images: the search's fast path."""
    differ = a != b
    boundary_a = annotations.boundary(a)
    boundary_b = annotations.boundary(b)
    limit = max(4, int(min(boundary_a.sum(), boundary_b.sum())) // 1000)
    values_a = set(np.unique(a).tolist()) - {0}
    values_b = set(np.unique(b).tolist()) - {0}
    count_delta = 0
    box_delta = 0
    for value in values_a & values_b:
        mask_a = a == value
        mask_b = b == value
        count_delta = max(count_delta, abs(int(mask_a.sum()) - int(mask_b.sum())))
        box_delta = max(box_delta, max(abs(x - y) for x, y in zip(box(mask_a), box(mask_b))))
    broken = set()
    if values_a ^ values_b:
        broken.add("objects")
    if int(differ.sum()) > limit:
        broken.add("pixels")
    if int((differ & ~(boundary_a & boundary_b)).sum()) > 0:
        broken.add("boundary")
    if count_delta > 2:
        broken.add("count")
    if box_delta > 1:
        broken.add("box")
    return broken, int(differ.sum()), limit


def box(mask):
    ys, xs = np.nonzero(mask)
    return [int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)]


def changed(labels, changes):
    result = labels.copy()
    for (y, x), value in changes:
        result[y, x] = value
    return result


def boundary_changes(labels):
    """Every change of one boundary pixel to the label of a 4-neighbour, in a fixed order."""
    height, width = labels.shape
    edge = annotations.boundary(labels)
    changes = []
    for y in range(height):
        for x in range(width):
            if not edge[y, x]:
                continue
            seen = set()
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = y + dy, x + dx
                if 0 <= ny < height and 0 <= nx < width and labels[ny, nx] != labels[y, x] and labels[ny, nx] not in seen:
                    seen.add(int(labels[ny, nx]))
                    changes.append(((y, x), int(labels[ny, nx])))
    return changes


def first(labels, candidates, size, want):
    """The first set of `size` changes, in a fixed order, whose broken clauses are `want` exactly and
    whose changed pixels are distinct."""
    for combination in itertools.combinations(candidates, size):
        pixels = [where for where, _ in combination]
        if len(set(pixels)) != size:
            continue
        broken, _, _ = measures(labels, changed(labels, combination))
        if broken == want:
            return list(combination)
    return None


def greedy(labels, candidates, size, want):
    """Changes taken one by one, in a fixed order, while the set breaks no clause, until `size` of them
    break `want` exactly (the tolerance when it is empty)."""
    taken = []
    for change in candidates:
        if any(change[0] == where for where, _ in taken):
            continue
        trial = taken + [change]
        broken, differ, _ = measures(labels, changed(labels, trial))
        if differ != len(trial):
            continue
        if len(trial) < size and not broken:
            taken = trial
        elif len(trial) == size and broken == want:
            return trial
    return None


def stripes(height, width):
    """Vertical stripes two pixels wide, three objects in turn, the background between: nearly every
    pixel is on a boundary."""
    labels = np.zeros((height, width), dtype=np.int32)
    for x in range(width):
        band = (x // 2) % 4
        if band:
            labels[:, x] = band
    return labels


def cross_platform_rows():
    """Render's real rows of two frames from three platforms, by (frame, platform), each held to its line."""
    rows = {}
    with open(os.path.join(RENDER, "Fixtures", "cross-platform-rows.jsonl"), encoding="utf-8") as handle:
        for text in handle.read().splitlines():
            if not text:
                continue
            item = json.loads(text)
            row = json.loads(item["row"])
            if line(row) != item["row"] or annotations.frame_digest(row) != row["label_digest"]:
                raise SystemExit("the %s row of frame %d is not written back as Render wrote it" % (item["platform"], item["frame"]))
            rows[(item["frame"], item["platform"])] = row
    return rows


def pairs():
    golden = {item["file"]: item for item in json.load(open(os.path.join(RENDER, "Fixtures", "golden.json"), encoding="utf-8"))}
    platforms = {name: golden["rig-64-%s.exr" % name]["row"] for name in ("linux", "windows", "macos")}
    labels = {name: annotations.label_image(row) for name, row in platforms.items()}
    rows = {name: full_row(row["frame"], labels[name], image=name) for name, row in platforms.items()}
    for name, row in rows.items():
        if row["label_digest"] != platforms[name]["label_digest"]:
            raise SystemExit("the %s row rebuilt from its masks does not give the golden digest" % name)

    result = []
    for a, b in itertools.combinations(("linux", "windows", "macos"), 2):
        result.append(("platforms-%s-%s" % (a, b), rows[a], rows[b]))

    real = cross_platform_rows()
    for frame in sorted({frame for frame, _ in real}):
        for a, b in itertools.combinations(("linux", "windows", "macos"), 2):
            result.append(("real-frame-%d-%s-%s" % (frame, a, b), real[(frame, a)], real[(frame, b)]))

    base = labels["linux"]
    frame = rows["linux"]["frame"]
    candidates = boundary_changes(base)
    to_background = [change for change in candidates if change[1] == 0]

    one = first(base, candidates, 1, set())
    result.append(("tolerance-one-pixel", rows["linux"], full_row(frame, changed(base, one))))
    four = greedy(base, candidates, 4, set())
    result.append(("tolerance-at-the-limit", rows["linux"], full_row(frame, changed(base, four))))
    five = greedy(base, candidates, 5, {"pixels"})
    result.append(("clause-pixels-past-the-limit", rows["linux"], full_row(frame, changed(base, five))))

    height, width = base.shape
    interior = [((y, x), 0) for y in range(height) for x in range(width)
                if base[y, x] != 0 and not annotations.boundary(base)[y, x]]
    off = first(base, interior, 1, {"boundary"})
    result.append(("clause-boundary-in-one-copy", rows["linux"], full_row(frame, changed(base, off))))
    block = None
    for (y, x), _ in interior:
        if 1 <= y < height - 1 and 1 <= x < width - 1 and (base[y - 1:y + 2, x - 1:x + 2] == base[y, x]).all():
            block = [((y + dy, x + dx), 0) for dy in (-1, 0, 1) for dx in (-1, 0, 1)]
            break
    result.append(("clause-boundary-in-neither-copy", rows["linux"], full_row(frame, changed(base, block))))

    count = first(base, to_background[:40], 3, {"count"})
    result.append(("clause-count", rows["linux"], full_row(frame, changed(base, count))))
    box_change = first(base, candidates, 1, {"box"}) or first(base, candidates[:120], 2, {"box"})
    result.append(("clause-box", rows["linux"], full_row(frame, changed(base, box_change))))

    smallest = min((int((base == value).sum()), value) for value in set(np.unique(base).tolist()) - {0})[1]
    missing = base.copy()
    missing[missing == smallest] = 0
    result.append(("clause-objects-missing", rows["linux"], full_row(frame, missing)))
    added = changed(base, [(candidates[0][0], 30)])
    result.append(("clause-objects-added", rows["linux"], full_row(frame, added)))

    result.append(("digest-another-image", rows["linux"], full_row(frame, base, image="another")))
    result.append(("status-differs", rows["linux"], full_row(frame, base, status="labels_too_large")))
    result.append(("size-differs", rows["linux"], full_row(frame, base[:, :63])))

    wide = stripes(128, 128)
    wide_row = full_row(7, wide)
    wide_candidates = boundary_changes(wide)
    _, _, limit = measures(wide, wide)
    at_limit = greedy(wide, wide_candidates, limit, set())
    result.append(("stripes-at-the-limit", wide_row, full_row(7, changed(wide, at_limit))))
    past_limit = greedy(wide, wide_candidates, limit + 1, {"pixels"})
    result.append(("stripes-past-the-limit", wide_row, full_row(7, changed(wide, past_limit))))
    return result


def written():
    text = []
    for name, a, b in pairs():
        python = annotations.compare_rows(a, b)
        text.append(json.dumps({"name": name, "a": line(a), "b": line(b), "python": python}, separators=(",", ":"), sort_keys=False))
    return ("\n".join(text) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()

    data = written()
    if args.check:
        with open(OUTPUT, "rb") as handle:
            committed = handle.read()
        if committed != data:
            print("Fixtures/tolerance-pairs.jsonl is not what make_tolerance_pairs.py writes with this numpy and pycocotools")
            return 1
        print("tolerance-pairs.jsonl: %d pairs, as Python writes them" % data.count(b"\n"))
        return 0

    os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
    with open(OUTPUT, "wb") as handle:
        handle.write(data)
    for item in (json.loads(text) for text in data.decode("utf-8").splitlines()):
        print("%-36s %s" % (item["name"], json.dumps(item["python"])))
    return 0


if __name__ == "__main__":
    sys.exit(main())
