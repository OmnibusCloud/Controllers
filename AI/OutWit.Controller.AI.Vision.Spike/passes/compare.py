"""Compares the object index channel between runs and between runners.

    python compare.py --runs <dir with one folder per runner> --out <compare.json> [--markdown <file>]

- Within a runner: run "a" against run "b" of the same engine, frame by frame (two processes).
- Between runners: run "a" of one runner against run "a" of another, frame by frame.
- Within a runner: every codec and depth of the variants against the uncompressed file.

Equal means bit for bit (the SHA-256 of the float32 values). When two index channels differ,
the pixels that differ are counted and the boxes each object gets are compared.
"""

import argparse
import itertools
import json
import os

import numpy as np

import exrfile


def load_runners(root):
    runners = {}
    for name in sorted(os.listdir(root)):
        path = os.path.join(root, name, "results.json")
        if os.path.exists(path):
            with open(path, encoding="utf-8") as handle:
                runners[name] = {"folder": os.path.join(root, name), "results": json.load(handle)}
    return runners


def frame_files(runner, engine, run):
    entry = runner["results"].get("engines", {}).get(engine, {})
    run_entry = entry.get("runs", {}).get(run)
    if not run_entry or not run_entry.get("ok"):
        return {}
    files = {}
    for relative in run_entry["files"]:
        # A path written on Windows uses backslashes; the comparison may run anywhere.
        parts = relative.replace("\\", "/").split("/")
        frame = int(parts[-1][2:6])
        files[frame] = os.path.join(runner["folder"], engine, *parts)
    return files


def channels(path):
    pixels = exrfile.read_pixels(path)
    index_name = exrfile.find_index(pixels)
    combined = [exrfile.find(pixels, suffix) for suffix in exrfile.COMBINED]
    index = pixels[index_name].astype(np.float64) if index_name else None
    rgba = np.stack([pixels[name].astype(np.float32) for name in combined]) if all(combined) else None
    return index, rgba


def compare_pair(path_a, path_b):
    index_a, rgba_a = channels(path_a)
    index_b, rgba_b = channels(path_b)
    result = {}
    if index_a is None or index_b is None:
        result["index"] = "missing"
    else:
        differ = index_a != index_b
        result["index_equal"] = not bool(differ.any())
        result["index_pixels_differ"] = int(differ.sum())
        boxes_a = exrfile.boxes(index_a)
        boxes_b = exrfile.boxes(index_b)
        box_delta = {}
        for key in sorted(set(boxes_a) | set(boxes_b)):
            if key not in boxes_a or key not in boxes_b:
                box_delta[key] = "present in one only"
                continue
            box_delta[key] = {
                "max_coordinate_delta": int(max(abs(p - q) for p, q in zip(boxes_a[key]["box"], boxes_b[key]["box"]))),
                "pixel_count_delta": boxes_a[key]["pixels"] - boxes_b[key]["pixels"],
            }
        result["boxes"] = box_delta
    if rgba_a is not None and rgba_b is not None and rgba_a.shape == rgba_b.shape:
        result["combined_equal"] = bool(np.array_equal(rgba_a, rgba_b))
        result["combined_max_abs_delta"] = float(np.max(np.abs(rgba_a - rgba_b)))
    return result


def index_word(frames):
    if any(item.get("index") == "missing" for item in frames.values()):
        return "no object index in the files"
    return "index equal" if all(item.get("index_equal") for item in frames.values()) else "index DIFFERS"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--runs", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--markdown")
    args = parser.parse_args()

    runners = load_runners(args.runs)
    report = {"runners": sorted(runners), "same_runner": {}, "across_runners": {}, "codecs": {}}
    lines = ["### Object index: runs and runners", ""]

    for name, runner in runners.items():
        for engine in ("cycles", "eevee"):
            files_a = frame_files(runner, engine, "a")
            files_b = frame_files(runner, engine, "b")
            frames = {}
            for frame in sorted(set(files_a) & set(files_b)):
                frames[frame] = compare_pair(files_a[frame], files_b[frame])
            report["same_runner"]["%s/%s" % (name, engine)] = frames
            if frames:
                combined = all(item.get("combined_equal") for item in frames.values())
                lines.append("- %s, %s, run a vs run b: %s, combined %s (%d frames)" % (
                    name, engine, index_word(frames), "equal" if combined else "differs", len(frames)))

    for (name_a, runner_a), (name_b, runner_b) in itertools.combinations(runners.items(), 2):
        for engine in ("cycles", "eevee"):
            files_a = frame_files(runner_a, engine, "a")
            files_b = frame_files(runner_b, engine, "a")
            frames = {}
            for frame in sorted(set(files_a) & set(files_b)):
                frames[frame] = compare_pair(files_a[frame], files_b[frame])
            report["across_runners"]["%s vs %s/%s" % (name_a, name_b, engine)] = frames
            if frames:
                worst = max(item.get("index_pixels_differ", 0) for item in frames.values())
                combined = all(item.get("combined_equal") for item in frames.values())
                lines.append("- %s vs %s, %s: %s (most pixels differing in a frame: %d), combined %s" % (
                    name_a, name_b, engine, index_word(frames), worst, "equal" if combined else "differs"))

    for name, runner in runners.items():
        folder = os.path.join(runner["folder"], "variants")
        reference = os.path.join(folder, "small_none.exr")
        if not os.path.exists(reference):
            continue
        codecs = {}
        for path in sorted(os.listdir(folder)):
            if path.startswith("small_") and path.endswith(".exr"):
                try:
                    codecs[path] = compare_pair(reference, os.path.join(folder, path))
                except Exception as error:  # noqa: BLE001
                    codecs[path] = {"error": type(error).__name__ + ": " + str(error)}
        report["codecs"][name] = codecs

    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    if args.markdown:
        with open(args.markdown, "a", encoding="utf-8") as handle:
            handle.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
