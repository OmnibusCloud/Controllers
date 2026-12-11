"""The annotated batch check on one runner: holds what Render.FrameBatch.Annotated returned, without the controller.

    python check_annotated.py --files <folder> [--summary <markdown>] [--report <json>]

<folder> is what RenderAnnotatedBlenderTests wrote: annotated.json (the cases, the work folder), each result
(<case>.result.json), its two blobs (<case>.images.zip, <case>.annotations.jsonl) and annotated-log.txt (the
lines the activity logged). Held, by name:

    result       the result names its blobs by SHA-256 truly, as many rows as frames, the package's label
                 digest as the rows give it, no fault where none is expected, the fault index_missing where
                 one is
    rows         every row of render-annotations/1 by annotations.check_row: its keys in order, its words,
                 every object's box, pixel count and RLE as pycocotools gives them from its own mask, the
                 background and the objects covering the frame, its label digest; one row a frame, in order
    archive      a stored zip of the ok frames' PNGs in frame order, every entry 1980-01-01 00:00 with no
                 extra field or comment, each PNG the bytes its row names, 8-bit RGB, of the task's size, with
                 only the chunks the filter keeps
    repeat       the chunk rendered twice gives the same label digests and the same archive, byte for byte
    denoise      the denoiser on gives the labels of the denoiser off
    grid         every result a Grid.ForEach returned is bound to the chunk it answers
    anonymity    no blob, no PNG and no line the activity logged holds a path, the host name or the user
                 name of the runner (check_render_metadata.forbidden_values) or today's date

Exit code 0 when every check passes, 1 otherwise.
"""

import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "Metadata"))
import annotations  # noqa: E402
from check_render_metadata import forbidden_values, todays_dates  # noqa: E402

PREFIX = "Render.FrameBatch.Annotated"


def load_result(folder, entry):
    with open(os.path.join(folder, entry["result"]), encoding="utf-8") as handle:
        return json.load(handle)


def read(folder, name):
    with open(os.path.join(folder, name), "rb") as handle:
        return handle.read()


def holds(data, forbidden, dates):
    lower = data.lower()
    found = []
    for check, value in forbidden:
        for encoding in ("utf-8", "utf-16-le"):
            if value.encode(encoding) in lower:
                found.append("%s %r" % (check, value))
                break
    for day in dates:
        if day.encode("ascii") in lower:
            found.append("date %r" % day)
    return found


def check_result(folder, case, entry, forbidden, dates, failures, frames_out):
    name = entry["result"]
    result = load_result(folder, entry)
    if case["name"] == "standing":
        if result["Fault"] != "index_missing" or result["Frames"] != 0 or "images" in entry:
            failures.append(("result", name, "the standing rig renders two layers: fault %r" % result["Fault"]))
        return result, []
    if result["Fault"]:
        failures.append(("result", name, "fault %r" % result["Fault"]))
        return result, []

    images = read(folder, entry["images"])
    blob = read(folder, entry["annotations"])
    if annotations.sha256(images) != result["ImagesSha256"]:
        failures.append(("result", name, "the archive's SHA-256 is not the one the result names"))
    if annotations.sha256(blob) != result["AnnotationsSha256"]:
        failures.append(("result", name, "the annotations' SHA-256 is not the one the result names"))
    if len(blob) > annotations.MAX_BLOB_BYTES:
        failures.append(("result", name, "the annotations blob is %d bytes" % len(blob)))

    try:
        parsed = annotations.parse_rows(blob)
    except ValueError as error:
        failures.append(("rows", name, str(error)))
        return result, []
    rows = [row for row, _ in parsed]
    for row, size in parsed:
        for problem in annotations.check_row(row, size):
            failures.append(("rows", "%s frame %s" % (name, row.get("frame")), problem))
    frames = [row["frame"] for row in rows]
    if frames != list(range(result["FirstFrame"], result["LastFrame"] + 1)) or len(rows) != result["Frames"]:
        failures.append(("result", name, "rows for frames %s, the result says %d..%d (%d rows)"
                         % (frames[:5], result["FirstFrame"], result["LastFrame"], result["Frames"])))
    if annotations.package_digest(rows) != result["LabelDigest"]:
        failures.append(("result", name, "the label digest is not the one the rows give"))

    entries, problems = annotations.read_archive(images)
    for problem in problems:
        failures.append(("archive", name, problem))
    ok_rows = [row for row in rows if row["status"] == "ok"]
    if [entry_name for entry_name, _ in entries] != [row["image"] for row in ok_rows]:
        failures.append(("archive", name, "the entries are not the ok rows' images in frame order"))
    for (entry_name, png), row in zip(entries, ok_rows):
        if annotations.sha256(png) != row["image_sha256"]:
            failures.append(("archive", entry_name, "not the bytes its row names"))
        _, header, png_problems = annotations.png_chunks(png)
        for problem in png_problems:
            failures.append(("archive", entry_name, problem))
        if header is not None and (header[0], header[1]) != (row["width"], row["height"]):
            failures.append(("archive", entry_name, "%dx%d for a %dx%d task" % (header[0], header[1], row["width"], row["height"])))
        for finding in holds(png, forbidden, dates):
            failures.append(("anonymity", entry_name, finding))

    for finding in holds(images, forbidden, dates):
        failures.append(("anonymity", entry["images"], finding))
    for finding in holds(blob, forbidden, dates):
        failures.append(("anonymity", entry["annotations"], finding))

    for row in rows:
        frames_out.setdefault(case["name"], {})[row["frame"]] = {
            "digest": row["label_digest"], "status": row["status"], "objects": len(row["objects"])}
    return result, rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--files", required=True)
    parser.add_argument("--summary")
    parser.add_argument("--report")
    args = parser.parse_args()

    manifest_path = os.path.join(args.files, "annotated.json")
    if not os.path.exists(manifest_path):
        print("No annotated.json in %s: the render step wrote nothing to check." % args.files)
        return 1
    with open(manifest_path, encoding="utf-8") as handle:
        manifest = json.load(handle)

    forbidden = forbidden_values(manifest)
    dates = todays_dates()
    failures = []
    frames = {}
    results = {}
    planned = {"rig", "rig-again", "rig-grid", "rig-denoise", "standing"}
    seen = {case["name"] for case in manifest.get("cases", [])}
    for missing in sorted(planned - seen):
        failures.append(("result", missing, "the case did not run"))

    for case in manifest.get("cases", []):
        for entry in case["results"]:
            result, _ = check_result(args.files, case, entry, forbidden, dates, failures, frames)
            results.setdefault(case["name"], []).append(result)
        if case["name"] == "rig-grid" and case.get("bound") != len(case["results"]):
            failures.append(("grid", "rig-grid", "%s of %d results bound to their chunk" % (case.get("bound"), len(case["results"]))))

    rig = frames.get("rig", {})
    again = frames.get("rig-again", {})
    if rig and again:
        differ = [frame for frame in rig if rig[frame]["digest"] != again.get(frame, {}).get("digest")]
        if differ:
            failures.append(("repeat", "rig-again", "frames %s have other labels" % differ[:10]))
        first = results.get("rig", [{}])[0]
        second = results.get("rig-again", [{}])[0]
        if first.get("ImagesSha256") != second.get("ImagesSha256"):
            failures.append(("repeat", "rig-again", "the archive is not the same bytes"))
        if first.get("LabelDigest") != second.get("LabelDigest"):
            failures.append(("repeat", "rig-again", "the label digest is not the same"))
    denoise = frames.get("rig-denoise", {})
    for frame, item in denoise.items():
        if rig.get(frame, {}).get("digest") != item["digest"]:
            failures.append(("denoise", "rig-denoise", "frame %d: other labels with the denoiser on" % frame))

    log_path = os.path.join(args.files, manifest.get("log", "annotated-log.txt"))
    lines = open(log_path, encoding="utf-8").read().splitlines() if os.path.exists(log_path) else []
    if len(lines) < 6:
        failures.append(("anonymity", "log", "%d lines: a line for every chunk and for the fault are expected" % len(lines)))
    for line in lines:
        if not line.startswith(PREFIX):
            failures.append(("anonymity", "log", "a line without the prefix: %r" % line[:80]))
        for finding in holds(line.encode("utf-8"), forbidden, dates):
            failures.append(("anonymity", "log", "%s in %r" % (finding, line[:120])))

    statuses = {}
    for case in frames.values():
        for item in case.values():
            statuses[item["status"]] = statuses.get(item["status"], 0) + 1
    report = {
        "blender": manifest.get("blender"),
        "frames": {name: {str(frame): item for frame, item in sorted(case.items())} for name, case in frames.items()},
        "results": results,
        "statuses": statuses,
        "log_lines": len(lines),
        "failures": [{"check": check, "what": what, "detail": detail} for check, what, detail in failures],
    }
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    text = ["## Annotated batch", "", "Blender: %s" % (manifest.get("blender") or "?"), "",
            "| Case | Results | Frames | Label digests | Archives (SHA-256, first 12) |", "|---|---|---|---|---|"]
    for case in manifest.get("cases", []):
        chunk_results = results.get(case["name"], [])
        text.append("| %s | %d | %s | %s | %s |" % (
            case["name"], len(chunk_results), "%d..%d" % tuple(case["frames"]),
            ", ".join((item.get("LabelDigest") or item.get("Fault") or "")[:12] for item in chunk_results),
            ", ".join((item.get("ImagesSha256") or "-")[:12] for item in chunk_results)))
    text += ["", "Rows by status: %s. Lines the activity logged: %d." % (json.dumps(statuses), len(lines)), ""]
    if failures:
        text.append("### FAILED: %d finding(s)" % len(failures))
        text.append("")
        text += ["- **%s** `%s`: %s" % (check, what, detail) for check, what, detail in failures[:200]]
    else:
        text.append("### Passed: rows, digests, archives, repeat, denoise, grid binding and anonymity.")
    output = "\n".join(text) + "\n"
    print(output)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(output)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
