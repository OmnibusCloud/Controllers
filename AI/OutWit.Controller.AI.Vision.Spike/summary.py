"""One page of tables from the results of both experiments.

    python summary.py <folder with the downloaded report-*, compare and readers-* artifacts> <out.md>
"""

import glob
import json
import os
import statistics
import sys


def load(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def engine_rows(runner, results):
    rows = []
    for engine, entry in results.get("engines", {}).items():
        run = entry.get("runs", {}).get("a")
        attempts = ", ".join("%s: %s" % (a["mode"], "ok" if a["ok"] else a["exit"]) for a in entry.get("attempts", []))
        if not run:
            rows.append("| %s | %s | failed (%s) | | | | | |" % (runner, engine, attempts))
            continue
        analysis = run.get("analysis", [])
        frames = (run.get("configure") or {}).get("frames", [])
        seconds = [f["seconds"] for f in frames]
        index = [a.get("index") for a in analysis]
        present = all(i is not None for i in index) and len(index) > 0
        integral = present and all(i["integral"] for i in index)
        values = sorted({v for i in index if i for v in i["unique"]})
        sizes = [a["bytes"] for a in analysis]
        channels = analysis[0]["header"]["channels"] if analysis and analysis[0].get("header", {}).get("channels") else []
        rows.append("| %s | %s (%s) | %s | %s | %s | %s | %s | %s |" % (
            runner, engine, entry.get("mode"),
            "yes" if present else "no",
            "yes" if integral else ("n/a" if not present else "NO"),
            ", ".join("%g" % v for v in values),
            "%d (%d channels)" % (statistics.mean(sizes), len(channels)) if sizes else "",
            "%.3f" % statistics.median(seconds) if seconds else "",
            "%.2f" % (run["wall_seconds"] / max(1, len(analysis))),
        ))
    return rows


def main():
    root, out = sys.argv[1:3]
    lines = ["# Vision spike results", ""]

    reports = sorted(glob.glob(os.path.join(root, "report-passes-*", "results.json")))
    lines += ["## Passes", "",
              "| runner | engine (mode) | IndexOB | integral | values | bytes/frame (channels) | s/frame (render) | s/frame (wall) |",
              "|---|---|---|---|---|---|---|---|"]
    names = {}
    for path in reports:
        results = load(path)
        runner = results.get("runner", os.path.basename(os.path.dirname(path)))
        lines += engine_rows(runner, results)
        if results.get("engines", {}).get("cycles", {}).get("runs", {}).get("a", {}).get("analysis"):
            first = results["engines"]["cycles"]["runs"]["a"]["analysis"][0]
            names[runner] = [c["name"] + ":" + c["type"] for c in first["header"]["channels"]]
    lines.append("")

    for path in reports:
        results = load(path)
        runner = results.get("runner")
        lines.append("### %s" % runner)
        lines.append("")
        lines.append("- Blender: %s" % " / ".join(results.get("blender_version", [])[:1]))
        probe = results.get("probe_cli_format", {})
        lines.append("- `-F OPEN_EXR_MULTILAYER` alone: exit %s, files %s, multilayer %s, after the CLI: %s" % (
            probe.get("exit"), probe.get("files"),
            [a.get("multilayer") for a in probe.get("analysis", [])],
            (probe.get("configure") or {}).get("after_cli")))
        driven = ((results.get("engines", {}).get("cycles", {}).get("runs", {}).get("a") or {}).get("configure") or {}).get("driven", [])
        lines.append("- driven values per frame (cube x, sphere z): %s" % [
            (f["frame"], repr(f["cube_x"]), repr(f["sphere_z"])) for f in driven])
        variants = results.get("variants", {})
        lines.append("- defaults: codec %s, depth %s, mode %s; multilayer by %s" % (
            variants.get("default_exr_codec"), variants.get("default_color_depth"),
            variants.get("default_color_mode"), variants.get("multilayer_by")))
        lines.append("- 1024x1024 Cycles CPU render, %s samples: %.1f s" % (variants.get("large_samples"), variants.get("large_render_seconds") or 0))
        crypto = results.get("eevee_cryptomatte")
        if crypto:
            lines.append("- Eevee Cryptomatte: ok %s, channels %s" % (
                crypto.get("ok"), [a.get("cryptomatte_channels") for a in crypto.get("analysis", [])]))
        lines.append("")
        lines.append("| file | bytes | compression | IndexOB integral | index sha (8) |")
        lines.append("|---|---|---|---|---|")
        for item in results.get("variants_analysis", []):
            index = item.get("index") or {}
            lines.append("| %s | %d | %s | %s | %s |" % (
                item["file"], item["bytes"], item.get("header", {}).get("compression"),
                index.get("integral"), (index.get("sha256") or "")[:8]))
        lines.append("")

    for runner, channels in names.items():
        lines.append("Channels written by Cycles on %s: %s" % (runner, ", ".join(channels)))
        lines.append("")

    compare = glob.glob(os.path.join(root, "compare", "compare.json"))
    if compare:
        data = load(compare[0])
        lines += ["## Object index between runs and runners", "", "| pair | engine | frames | index equal | most pixels differing | worst box delta (px) |", "|---|---|---|---|---|---|"]
        for group in ("same_runner", "across_runners"):
            for key, frames in data.get(group, {}).items():
                if not frames:
                    continue
                pair, engine = key.rsplit("/", 1)
                equal = all(f.get("index_equal") for f in frames.values())
                worst = max(f.get("index_pixels_differ", 0) for f in frames.values())
                deltas = [b.get("max_coordinate_delta", 0) for f in frames.values() for b in (f.get("boxes") or {}).values() if isinstance(b, dict)]
                lines.append("| %s | %s | %d | %s | %d | %s |" % (
                    pair if group == "across_runners" else pair + " (a vs b)", engine, len(frames), equal, worst, max(deltas) if deltas else 0))
        lines.append("")
        lines += ["| runner | codec file | index equal to NONE | combined equal to NONE | combined max delta |", "|---|---|---|---|---|"]
        for runner, codecs in data.get("codecs", {}).items():
            for name, item in codecs.items():
                lines.append("| %s | %s | %s | %s | %s |" % (
                    runner, name, item.get("index_equal"), item.get("combined_equal"), item.get("combined_max_abs_delta")))
        lines.append("")

    for path in sorted(glob.glob(os.path.join(root, "readers-*", "readers.json"))):
        data = load(path)
        sizes_path = os.path.join(os.path.dirname(path), "sizes.json")
        sizes = load(sizes_path) if os.path.exists(sizes_path) else {}
        lines += ["## Readers on %s (%s)" % (data.get("runner"), data.get("rid")), ""]
        for name, describe in data.get("readers", {}).items():
            size = sizes.get("published", {}).get(name, {}).get("bytes")
            lines.append("- %s: %s; %s bytes deployed on this platform" % (name, describe, size))
        lines.append("")
        readers = list(data.get("readers", {}))
        lines.append("| file | " + " | ".join(readers) + " |")
        lines.append("|---|" + "---|" * len(readers))
        for item in data.get("files", []):
            cells = []
            for reader in readers:
                result = item.get(reader, {})
                if not result.get("ok"):
                    cells.append("error: " + (result.get("error") or "")[:60])
                    continue
                cell = "exact" if result.get("exact") else "NOT exact"
                given = [k for k, v in (result.get("channels") or {}).items() if v == "not given"]
                if given:
                    cell += " (missing %s)" % ",".join(given)
                timing = result.get("timing_ms")
                if timing:
                    cell += ", %.1f ms" % timing["median"]
                cells.append(cell)
            lines.append("| %s | %s |" % (item.get("path"), " | ".join(cells)))
        lines.append("")

    with open(out, "w", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
