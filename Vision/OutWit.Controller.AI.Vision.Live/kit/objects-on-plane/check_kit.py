"""The kit as one build server rendered it: holds what VisionKitBlenderTests left to kit.py and to Render's own checks.

    python check_kit.py --files <folder> [--summary <markdown>] [--report <json>]

<folder> is what the tests wrote (OUTWIT_VISION_KIT_OUT). Held, by name:

    rows       rows-0001-0064.jsonl, the rows the 64-frame dataset took: one row a frame 1..64 in order, each held by
               Render's annotations.check_row (its keys and words, every object's box, pixel count and RLE as pycocotools
               gives them from its own mask, the coverage, its label digest), every frame ok, and its objects exactly the
               ones kit.present() names for the frame: the labels of the template are what its numbers say
    archives   every shard archive of the preview and of the dataset by Render's annotations.read_archive and png_chunks
    anonymity  no line Vision or the annotated batch logged, and no document or archive, holds the runner's work folder,
               home, temporary folder, machine name or user name

It writes digests.json (each frame's label digest, and the chunk digest of frames 1..64) for compare_kit.py. Exit code 0
when every check passes, 1 otherwise.
"""

import argparse
import glob
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Render", "OutWit.Controller.Render.Tests", "Annotations"))
import annotations  # noqa: E402
import kit  # noqa: E402

ROWS = "rows-0001-0064.jsonl"
FIRST, LAST = 1, 64


def forbidden_values(folder):
    with open(os.path.join(folder, "environment.json"), encoding="utf-8") as handle:
        environment = json.load(handle)
    values = []
    for key in ("root", "home", "temp"):
        value = (environment.get(key) or "").rstrip("/\\")
        if len(value) >= 4:
            values.append((key, value))
            values.append((key, value.replace("\\", "/")))
            values.append((key, value.replace("\\", "\\\\")))
    for key in ("machine", "user"):
        value = environment.get(key) or ""
        if len(value) >= 3:
            values.append((key, value))
    return values


def holds(data, forbidden):
    lower = data.lower()
    return ["%s %r" % (key, value) for key, value in forbidden if value.lower().encode("utf-8") in lower]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--files", required=True)
    parser.add_argument("--summary")
    parser.add_argument("--report")
    args = parser.parse_args()

    failures = []
    digests = {}
    path = os.path.join(args.files, ROWS)
    if not os.path.exists(path):
        failures.append(("rows", ROWS, "not written: the dataset of 64 frames did not run"))
        rows = []
    else:
        with open(path, "rb") as handle:
            parsed = annotations.parse_rows(handle.read())
        rows = [row for row, _ in parsed]
        for row, size in parsed:
            for problem in annotations.check_row(row, size):
                failures.append(("rows", "frame %s" % row.get("frame"), problem))
        frames = [row["frame"] for row in rows]
        if frames != list(range(FIRST, LAST + 1)):
            failures.append(("rows", ROWS, "frames %s..., not %d..%d once each" % (frames[:5], FIRST, LAST)))
        for row in rows:
            digests[row["frame"]] = row["label_digest"]
            if row["status"] != "ok":
                failures.append(("rows", "frame %d" % row["frame"], "status %s" % row["status"]))
            labelled = [item["pass_index"] for item in row["objects"]]
            if labelled != kit.present(row["frame"]):
                failures.append(("rows", "frame %d" % row["frame"], "objects %s, kit.py says %s" % (labelled, kit.present(row["frame"]))))

    archives = sorted(glob.glob(os.path.join(args.files, "*", "shard-*.zip")))
    if not archives:
        failures.append(("archives", "-", "no shard archive"))
    for archive in archives:
        with open(archive, "rb") as handle:
            data = handle.read()
        entries, problems = annotations.read_archive(data)
        for problem in problems:
            failures.append(("archives", os.path.relpath(archive, args.files), problem))
        for name, png in entries:
            _, header, png_problems = annotations.png_chunks(png)
            for problem in png_problems:
                failures.append(("archives", name, problem))
            if header is not None and (header[0], header[1]) != (kit.WIDTH, kit.HEIGHT):
                failures.append(("archives", name, "%dx%d" % (header[0], header[1])))

    forbidden = forbidden_values(args.files)
    scanned = [os.path.join(args.files, "log.txt")] + sorted(glob.glob(os.path.join(args.files, "*", "*.json*"))) + archives
    for name in scanned:
        if os.path.basename(name) == "run.json" or not os.path.exists(name):
            continue
        with open(name, "rb") as handle:
            for finding in holds(handle.read(), forbidden):
                failures.append(("anonymity", os.path.relpath(name, args.files), finding))

    package = annotations.package_digest(rows) if rows else None
    with open(os.path.join(args.files, "digests.json"), "w", encoding="utf-8") as handle:
        json.dump({"frames": {str(frame): digest for frame, digest in sorted(digests.items())}, "chunk_1_64": package}, handle, indent=2)

    report = {"rows": len(rows), "chunk_1_64": package, "archives": len(archives),
              "failures": [{"check": check, "what": what, "detail": detail} for check, what, detail in failures]}
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    lines = ["## The kit objects-on-plane on this runner", "",
             "Rows of frames 1..64: %d; the digest of frames 1..64 as one chunk: `%s`; archives held: %d." % (len(rows), package, len(archives)), ""]
    if failures:
        lines.append("### FAILED: %d finding(s)" % len(failures))
        lines.append("")
        lines += ["- **%s** `%s`: %s" % (check, what, detail) for check, what, detail in failures[:100]]
    else:
        lines.append("### Passed: every frame's labels are the objects kit.py names, rows and archives hold, nothing names the runner.")
    text = "\n".join(lines) + "\n"
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(text)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
