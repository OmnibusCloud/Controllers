"""The masks of the RLE comparison, and what pycocotools makes of each.

    python rle_masks.py --exr <name>=<folder> [--exr ...] --synthetic <folder> --expected <out.jsonl>

- Real masks: every non-zero object index value of every frame in the given folders (the object index
  channel read by the reference OpenEXR library), one binary mask per value.
- Synthetic masks, written to <folder> for the C# side (manifest.json, raw files): empty, full, one pixel
  at the corners, borders, holes, checkerboards, many components, odd and degenerate sizes, long runs,
  random shapes; and index images with many values (up to 4,096 objects, values up to 32,767).

For each mask: pycocotools' compressed RLE string (mask.encode on the Fortran-ordered mask), its area
(mask.area) and box (mask.toBbox), and the box and pixel count numpy reads from the mask itself.
"""

import argparse
import glob
import json
import os
import sys

import numpy as np
from pycocotools import mask as coco_mask

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "passes"))
import exrfile  # noqa: E402

RANDOM_MASKS = 200
SEED = 20261210


def encode(binary):
    """pycocotools on one binary mask (H, W): counts string, area, box; and numpy's box and count."""
    fortran = np.asfortranarray(binary.astype(np.uint8))
    rle = coco_mask.encode(fortran)
    counts = rle["counts"]
    counts = counts.decode("ascii") if isinstance(counts, bytes) else counts
    area = int(coco_mask.area(rle))
    box = [int(round(v)) for v in coco_mask.toBbox(rle).tolist()]
    ys, xs = np.nonzero(binary)
    if len(xs) == 0:
        numpy_box = [0, 0, 0, 0]
    else:
        numpy_box = [int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)]
    return {"counts": counts, "pixels": area, "box": box, "numpy_box": numpy_box, "numpy_pixels": int(len(xs)),
            "size": [int(v) for v in rle["size"]]}


def index_objects(index):
    objects = []
    for value in np.unique(index):
        if value == 0:
            continue
        item = encode(index == value)
        item["value"] = int(value) if float(value).is_integer() else float(value)
        objects.append(item)
    return objects


def blobs(rng, height, width, count, shapes=("rect", "ellipse")):
    """A union of random rectangles and ellipses: masks with holes between them and several components."""
    mask = np.zeros((height, width), dtype=bool)
    yy, xx = np.mgrid[0:height, 0:width]
    for _ in range(count):
        kind = shapes[int(rng.integers(len(shapes)))]
        cy, cx = rng.integers(height), rng.integers(width)
        ry, rx = 1 + rng.integers(max(1, height // 4)), 1 + rng.integers(max(1, width // 4))
        if kind == "rect":
            mask[max(0, cy - ry):cy + ry, max(0, cx - rx):cx + rx] = True
        else:
            mask |= ((yy - cy) / ry) ** 2 + ((xx - cx) / rx) ** 2 <= 1.0
    return mask


def synthetic_cases(rng):
    cases = []

    def mask(name, values):
        cases.append((name, "mask", np.asarray(values, dtype=np.uint8)))

    def index(name, values):
        cases.append((name, "index", np.asarray(values, dtype=np.float32)))

    size = 64
    zero = np.zeros((size, size), dtype=np.uint8)
    yy, xx = np.mgrid[0:size, 0:size]
    radius = np.hypot(yy - 31.5, xx - 31.5)

    mask("empty-64", zero)
    mask("full-64", np.ones((size, size)))
    for y, x in ((0, 0), (0, 63), (63, 0), (63, 63), (17, 31)):
        one = zero.copy()
        one[y, x] = 1
        mask("pixel-%d-%d" % (y, x), one)
    for name, region in (("top-row", (slice(0, 1), slice(None))), ("bottom-row", (slice(63, 64), slice(None))),
                         ("left-column", (slice(None), slice(0, 1))), ("right-column", (slice(None), slice(63, 64))),
                         ("top-left-block", (slice(0, 9), slice(0, 13))), ("bottom-right-block", (slice(50, 64), slice(40, 64)))):
        edge = zero.copy()
        edge[region] = 1
        mask(name, edge)
    frame = np.ones((size, size), dtype=np.uint8)
    frame[1:-1, 1:-1] = 0
    mask("border-ring", frame)
    mask("donut", (radius < 28) & (radius > 12))
    mask("disk-with-three-holes", (radius < 30) & ~((np.hypot(yy - 20, xx - 20) < 5) | (np.hypot(yy - 40, xx - 25) < 4)
                                                      | (np.hypot(yy - 30, xx - 45) < 6)))
    square = np.zeros((size, size), dtype=np.uint8)
    square[8:56, 8:56] = 1
    square[20:44, 20:44] = 0
    mask("square-frame", square)
    for block in (1, 2, 8):
        mask("checker-%d" % block, ((yy // block + xx // block) % 2).astype(np.uint8))
    mask("stripes-rows", (yy % 2 == 0))
    mask("stripes-columns", (xx % 2 == 0))
    mask("diagonal", yy == xx)
    mask("anti-diagonal", yy + xx == 63)
    for density in (0.01, 0.1, 0.5, 0.9, 0.99):
        mask("dots-%g" % density, rng.random((size, size)) < density)
    mask("one-by-one-zero", np.zeros((1, 1)))
    mask("one-by-one-one", np.ones((1, 1)))
    mask("one-by-37", rng.random((1, 37)) < 0.5)
    mask("37-by-one", rng.random((37, 1)) < 0.5)
    mask("7-by-13", rng.random((7, 13)) < 0.5)
    mask("13-by-7", rng.random((13, 7)) < 0.5)
    mask("3-by-5-full", np.ones((3, 5)))
    mask("2-by-2-diagonal", np.eye(2))

    large = np.zeros((1024, 1024), dtype=np.uint8)
    middle = large.copy()
    middle[100:900, :] = 1
    mask("1024-band", middle)
    last = large.copy()
    last[-1, -1] = 1
    mask("1024-last-pixel", last)
    first = large.copy()
    first[0, 0] = 1
    mask("1024-first-pixel", first)
    mask("1024-full", np.ones((1024, 1024)))
    mask("1024-left-half", np.repeat((np.arange(1024) < 512)[None, :], 1024, axis=0))
    mask("1000x700-shapes", blobs(rng, 700, 1000, 40))

    for number in range(RANDOM_MASKS):
        height = int(rng.integers(1, 301))
        width = int(rng.integers(1, 301))
        style = number % 4
        if style == 0:
            values = rng.random((height, width)) < rng.random()
        elif style == 1:
            values = blobs(rng, height, width, int(rng.integers(1, 12)))
        elif style == 2:
            values = blobs(rng, height, width, int(rng.integers(1, 6))) & ~blobs(rng, height, width, int(rng.integers(1, 6)))
        else:
            values = blobs(rng, height, width, int(rng.integers(1, 20)), shapes=("rect",))
        mask("random-%03d" % number, values)

    regions = np.zeros((64, 64), dtype=np.float32)
    for value in range(1, 6):
        regions[blobs(rng, 64, 64, 3)] = value
    index("index-five-objects", regions)
    many = rng.choice(np.arange(1, 32768), size=4096, replace=False).astype(np.float32)
    index("index-4096-objects", rng.choice(np.concatenate([[0.0], many]), size=(256, 256)))
    painted = np.zeros((1024, 1024), dtype=np.float32)
    for value in rng.choice(np.arange(1, 32768), size=50, replace=False):
        painted[blobs(rng, 1024, 1024, 1, shapes=("ellipse",))] = value
    index("index-1024-ellipses", painted)
    index("index-stripes-300x200", ((np.mgrid[0:200, 0:300][1] // 10) % 31).astype(np.float32))
    ring_y, ring_x = np.mgrid[0:128, 0:128]
    rings = (np.hypot(ring_y - 63.5, ring_x - 63.5) // 6).astype(np.float32)
    rings[rings > 10] = 0
    index("index-rings", rings)
    extremes = np.zeros((32, 32), dtype=np.float32)
    extremes[0:16, :] = 32767
    extremes[16:, 0:16] = 1
    index("index-extreme-values", extremes)
    return cases


def write_synthetic(folder, cases):
    os.makedirs(folder, exist_ok=True)
    manifest = []
    for name, kind, values in cases:
        height, width = values.shape
        file = name + (".mask" if kind == "mask" else ".idx")
        with open(os.path.join(folder, file), "wb") as handle:
            if kind == "mask":
                handle.write(np.ascontiguousarray(values, dtype=np.uint8).tobytes())
            else:
                handle.write(np.ascontiguousarray(values, dtype="<f4").tobytes())
        manifest.append({"file": file, "kind": kind, "width": int(width), "height": int(height)})
    with open(os.path.join(folder, "manifest.json"), "w", encoding="utf-8") as handle:
        json.dump(manifest, handle, indent=1)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--exr", action="append", default=[])
    parser.add_argument("--synthetic", required=True)
    parser.add_argument("--expected", required=True)
    args = parser.parse_args()

    rng = np.random.default_rng(SEED)
    cases = synthetic_cases(rng)
    write_synthetic(args.synthetic, cases)

    counts = {"real_frames": 0, "real_masks": 0, "synthetic_masks": 0, "synthetic_index_masks": 0}
    with open(args.expected, "w", encoding="utf-8", newline="\n") as out:
        for spec in args.exr:
            name, folder = spec.split("=", 1)
            for path in sorted(glob.glob(os.path.join(folder, "f_*.exr"))):
                channels = exrfile.read_pixels(path)
                channel = exrfile.find_index(channels)
                if channel is None:
                    continue
                values = channels[channel]
                objects = index_objects(values)
                height, width = values.shape
                source = "exr/%s/%s" % (name, os.path.basename(path))
                out.write(json.dumps({"source": source, "kind": "exr", "width": int(width), "height": int(height),
                                      "objects": objects}) + "\n")
                counts["real_frames"] += 1
                counts["real_masks"] += len(objects)
        for name, kind, values in cases:
            height, width = values.shape
            if kind == "mask":
                item = encode(values.astype(bool))
                item["value"] = 1
                objects = [item]
                counts["synthetic_masks"] += 1
            else:
                objects = index_objects(values)
                counts["synthetic_index_masks"] += len(objects)
            source = "synthetic/" + name + (".mask" if kind == "mask" else ".idx")
            out.write(json.dumps({"source": source, "kind": kind, "width": int(width), "height": int(height),
                                  "objects": objects}) + "\n")
    print("RLE masks: " + json.dumps(counts))
    with open(os.path.splitext(args.expected)[0] + ".counts.json", "w", encoding="utf-8") as handle:
        json.dump(counts, handle, indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main())
