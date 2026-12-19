"""The kit's first 64 frames across operating systems: the same template, rendered on each runner.

    python compare_kit.py --runs <folder> [--summary <markdown>] [--report <json>]

<folder> holds one folder per runner, vision-kit-<linux|windows|macos>, each what VisionKitBlenderTests and check_kit.py
wrote there. For every pair of runners and every frame 1..64, the two rows the 64-frame dataset took are compared by
Render's annotations.compare_rows:

    digest     the label digests are equal: the same labels, bit for bit
    tolerance  the digests differ, and the rule for copies rendered on different platforms holds: the same objects; at
               most max(4, boundary pixels / 1000) pixels differ, each on an object boundary in both copies; every pixel
               count within 2 and every box coordinate within 1
    differ     neither: the check fails

The report lists each runner's digest of every frame. Exit code 0 when no frame differs, 1 otherwise.
"""

import argparse
import glob
import itertools
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Render", "OutWit.Controller.Render.Tests", "Annotations"))
import annotations  # noqa: E402

ROWS = "rows-0001-0064.jsonl"
PREFIX = "vision-kit-"


def load(folder):
    with open(os.path.join(folder, ROWS), "rb") as handle:
        return {row["frame"]: row for row, _ in annotations.parse_rows(handle.read())}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--runs", required=True)
    parser.add_argument("--summary")
    parser.add_argument("--report")
    args = parser.parse_args()

    runners = {os.path.basename(path)[len(PREFIX):]: path for path in sorted(glob.glob(os.path.join(args.runs, PREFIX + "*")))
               if os.path.isfile(os.path.join(path, ROWS))}
    loaded = {name: load(path) for name, path in runners.items()}
    failures = []
    if len(loaded) < 2:
        failures.append("fewer than two runners to compare: %s" % sorted(loaded))

    pairs = {}
    for a, b in itertools.combinations(sorted(loaded), 2):
        tally = {"frames": 0, "digest": 0, "tolerance": 0, "differ": 0, "frames_within_tolerance": [], "frames_that_differ": [], "most_pixels_differ": 0}
        for frame in range(1, 65):
            if frame not in loaded[a] or frame not in loaded[b]:
                failures.append("%s vs %s: frame %d is not in both" % (a, b, frame))
                continue
            tally["frames"] += 1
            result = annotations.compare_rows(loaded[a][frame], loaded[b][frame])
            tally[result["agree"]] += 1
            if result["agree"] != "digest":
                tally["frames_within_tolerance" if result["agree"] == "tolerance" else "frames_that_differ"].append({"frame": frame, **result})
                tally["most_pixels_differ"] = max(tally["most_pixels_differ"], result.get("pixels_differ", 0))
            if result["agree"] == "differ":
                failures.append("%s vs %s: frame %d differs: %s" % (a, b, frame, json.dumps(result)))
        pairs["%s vs %s" % (a, b)] = tally

    digests = {name: {str(frame): rows[frame]["label_digest"] for frame in sorted(rows)} for name, rows in loaded.items()}
    chunks = {name: annotations.package_digest([rows[frame] for frame in sorted(rows)]) for name, rows in loaded.items()}
    report = {"runners": sorted(loaded), "pairs": pairs, "chunk_1_64": chunks, "digests": digests, "failures": failures}
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    lines = ["## The kit's frames 1..64 across operating systems", "", "Runners: %s." % ", ".join(sorted(loaded)), "",
             "| Pair | Frames | Equal digests | Within the tolerance | Differ | Most pixels differ |", "|---|---|---|---|---|---|"]
    for name, tally in pairs.items():
        lines.append("| %s | %d | %d | %d | %d | %d |" % (name, tally["frames"], tally["digest"], tally["tolerance"], tally["differ"], tally["most_pixels_differ"]))
    lines += ["", "| Runner | Digest of frames 1..64 as one chunk |", "|---|---|"]
    lines += ["| %s | `%s` |" % (name, chunk) for name, chunk in sorted(chunks.items())]
    lines.append("")
    if failures:
        lines.append("### FAILED: %d finding(s)" % len(failures))
        lines.append("")
        lines += ["- %s" % failure for failure in failures[:100]]
    else:
        lines.append("### Passed: every frame has equal digests or agrees within the tolerance.")
    text = "\n".join(lines) + "\n"
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(text)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
