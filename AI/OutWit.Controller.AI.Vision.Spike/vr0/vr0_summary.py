"""One page of tables from every runner's VR-0 report.

    python vr0_summary.py <folder with the downloaded vr0-report-<runner> artifacts> <out.md>
"""

import glob
import hashlib
import json
import os
import sys


def load(path):
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def digest(path):
    if not os.path.exists(path):
        return None
    with open(path, "rb") as handle:
        return hashlib.sha256(handle.read()).hexdigest()[:16]


def kib(value):
    return "" if value is None else "%.0f KiB" % (value / 1024.0)


def main():
    root, out = sys.argv[1:3]
    lines = ["# Vision VR-0 results", ""]
    reports = sorted(glob.glob(os.path.join(root, "vr0-report-*")))
    for folder in reports:
        runner = os.path.basename(folder)[len("vr0-report-"):]
        results = load(os.path.join(folder, "results.json")) or {}
        png = load(os.path.join(folder, "png.json")) or {}
        net = load(os.path.join(folder, "net-png.json")) or {}
        rle = load(os.path.join(folder, "rle-compare.json")) or {}
        rle_net = load(os.path.join(folder, "rle-net-report.json")) or {}
        hostile = load(os.path.join(folder, "hostile.json")) or {}
        gpu = load(os.path.join(folder, "gpu-check.json")) or {}

        lines += ["## %s" % runner, "", "- Blender: %s" % " / ".join(results.get("blender_version", [])[:1]),
                  "- CPU: %s" % json.dumps(results.get("cpu")),
                  "- PNG method used for the variants: %s" % results.get("q1_method"),
                  "- Combined of frame 1, run by run: %s" % json.dumps(png.get("combined_frame1")), ""]
        lines += ["| run | exit | PNGs | PNG size | EXR size | EXR parts | s/frame | errors |", "|---|---|---|---|---|---|---|---|"]
        for name, item in (png.get("runs") or {}).items():
            lines.append("| %s | %s | %s | %s | %s | %s | %s | %s |" % (
                name, item.get("exit"), len(item.get("png_files") or []), kib(item.get("png_bytes_mean")),
                kib(item.get("exr_bytes_mean")), ", ".join(item.get("exr_parts") or []),
                "%.2f" % item["frame_seconds_median"] if item.get("frame_seconds_median") is not None else "",
                "; ".join((item.get("errors") or []) + ((item.get("handler") or {}).get("errors") or [])[:1]
                          + ((item.get("after") or {}).get("errors") or [])[:1])[:120]))
        lines.append("")
        lines.append("- PNG seconds per frame: %s" % json.dumps(png.get("png_seconds_per_frame")))
        lines.append("- OCIO: %s" % json.dumps(png.get("ocio")))
        lines += ["", "| pixels | frames | max levels | pixels differing (max share) | mean levels |", "|---|---|---|---|---|"]
        for name, item in (png.get("pixels") or {}).items():
            if isinstance(item, dict):
                lines.append("| %s | %s | %s | %s | %s |" % (
                    name, item.get("frames"), item.get("max_levels", item.get("error")),
                    "%.6f" % item["pixels_differ_share_max"] if "pixels_differ_share_max" in item else "",
                    "%.4f" % item["mean_levels"] if "mean_levels" in item else ""))
        first_png = next(iter((png.get("runs") or {}).values()), {})
        method_run = (png.get("runs") or {}).get(results.get("q1_method") or "fo") or first_png
        lines += ["", "- Blender PNG chunks (stamps off): %s" % json.dumps((method_run.get("png_chunks") or {}).get("chunks")),
                  "- Blender PNG texts (stamps off): %s" % json.dumps((method_run.get("png_chunks") or {}).get("texts")),
                  "- Blender PNG texts (stamps as the scene has them): %s" % json.dumps(
                      (((png.get("runs") or {}).get("png_stamps_scene") or {}).get("png_chunks") or {}).get("texts")),
                  "- .NET PNG chunks: %s" % json.dumps((png.get("net_png_chunks") or {}).get("chunks"))]
        for frame in (net.get("frames") or [])[:4]:
            lines.append("- .NET fallback %s: read %.1f ms, convert %.1f ms, encode %s ms, bytes %s" % (
                frame["file"], frame["read_ms"], frame["convert_ms"], json.dumps(frame["encode_ms"]), json.dumps(frame["png_bytes"])))
        lines += ["", "- RLE: %s masks, %s identical, %s differences, by kind %s; multi/one mismatches %s; 1024 timing %s" % (
            rle.get("masks"), rle.get("identical"), rle.get("difference_count"), json.dumps(rle.get("by_kind")),
            rle_net.get("multi_object_vs_one_mask_mismatches"),
            json.dumps([(t.get("file"), t.get("objects"), round(t.get("median_ms", 0), 2)) for t in rle_net.get("timing_1024") or []]))]
        lines.append("- RLE output digest (C#): %s; pycocotools: %s" % (
            digest(os.path.join(folder, "rle-net.jsonl")), digest(os.path.join(folder, "rle-expected.jsonl"))))
        for samples_name in ("1", "16"):
            samples = load(os.path.join(folder, "samples%s-check.json" % samples_name)) or {}
            lines.append("- index at %s samples vs 4 samples: %s of %s frames bit-identical" % (
                samples_name, samples.get("equal"), samples.get("compared")))
        lines.append("- GPU template on the CPU vs the multilayer index: %s of %s frames bit-identical" % (
            gpu.get("equal"), gpu.get("compared")))
        lines += ["", "| hostile profile | outcomes | max ms | max allocated | max peak working set | violations |", "|---|---|---|---|---|---|"]
        for name, item in (hostile.get("profiles") or {}).items():
            lines.append("| %s | %s | %s | %s | %s | %s |" % (
                name, json.dumps(item.get("outcomes")), "%.1f (%s)" % (item.get("max_ms") or 0, item.get("max_ms_case")),
                "%s (%s)" % (item.get("max_allocated_bytes"), item.get("max_allocated_case")),
                item.get("max_peak_working_set_bytes"), "; ".join((item.get("violations") or [])[:6])))
        lines.append("")

    with open(out, "w", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
