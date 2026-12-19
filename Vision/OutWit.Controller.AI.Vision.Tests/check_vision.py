"""What the Vision tests wrote, held by Python: pycocotools and Render's own checker of the archive.

    python check_vision.py --out <folder> [--summary <markdown>]

<folder> is what the tests wrote with WITAI_VISION_PYTHON_OUT set to it. Held, by name:

    vectors   Annotations/Fixtures/tolerance-pairs.jsonl is what make_tolerance_pairs.py writes: the
              vectors the C# comparison is held to are annotations.compare_rows' own results
    coco      every COCO file the tests wrote (<folder>/coco) and every golden shard (Documents/Golden/
              */shard-*.json) loads in pycocotools; every annotation's mask decodes, its area and box are
              the mask's, its RLE is the one pycocotools writes for the mask, its id is frame x 65,536 +
              pass_index, its image and its class are the file's; the masks of a file the tests wrote are
              those of the rows it was written from; a golden shard's SHA-256 is the one its dataset.json
              names
    archives  every archive the tests wrote (<folder>/archives) is held to Render's checker
              (annotations.read_archive, png_chunks), to its frames, its images' SHA-256 and the task's
              size: an archive the C# checker took has no problem there, and one it refused has one

Exit code 0 when every check passes, 1 otherwise.
"""

import argparse
import glob
import hashlib
import json
import os
import struct
import sys

import numpy as np
from pycocotools import mask as coco_mask
from pycocotools.coco import COCO

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Render", "OutWit.Controller.Render.Tests", "Annotations"))
sys.path.insert(0, os.path.join(HERE, "Annotations"))
import annotations  # noqa: E402
import make_tolerance_pairs  # noqa: E402


def check_vectors(failures):
    with open(make_tolerance_pairs.OUTPUT, "rb") as handle:
        committed = handle.read()
    if committed != make_tolerance_pairs.written():
        failures.append(("vectors", "tolerance-pairs.jsonl", "not what make_tolerance_pairs.py writes"))
    return committed.count(b"\n")


def check_coco(path, failures, rows=None):
    name = os.path.relpath(path, ROOT) if path.startswith(ROOT) else os.path.basename(path)
    coco = COCO(path)
    images = coco.imgs
    categories = coco.cats
    annotations_checked = 0
    for ann in coco.dataset["annotations"]:
        annotations_checked += 1
        image = images.get(ann["image_id"])
        where = "%s annotation %d" % (name, ann["id"])
        if image is None or ann["category_id"] not in categories:
            failures.append(("coco", where, "its image or its class is not the file's"))
            continue
        if ann["segmentation"]["size"] != [image["height"], image["width"]]:
            failures.append(("coco", where, "its size is not its image's"))
        if ann["id"] != ann["image_id"] * 65536 + ann["pass_index"] or ann["iscrowd"] != 0:
            failures.append(("coco", where, "its id or iscrowd"))
        rle = coco.annToRLE(ann)
        mask = coco_mask.decode(rle)
        again = coco_mask.encode(np.asfortranarray(mask))
        counts = again["counts"].decode("ascii") if isinstance(again["counts"], bytes) else again["counts"]
        box = [int(round(v)) for v in coco_mask.toBbox(again).tolist()]
        if int(mask.sum()) != ann["area"] or int(coco_mask.area(again)) != ann["area"]:
            failures.append(("coco", where, "area %d, its mask has %d" % (ann["area"], int(mask.sum()))))
        if box != ann["bbox"]:
            failures.append(("coco", where, "bbox %s, its mask gives %s" % (ann["bbox"], box)))
        if counts != ann["segmentation"]["counts"]:
            failures.append(("coco", where, "its RLE is not the one pycocotools writes for its mask"))
        if rows is not None:
            row = rows.get(ann["image_id"])
            item = None if row is None else next((o for o in row["objects"] if o["pass_index"] == ann["pass_index"]), None)
            if item is None or not np.array_equal(annotations.decode_mask(item["rle"], row["height"], row["width"]), mask.astype(bool)):
                failures.append(("coco", where, "its mask is not its row's"))
    return annotations_checked


def check_archive(path, failures):
    with open(path, "rb") as handle:
        data = handle.read()
    with open(path + ".json", encoding="utf-8") as handle:
        expected = json.load(handle)
    # Render's checker reads well-formed archives; one whose bytes are out of place can stop it with an
    # exception, which is a problem found as much as one it names.
    frames = []
    try:
        entries, problems = annotations.read_archive(data)
        for (name, body) in entries:
            match = annotations.ENTRY.match(name)
            if match:
                frames.append(int(match.group(1)))
            _, header, png_problems = annotations.png_chunks(body)
            problems += ["%s: %s" % (name, problem) for problem in png_problems]
            if header is not None and (header[0], header[1]) != (expected["width"], expected["height"]):
                problems.append("%s: not the task's size" % name)
    except (ValueError, struct.error, UnicodeDecodeError) as error:
        entries, problems = [], ["the checker stopped: %s" % type(error).__name__]
    if not problems and frames != expected["frames"]:
        problems.append("entries %s, not the frames %s" % (frames, expected["frames"]))
    if not problems and [annotations.sha256(body) for _, body in entries] != expected["sha256"]:
        problems.append("an image is not its row's")
    held = not problems
    if held != (expected["word"] is None):
        failures.append(("archives", os.path.basename(path), "C# says %s, Render's checker %s" % (expected["word"], problems or "nothing")))
    return held


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    parser.add_argument("--summary")
    args = parser.parse_args()

    failures = []
    pairs = check_vectors(failures)

    coco_files = 0
    coco_annotations = 0
    for path in sorted(glob.glob(os.path.join(args.out, "coco", "*.json"))):
        rows = {}
        with open(path[:-len(".json")] + ".rows.jsonl", "rb") as handle:
            for row, _ in annotations.parse_rows(handle.read()):
                rows[row["frame"]] = row
        coco_files += 1
        coco_annotations += check_coco(path, failures, rows)
    golden = os.path.join(HERE, "Documents", "Golden")
    for run in sorted(os.listdir(golden)):
        with open(os.path.join(golden, run, "dataset.json"), encoding="utf-8") as handle:
            dataset = json.load(handle)
        for shard in dataset["shards"]:
            path = os.path.join(golden, run, shard["annotations_file"])
            with open(path, "rb") as handle:
                if hashlib.sha256(handle.read()).hexdigest() != shard["annotations_sha256"]:
                    failures.append(("coco", "%s/%s" % (run, shard["annotations_file"]), "not the SHA-256 its dataset.json names"))
            coco_files += 1
            coco_annotations += check_coco(path, failures)

    archives = sorted(glob.glob(os.path.join(args.out, "archives", "*.zip")))
    held = sum(1 for path in archives if check_archive(path, failures))

    if coco_files == 0 or not archives:
        failures.append(("input", args.out, "the tests wrote no COCO file or no archive: was WITAI_VISION_PYTHON_OUT set?"))

    lines = ["## Vision: what Python says", "",
             "- tolerance vectors: %d pairs, as annotations.compare_rows gives them" % pairs,
             "- COCO: %d files, %d annotations loaded by pycocotools, every mask round-tripped" % (coco_files, coco_annotations),
             "- archives: %d held to Render's checker (%d taken, %d refused, as the C# checker says)" % (len(archives), held, len(archives) - held),
             ""]
    if failures:
        lines.append("### FAILED: %d finding(s)" % len(failures))
        lines += ["- %s: %s: %s" % failure for failure in failures[:100]]
    else:
        lines.append("### Passed")
    text = "\n".join(lines) + "\n"
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(text)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
