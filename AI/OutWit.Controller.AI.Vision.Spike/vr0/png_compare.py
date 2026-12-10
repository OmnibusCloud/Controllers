"""The PNG question in numbers: what each way of writing the PNG gave, and how far its pixels are.

    python png_compare.py --out <the run_vr0.py folder> [--net <folder of VisionProbe png output>]

Writes <out>/png.json and prints a short summary. For each Q-1 run: whether the PNGs were written, their
names, sizes and chunks (text, time, colour), the EXR's parts, the time per frame. Then the pixels:

- the PNG against the EXR's Combined under the scene's view transform (OpenColorIO with Blender's own
  config), from the half EXR R-4 reads and from a float EXR of the same render;
- under Standard, also against the plain sRGB curve, which is what the .NET fallback does;
- the .NET fallback's PNG (made from the half EXR) against Blender's own PNG under Standard;
- the ways against each other, and the dither's share.

8-bit values are compared as integers; "levels" are differences in 8-bit steps.
"""

import argparse
import glob
import hashlib
import json
import os
import re
import statistics
import struct
import sys
import zlib

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "passes"))
import exrfile  # noqa: E402

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def load(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def png_chunks(path):
    with open(path, "rb") as handle:
        data = handle.read()
    if data[:8] != PNG_SIGNATURE:
        return {"error": "not a PNG"}
    pos = 8
    chunks = []
    texts = {}
    while pos + 8 <= len(data):
        (length,) = struct.unpack(">I", data[pos:pos + 4])
        kind = data[pos + 4:pos + 8].decode("latin-1")
        body = data[pos + 8:pos + 8 + length]
        chunks.append([kind, length])
        if kind == "tEXt":
            key, _, value = body.partition(b"\0")
            texts[key.decode("latin-1")] = value.decode("latin-1")[:120]
        elif kind == "zTXt":
            key, _, rest = body.partition(b"\0")
            texts[key.decode("latin-1")] = zlib.decompress(rest[1:]).decode("latin-1", "replace")[:120]
        elif kind == "iTXt":
            key, _, rest = body.partition(b"\0")
            texts[key.decode("latin-1")] = rest[:120].decode("utf-8", "replace")
        elif kind == "tIME":
            texts["<tIME>"] = "%04d-%02d-%02d %02d:%02d:%02d" % struct.unpack(">HBBBBB", body)
        elif kind == "eXIf":
            texts["<eXIf>"] = body.hex()
        elif kind == "oFFs":
            texts["<oFFs>"] = "%d %d unit %d" % struct.unpack(">iiB", body)
        elif kind == "pHYs":
            texts["<pHYs>"] = "%d %d unit %d" % struct.unpack(">IIB", body)
        elif kind == "IHDR":
            width, height, depth, colour, _, _, interlace = struct.unpack(">IIBBBBB", body)
            texts["<IHDR>"] = "%dx%d depth %d colour type %d interlace %d" % (width, height, depth, colour, interlace)
        pos += 12 + length
    merged = []
    for kind, length in chunks:
        if merged and merged[-1][0] == kind == "IDAT":
            merged[-1][1] += length
            merged[-1][2] += 1
        else:
            merged.append([kind, length, 1])
    return {"chunks": [{"type": k, "bytes": n, "count": c} for k, n, c in merged], "texts": texts, "bytes": len(data)}


def png_pixels(path):
    from PIL import Image  # noqa: PLC0415

    with Image.open(path) as image:
        mode = image.mode
        return np.asarray(image.convert("RGB"), dtype=np.int16), mode


def frame_of(name):
    found = re.findall(r"(\d+)", os.path.basename(name))
    return int(found[-1]) if found else None


def pngs_by_frame(folder):
    result = {}
    for path in sorted(glob.glob(os.path.join(folder, "**", "*.png"), recursive=True)):
        frame = frame_of(path)
        if frame is not None:
            result[frame] = path
    return result


def exrs_by_frame(folder):
    return {frame_of(path): path for path in sorted(glob.glob(os.path.join(folder, "f_*.exr")))}


def combined(path):
    """The view layer's Combined RGB as float32 (H, W, 3), and the names of every part's channels."""
    channels = exrfile.read_pixels(path)
    names = sorted(channels)
    prefix = None
    for name in names:
        if name.endswith(".Combined.R") and not name.startswith("Composite."):
            prefix = name[:-len(".R")]
            break
    if prefix is None:
        return None, names
    rgb = np.stack([channels[prefix + "." + c].astype(np.float32) for c in "RGB"], axis=-1)
    return rgb, names


def quantize(values):
    """Blender's float to byte: 0 at or below 0, 255 above 1 - 0.5/255, else floor(255 v + 0.5)."""
    return np.clip(np.floor(values.astype(np.float64) * 255.0 + 0.5), 0, 255).astype(np.int16)


def srgb_piecewise(linear):
    v = np.maximum(linear.astype(np.float64), 0.0)
    return np.where(v <= 0.0031308, v * 12.92, 1.055 * np.power(v, 1.0 / 2.4) - 0.055)


def gamma22(linear):
    return np.power(np.maximum(linear.astype(np.float64), 0.0), 1.0 / 2.2)


class Ocio:
    def __init__(self, folder):
        import PyOpenColorIO as OCIO  # noqa: PLC0415, N814

        self.module = OCIO
        self.path = os.path.join(folder, "config.ocio")
        self.config = OCIO.Config.CreateFromFile(self.path)
        self.version = OCIO.__version__ if hasattr(OCIO, "__version__") else OCIO.GetVersion()

    def apply(self, rgb, display, view, look="None"):
        OCIO = self.module  # noqa: N806
        transform = OCIO.DisplayViewTransform()
        transform.setSrc(OCIO.ROLE_SCENE_LINEAR)
        transform.setDisplay(display)
        transform.setView(view)
        processor = self.config.getProcessor(transform)
        cpu = processor.getDefaultCPUProcessor()
        data = np.ascontiguousarray(rgb, dtype=np.float32).copy()
        returned = cpu.applyRGB(data)
        if returned is not None:
            data = np.asarray(returned, dtype=np.float32).reshape(rgb.shape)
        return data


def diff(expected, actual):
    if expected is None or actual is None:
        return {"error": "missing"}
    if expected.shape != actual.shape:
        return {"error": "shape %s vs %s" % (expected.shape, actual.shape)}
    delta = actual.astype(np.int32) - expected.astype(np.int32)
    absolute = np.abs(delta)
    pixels = np.any(absolute > 0, axis=-1)
    histogram = {}
    values, counts = np.unique(np.clip(delta, -4, 4), return_counts=True)
    for value, count in zip(values, counts):
        histogram[("<=-4" if value == -4 else ">=4" if value == 4 else str(int(value)))] = int(count)
    return {
        "max_levels": int(absolute.max()),
        "pixels_differ": int(pixels.sum()),
        "pixels_differ_share": float(pixels.mean()),
        "values_differ_share": float((absolute > 0).mean()),
        "mean_levels": float(delta.mean()),
        "histogram": histogram,
    }


def worst(items):
    items = [item for item in items if "max_levels" in item]
    if not items:
        return {"error": "nothing compared"}
    return {
        "frames": len(items),
        "max_levels": max(item["max_levels"] for item in items),
        "pixels_differ_share_max": max(item["pixels_differ_share"] for item in items),
        "values_differ_share_max": max(item["values_differ_share"] for item in items),
        "mean_levels": statistics.mean(item["mean_levels"] for item in items),
        "per_frame": items,
    }


def run_summary(run, folder):
    configure = run.get("configure") or {}
    frames = configure.get("frames", [])
    exr_files = exrs_by_frame(os.path.join(folder, "exr"))
    png_files = pngs_by_frame(os.path.join(folder, "png"))
    first_exr = next(iter(exr_files.values()), None)
    first_png = next(iter(png_files.values()), None)
    header = exrfile.read_header(first_exr) if first_exr else {}
    summary = {
        "exit": run.get("exit"),
        "ok": run.get("ok"),
        "png_ok": run.get("png_ok"),
        "wall_seconds": run.get("wall_seconds"),
        "png_files": [item["file"] for item in run.get("pngs", [])],
        "png_bytes_mean": statistics.mean(item["bytes"] for item in run["pngs"]) if run.get("pngs") else None,
        "exr_bytes_mean": statistics.mean(item["bytes"] for item in run["outputs"]) if run.get("outputs") else None,
        "exr_parts": header.get("part_names"),
        "exr_compressions": header.get("compressions"),
        "exr_strings": header.get("strings"),
        "frame_seconds_median": statistics.median(f["to_write_seconds"] for f in frames) if frames else None,
        "render_seconds_median": statistics.median(f["render_seconds"] for f in frames) if frames else None,
        "handler_seconds": [f.get("handler_seconds") for f in frames if f.get("handler_seconds") is not None],
        "after": configure.get("after"),
        "handler": configure.get("handler"),
        "errors": configure.get("errors"),
        "compositor_steps": configure.get("compositor_steps"),
        "use_compositing": configure.get("use_compositing"),
        "view_settings": {k: v for k, v in (configure.get("view_settings") or {}).items() if not k.endswith("_items")},
        "dither_intensity": configure.get("dither_intensity"),
        "png_compression_default": configure.get("png_compression_default"),
        "log_tail": run.get("log_tail"),
    }
    if first_png:
        summary["png_chunks"] = png_chunks(first_png)
        _, summary["png_mode"] = png_pixels(first_png)
    return summary


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    parser.add_argument("--net")
    args = parser.parse_args()
    results = load(os.path.join(args.out, "results.json"))
    runs = results["runs"]
    q1 = os.path.join(args.out, "q1")
    report = {"runner": results["runner"], "method": results.get("q1_method"), "runs": {}, "pixels": {}}

    for name, run in runs.items():
        folder = os.path.join(q1, name)
        if os.path.isdir(folder):
            report["runs"][name] = run_summary(run, folder)

    # The render is the same in every run on this runner: the Combined of frame 1, run by run.
    digests = {}
    for name in report["runs"]:
        path = exrs_by_frame(os.path.join(q1, name, "exr")).get(1)
        if path:
            rgb, _ = combined(path)
            if rgb is not None:
                digests[name] = (str(rgb.dtype), hashlib.sha256(np.ascontiguousarray(rgb.astype(np.float32)).tobytes()).hexdigest()[:16])
    report["combined_frame1"] = digests

    # The time a PNG adds to a frame, from the same frames rendered with and without it.
    def frame_time(name):
        return (report["runs"].get(name) or {}).get("frame_seconds_median")

    overhead = {}
    for png_run, exr_run in (("fo", "exr"), ("fogo", "exr"), ("png_again", "exr_again"), ("handler", "exr")):
        if frame_time(png_run) is not None and frame_time(exr_run) is not None:
            overhead[png_run + " - " + exr_run] = frame_time(png_run) - frame_time(exr_run)
    report["png_seconds_per_frame"] = overhead

    configure = (runs.get("png_d0") or {}).get("configure") or {}
    ocio = None
    try:
        ocio = Ocio(configure["colormanagement"])
        report["ocio"] = {"version": ocio.version, "config": os.path.basename(ocio.path)}
    except Exception as error:  # noqa: BLE001
        report["ocio"] = {"error": "%s: %s" % (type(error).__name__, error)}

    def pixels_of(name):
        return pngs_by_frame(os.path.join(q1, name, "png"))

    def exr_of(name):
        return exrs_by_frame(os.path.join(q1, name, "exr"))

    def against_transform(png_run, exr_run, transform):
        items = []
        pngs = pixels_of(png_run)
        for frame, exr_path in exr_of(exr_run).items():
            if frame not in pngs:
                continue
            rgb, _ = combined(exr_path)
            if rgb is None:
                items.append({"frame": frame, "error": "no Combined"})
                continue
            expected = quantize(transform(rgb))
            actual, _ = png_pixels(pngs[frame])
            item = diff(expected, actual)
            item["frame"] = frame
            if frame == min(pngs):
                item["flipped"] = diff(expected[::-1], actual).get("max_levels")
            items.append(item)
        return worst(items)

    pixels = report["pixels"]
    view = report["runs"].get("png_d0", {}).get("view_settings", {})
    if ocio is not None and view:
        display = view.get("display_device", "sRGB")
        scene_view = view.get("view_transform")

        def scene_transform(rgb):
            return ocio.apply(rgb, display, scene_view)

        def standard_transform(rgb):
            return ocio.apply(rgb, display, "Standard")

        try:
            pixels["after_scene_view_half"] = against_transform("after_d0", "after_d0", scene_transform)
            pixels["after_standard_ocio_half"] = against_transform("after_std_d0", "after_std_d0", standard_transform)
            pixels["scene_view_half"] = against_transform("png_d0", "png_d0", scene_transform)
            pixels["scene_view_float"] = against_transform("png_f32_d0", "png_f32_d0", scene_transform)
            pixels["standard_ocio_half"] = against_transform("png_std_d0", "png_std_d0", standard_transform)
            pixels["standard_ocio_float"] = against_transform("png_std_f32_d0", "png_std_f32_d0", standard_transform)
        except Exception as error:  # noqa: BLE001
            pixels["ocio_error"] = "%s: %s" % (type(error).__name__, error)
        pixels["scene_view"] = scene_view
    pixels["standard_srgb_curve_half"] = against_transform("png_std_d0", "png_std_d0", srgb_piecewise)
    pixels["standard_srgb_curve_float"] = against_transform("png_std_f32_d0", "png_std_f32_d0", srgb_piecewise)
    pixels["standard_gamma22_float"] = against_transform("png_std_f32_d0", "png_std_f32_d0", gamma22)
    pixels["after_standard_srgb_curve_half"] = against_transform("after_std_d0", "after_std_d0", srgb_piecewise)

    def png_pair(name_a, pngs_b):
        pngs_a = pixels_of(name_a)
        items = []
        for frame in sorted(set(pngs_a) & set(pngs_b)):
            a, _ = png_pixels(pngs_a[frame])
            b, _ = png_pixels(pngs_b[frame])
            item = diff(a, b)
            item["frame"] = frame
            items.append(item)
        return worst(items)

    # The ways against each other (scene view, Blender's dither), and the dither's share.
    method = results.get("q1_method", "fo")
    for other in ("fo", "fogo", "handler", "after", "png_again", "png_stamps_scene"):
        if other != method and other in runs:
            pixels["%s_vs_%s" % (method, other)] = png_pair(method, pixels_of(other))
    pixels["dither_default_vs_0"] = png_pair("png_d0", pixels_of(method))
    pixels["after_d0_vs_png_d0"] = png_pair("png_d0", pixels_of("after_d0"))
    pixels["after_std_d0_vs_png_std_d0"] = png_pair("png_std_d0", pixels_of("after_std_d0"))
    pixels["half_vs_float_exr_png"] = png_pair("png_d0", pixels_of("png_f32_d0"))

    # The .NET fallback, made from the half EXR of png_std_d0, against Blender's PNGs under Standard.
    if args.net and os.path.isdir(args.net):
        net = pngs_by_frame(args.net)
        pixels["net_vs_blender_standard_d0"] = png_pair("png_std_d0", net)
        pixels["net_vs_blender_standard_dither"] = png_pair("png_std", net)
        pixels["net_vs_blender_after_standard_d0"] = png_pair("after_std_d0", net)
        first = next(iter(net.values()), None)
        if first:
            report["net_png_chunks"] = png_chunks(first)
        report["net_png_bytes_mean"] = statistics.mean(os.path.getsize(p) for p in net.values()) if net else None

    with open(os.path.join(args.out, "png.json"), "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2, default=str)

    lines = ["PNG method: %s" % method]
    for name, item in report["runs"].items():
        lines.append("  %-18s exit %s png %s files %s bytes %s s/frame %s errors %s" % (
            name, item["exit"], item["png_ok"], len(item["png_files"]), item["png_bytes_mean"],
            item["frame_seconds_median"], (item.get("errors") or [])[:2]))
    for name, item in pixels.items():
        if isinstance(item, dict):
            lines.append("  %-36s max %s levels, pixels differ %s" % (
                name, item.get("max_levels"), item.get("pixels_differ_share_max", item.get("error"))))
    print("\n".join(lines))
    return 0


if __name__ == "__main__":
    sys.exit(main())
