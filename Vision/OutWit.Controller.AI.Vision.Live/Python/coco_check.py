"""The COCO files of a Vision run, loaded in pycocotools: the step `vision-live check --python <python>` runs.

    python -I coco_check.py --folder <run folder> --report <json>

For every shard dataset.json names, its COCO file is loaded by pycocotools.coco.COCO, and every annotation's mask is
decoded by pycocotools.mask: its area is the mask's (mask.area), its box is the mask's (mask.toBbox), its RLE is the one
pycocotools writes for the decoded mask (mask.encode of the decoded mask gives the same counts), its id is frame x 65,536
+ pass_index, its image and its class are the file's, and an image's masks do not overlap. The report (JSON) holds the
files, the annotations and the failures (each with its file and annotation, never a value of a machine). Exit code 0 when
every file holds, 1 otherwise, 2 when the folder cannot be read.
"""

import argparse
import json
import os
import sys

import numpy as np
from pycocotools import mask as coco_mask
from pycocotools.coco import COCO


def check_file(path, failures, limit=20):
    name = os.path.basename(path)
    coco = COCO(path)
    images = coco.imgs
    categories = coco.cats
    annotations = 0
    painted = {}
    for ann in coco.dataset["annotations"]:
        annotations += 1
        where = "%s annotation %s" % (name, ann.get("id"))
        image = images.get(ann["image_id"])
        if image is None or ann["category_id"] not in categories:
            failures.append((where, "its image or its class is not the file's"))
            continue
        if ann["id"] != ann["image_id"] * 65536 + ann.get("pass_index", -1):
            failures.append((where, "its id is not frame x 65,536 + pass_index"))
        rle = {"size": ann["segmentation"]["size"], "counts": ann["segmentation"]["counts"].encode("ascii")}
        decoded = coco_mask.decode(rle)
        if decoded.shape != (image["height"], image["width"]):
            failures.append((where, "its mask is not of its image's size"))
            continue
        if int(coco_mask.area(rle)) != ann["area"] or int(decoded.sum()) != ann["area"]:
            failures.append((where, "its area is not its mask's"))
        if [int(round(v)) for v in coco_mask.toBbox(rle)] != ann["bbox"]:
            failures.append((where, "its box is not its mask's"))
        again = coco_mask.encode(np.asfortranarray(decoded))
        if again["counts"].decode("ascii") != ann["segmentation"]["counts"]:
            failures.append((where, "its RLE is not the one pycocotools writes for its mask"))
        layer = painted.setdefault(ann["image_id"], np.zeros(decoded.shape, dtype=np.uint8))
        if np.logical_and(layer, decoded).any():
            failures.append((where, "its mask overlaps another of its image"))
        layer |= decoded
        if len(failures) >= limit:
            break
    return annotations


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", required=True)
    parser.add_argument("--report", required=True)
    args = parser.parse_args()

    try:
        with open(os.path.join(args.folder, "dataset.json"), encoding="utf-8") as handle:
            dataset = json.load(handle)
    except (OSError, ValueError) as error:
        print("the folder's dataset.json cannot be read: %s" % type(error).__name__)
        return 2

    failures = []
    files = 0
    annotations = 0
    for shard in dataset.get("shards", []):
        name = shard.get("annotations_file", "")
        path = os.path.join(args.folder, name)
        if not name or os.path.basename(name) != name or not os.path.isfile(path):
            failures.append((name or "?", "the COCO file is not in the folder"))
            continue
        files += 1
        try:
            annotations += check_file(path, failures)
        except Exception as error:  # noqa: BLE001 - a file pycocotools cannot load is a finding
            failures.append((name, "pycocotools cannot load it (%s)" % type(error).__name__))

    report = {"files": files, "annotations": annotations, "failures": [{"what": what, "detail": detail} for what, detail in failures]}
    with open(args.report, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("pycocotools: %d file(s), %d annotation(s), %d failure(s)" % (files, annotations, len(failures)))
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
