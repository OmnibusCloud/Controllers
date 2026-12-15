"""The annotated batch across operating systems: the same rig, the same frames, rendered on each.

    python compare_annotated.py --runs <folder> [--summary <markdown>] [--report <json>]

<folder> holds one folder per runner, render-annotated-<linux|windows|macos>, each what
RenderAnnotatedBlenderTests wrote there. For every pair of runners and every frame of the rig's cases (rig,
rig-grid, rig-denoise, benchmark-chunk) the two rows are compared (annotations.compare_rows):

    digest     the label digests are equal: the same labels, bit for bit
    tolerance  the digests differ, and the rule for copies rendered on different platforms holds: the same
               objects; at most max(4, boundary pixels / 1000) pixels differ, each on an object boundary in
               both copies; every pixel count within 2 and every box coordinate within 1 (the masks decoded by
               pycocotools)
    differ     neither: the check fails

Cycles' object index is the same bits on every run of one machine, and can differ between the platforms'
Blender builds by a pixel or two on object boundaries; within one runner check_annotated.py holds the
digests bit for bit. Exit code 0 when no frame differs, 1 otherwise.

The summary also sets the runners' benchmark rates beside what a chunk took on each: a rate is right when its
ratio to the measured throughput is the same on every machine. It is shown, not held: a hosted runner's speed is
not its own.
"""

import argparse
import glob
import itertools
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import annotations  # noqa: E402

CASES = ("rig", "rig-grid", "rig-denoise", "benchmark-chunk")


def load_rows(folder):
    """Every row of the rig's cases, by (case, frame)."""
    with open(os.path.join(folder, "annotated.json"), encoding="utf-8") as handle:
        manifest = json.load(handle)
    rows = {}
    for case in manifest.get("cases", []):
        if case["name"] not in CASES:
            continue
        for entry in case["results"]:
            if "annotations" not in entry:
                continue
            with open(os.path.join(folder, entry["annotations"]), "rb") as handle:
                for row, _ in annotations.parse_rows(handle.read()):
                    rows[(case["name"], row["frame"])] = row
    return rows


def load_speed(folder):
    """The benchmark's rate and the measured one of the chunk of its size and samples, in pixel-samples a second."""
    with open(os.path.join(folder, "annotated.json"), encoding="utf-8") as handle:
        manifest = json.load(handle)
    benchmark = manifest.get("benchmark") or {}
    chunk = next((case for case in manifest.get("cases", []) if case["name"] == "benchmark-chunk"), None)
    if not benchmark.get("rate") or not chunk:
        return None
    return {"benchmark": benchmark["rate"], "measured": chunk["pixel_samples"] / chunk["seconds"]}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--runs", required=True)
    parser.add_argument("--summary")
    parser.add_argument("--report")
    args = parser.parse_args()

    runners = {os.path.basename(path)[len("render-annotated-"):]: path
               for path in sorted(glob.glob(os.path.join(args.runs, "render-annotated-*")))
               if os.path.isfile(os.path.join(path, "annotated.json"))}
    loaded = {name: load_rows(path) for name, path in runners.items()}
    speeds = {name: speed for name, speed in ((name, load_speed(path)) for name, path in runners.items()) if speed}

    pairs = {}
    failures = []
    for a, b in itertools.combinations(sorted(loaded), 2):
        tally = {"frames": 0, "digest": 0, "tolerance": 0, "differ": 0, "missing": 0,
                 "most_pixels_differ": 0, "most_count_delta": 0, "most_box_delta": 0,
                 "off_boundary_in_one": 0, "off_boundary_in_both": 0, "frames_that_differ": []}
        for key in sorted(set(loaded[a]) | set(loaded[b])):
            if key not in loaded[a] or key not in loaded[b]:
                tally["missing"] += 1
                failures.append("%s vs %s: %s frame %d is not in both" % (a, b, key[0], key[1]))
                continue
            tally["frames"] += 1
            result = annotations.compare_rows(loaded[a][key], loaded[b][key])
            tally[result["agree"]] += 1
            if result["agree"] != "digest":
                tally["frames_that_differ"].append({"case": key[0], "frame": key[1], **result})
                tally["most_pixels_differ"] = max(tally["most_pixels_differ"], result.get("pixels_differ", 0))
                tally["most_count_delta"] = max(tally["most_count_delta"], result.get("count_delta", 0))
                tally["most_box_delta"] = max(tally["most_box_delta"], result.get("box_delta", 0))
                tally["off_boundary_in_one"] += result.get("off_boundary_in_one", 0)
                tally["off_boundary_in_both"] += result.get("off_boundary_in_both", 0)
            if result["agree"] == "differ":
                failures.append("%s vs %s: %s frame %d differs: %s" % (a, b, key[0], key[1], json.dumps(result)))
        pairs["%s vs %s" % (a, b)] = tally

    if len(loaded) < 2:
        failures.append("fewer than two runners to compare: %s" % sorted(loaded))

    report = {"runners": sorted(loaded), "pairs": pairs, "speeds": speeds, "failures": failures}
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    lines = ["## Annotated batch across operating systems", "",
             "Runners: %s." % ", ".join(sorted(loaded)), "",
             "| Pair | Frames | Equal digests | Within the tolerance | Differ | Most pixels differ | Count delta | Box delta |",
             "|---|---|---|---|---|---|---|---|"]
    for name, tally in pairs.items():
        lines.append("| %s | %d | %d | %d | %d | %d | %d | %d |" % (
            name, tally["frames"], tally["digest"], tally["tolerance"], tally["differ"], tally["most_pixels_differ"],
            tally["most_count_delta"], tally["most_box_delta"]))
    lines.append("")
    if speeds:
        lines += ["| Runner | Benchmark, M pixel-samples/s | A chunk of the rig, M pixel-samples/s | Benchmark / chunk |", "|---|---|---|---|"]
        lines += ["| %s | %.2f | %.2f | %.2f |" % (name, speed["benchmark"] / 1e6, speed["measured"] / 1e6, speed["benchmark"] / speed["measured"])
                  for name, speed in sorted(speeds.items())]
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
