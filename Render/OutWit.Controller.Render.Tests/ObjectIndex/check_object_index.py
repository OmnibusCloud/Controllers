"""The Render Blender check: holds what the pinned Blender makes of RenderFormat.EXRMultiLayer,
RenderOptions.PassObjectIndex and Render.ValidateBlend's inventory, on the rig of make_index_rig.py.

    python check_object_index.py --files <folder> --expected expected.json --os <linux|windows|macos>
                                 [--summary <markdown>] [--report <json>] [--record <json>]

<folder> is what BlenderRunnerObjectIndexTests wrote: manifest.json (the cases and their files), the
rendered EXR files, driven.json (the driven values) and validate.json (Render.ValidateBlend's JSON).

The EXR files are read here, header and pixels, by hand (no image library): magic, flags, every part's
attributes, and the object index channel decoded from its ZIP chunks. Held, by name:

    shape      multipart; per rendered view layer a part "<layer>.Combined" (half, or float for the
               32-bit case) and a part "<layer>.Object Index" with the one channel
               "<layer>.Object Index.X" of type float; every part ZIP; no part of the layer that does
               not render; no denoising part (the rig's denoiser is off and Denoise = false leaves it)
    index      integral values, exactly the expected set (the hidden object's index absent); the two
               rendered layers equal; the same frame equal in every file of this runner
    digest     the SHA-256 of each frame's index (float32, little-endian, rows in file order) equal to the
               one held for this operating system. Digests are held per operating system and never
               compared across them: Cycles' intersection differs on object boundaries between the
               platforms' builds
    driven     the driven values equal to the ones held (the same on every platform)
    inventory  Render.ValidateBlend's objects, scripted drivers, rendered view layers and engine, and the
               scene's frame range and step, resolution, resolution percentage and Cycles samples
    paths     Render.ValidateBlend's messages name the rig's missing files relative to the scene or by
               their name, and its JSON holds no path, host name or user name of the runner
               (check_render_metadata.forbidden_values)

--record writes the digests seen here, in the form expected.json holds them, for a new pinned Blender.
Exit code 0 when every check passes, 1 otherwise.
"""

import argparse
import hashlib
import json
import os
import struct
import sys
import zlib

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Metadata"))
from check_render_metadata import forbidden_values  # noqa: E402

EXR_MAGIC = 20000630
MULTIPART_FLAG = 0x1000
TILED_FLAG = 0x200
DEEP_FLAG = 0x800

COMPRESSIONS = {
    0: "NONE", 1: "RLE", 2: "ZIPS", 3: "ZIP", 4: "PIZ", 5: "PXR24", 6: "B44", 7: "B44A",
    8: "DWAA", 9: "DWAB", 10: "HTJ2K256", 11: "HTJ2K32",
}
PIXEL_TYPES = {0: "uint", 1: "half", 2: "float"}
PIXEL_BYTES = {0: 4, 1: 2, 2: 4}
ZIP_LINES = 16


# ---------------------------------------------------------------------------------------------- EXR

def _cstring(data, pos):
    end = data.index(b"\0", pos)
    return data[pos:end].decode("utf-8", "replace"), end + 1


def read_exr(path):
    """Every part's header, and where its chunks are. Raises ValueError on anything unexpected."""
    with open(path, "rb") as handle:
        data = handle.read()
    if len(data) < 8:
        raise ValueError("shorter than an EXR header")
    magic, version = struct.unpack_from("<ii", data, 0)
    if magic != EXR_MAGIC:
        raise ValueError("not an OpenEXR file")
    exr = {
        "data": data,
        "version": version & 0xFF,
        "multipart": bool(version & MULTIPART_FLAG),
        "tiled": bool(version & TILED_FLAG),
        "deep": bool(version & DEEP_FLAG),
        "parts": [],
    }
    pos = 8
    while True:
        part = {"channels": [], "strings": {}}
        while True:
            name, pos = _cstring(data, pos)
            if name == "":
                break
            kind, pos = _cstring(data, pos)
            (size,) = struct.unpack_from("<i", data, pos)
            pos += 4
            value = data[pos:pos + size]
            pos += size
            if name == "channels" and kind == "chlist":
                cpos = 0
                while value[cpos] != 0:
                    channel, cpos = _cstring(value, cpos)
                    pixel_type, _linear, x_sampling, y_sampling = struct.unpack_from("<iB3xii", value, cpos)
                    cpos += 16
                    part["channels"].append({"name": channel, "type": pixel_type, "sampling": (x_sampling, y_sampling)})
            elif name == "compression":
                part["compression"] = value[0]
            elif name == "dataWindow":
                part["window"] = struct.unpack_from("<iiii", value, 0)
            elif name == "chunkCount":
                (part["chunk_count"],) = struct.unpack_from("<i", value, 0)
            elif kind == "string":
                part["strings"][name] = value.decode("utf-8", "replace")
        if not part["channels"] and not part["strings"] and "window" not in part:
            break
        part["name"] = part["strings"].get("name", "")
        exr["parts"].append(part)
        if not exr["multipart"]:
            break
    for part in exr["parts"]:
        x0, y0, x1, y1 = part["window"]
        part["width"], part["height"] = x1 - x0 + 1, y1 - y0 + 1
        count = part.get("chunk_count") or -(-part["height"] // ZIP_LINES)
        part["offsets"] = list(struct.unpack_from("<%dQ" % count, data, pos))
        pos += 8 * count
    return exr


def _unzip(packed, size):
    """OpenEXR's ZIP block: zlib, then the predictor and the interleave undone."""
    raw = bytearray(zlib.decompress(packed)) if len(packed) < size else bytearray(packed)
    if len(raw) != size:
        raise ValueError("a ZIP block is %d bytes, %d expected" % (len(raw), size))
    if len(packed) >= size:
        return bytes(raw)
    for i in range(1, len(raw)):
        raw[i] = (raw[i - 1] + raw[i] - 128) & 0xFF
    half = (len(raw) + 1) // 2
    out = bytearray(len(raw))
    out[0::2] = raw[:half]
    out[1::2] = raw[half:]
    return bytes(out)


def read_channel(exr, part_index, channel_name):
    """The channel's samples as bytes, rows in file order (increasing y), ZIP parts only."""
    part = exr["parts"][part_index]
    if part.get("compression") != 3:
        raise ValueError("part %r is %s, not ZIP" % (part["name"], COMPRESSIONS.get(part.get("compression"))))
    data = exr["data"]
    width, height = part["width"], part["height"]
    y0 = part["window"][1]
    widths = [width * PIXEL_BYTES[channel["type"]] for channel in part["channels"]]
    wanted = [channel["name"] for channel in part["channels"]].index(channel_name)
    rows = {}
    for offset in part["offsets"]:
        pos = offset
        if exr["multipart"]:
            (number,) = struct.unpack_from("<i", data, pos)
            pos += 4
            if number != part_index:
                raise ValueError("a chunk of part %d names part %d" % (part_index, number))
        y, packed_size = struct.unpack_from("<ii", data, pos)
        pos += 8
        lines = min(ZIP_LINES, y0 + height - y)
        block = _unzip(data[pos:pos + packed_size], lines * sum(widths))
        line_bytes = sum(widths)
        start = sum(widths[:wanted])
        for line in range(lines):
            base = line * line_bytes + start
            rows[y + line] = block[base:base + widths[wanted]]
    if sorted(rows) != list(range(y0, y0 + height)):
        raise ValueError("the chunks of part %r do not cover its rows" % part["name"])
    return b"".join(rows[y] for y in range(y0, y0 + height))


# ------------------------------------------------------------------------------------------- checks

def check_file(path, expect, depth, failures, observed):
    """Shape and index of one rendered file; the index digests go into observed[frame]."""
    name = os.path.basename(path)
    try:
        exr = read_exr(path)
    except Exception as error:  # noqa: BLE001 - an unreadable file is a failed check
        failures.append(("shape", name, "%s: %s" % (type(error).__name__, error)))
        return None

    if not exr["multipart"] or exr["tiled"] or exr["deep"] or exr["version"] != 2:
        failures.append(("shape", name, "version %d, multipart %s, tiled %s, deep %s"
                         % (exr["version"], exr["multipart"], exr["tiled"], exr["deep"])))
    names = [part["name"] for part in exr["parts"]]
    for part in exr["parts"]:
        if COMPRESSIONS.get(part.get("compression")) != "ZIP":
            failures.append(("shape", name, "part %r is %s, not ZIP" % (part["name"], COMPRESSIONS.get(part.get("compression")))))
        if part["width"] != expect["size"] or part["height"] != expect["size"]:
            failures.append(("shape", name, "part %r is %dx%d" % (part["name"], part["width"], part["height"])))
        if "Noisy" in part["name"] or "Denois" in part["name"]:
            failures.append(("shape", name, "a denoising part %r: the denoiser is not as the rig and the options left it" % part["name"]))
    for layer in expect["not_rendered_layers"]:
        if any(part_name.startswith(layer + ".") for part_name in names):
            failures.append(("shape", name, "layer %r does not render, yet has parts" % layer))

    combined_type = "float" if depth == "32" else "half"
    indexes = {}
    for layer in expect["rendered_layers"]:
        combined = layer + ".Combined"
        if combined not in names:
            failures.append(("shape", name, "no part %r (parts: %s)" % (combined, names)))
        else:
            types = {PIXEL_TYPES.get(channel["type"]) for channel in exr["parts"][names.index(combined)]["channels"]}
            if types != {combined_type}:
                failures.append(("shape", name, "%r is %s, %s expected" % (combined, sorted(types), combined_type)))

        index_part = layer + ".Object Index"
        channel_name = index_part + ".X"
        if index_part not in names:
            failures.append(("shape", name, "no part %r (parts: %s)" % (index_part, names)))
            continue
        part_index = names.index(index_part)
        channels = exr["parts"][part_index]["channels"]
        if [channel["name"] for channel in channels] != [channel_name]:
            failures.append(("shape", name, "%r holds %s, not the one channel %r" % (index_part, [c["name"] for c in channels], channel_name)))
            continue
        if PIXEL_TYPES.get(channels[0]["type"]) != "float":
            failures.append(("shape", name, "%r is %s, not float32" % (channel_name, PIXEL_TYPES.get(channels[0]["type"]))))
            continue
        try:
            raw = read_channel(exr, part_index, channel_name)
        except Exception as error:  # noqa: BLE001
            failures.append(("index", name, "%r: %s: %s" % (channel_name, type(error).__name__, error)))
            continue
        values = struct.unpack("<%df" % (len(raw) // 4), raw)
        present = sorted(set(values))
        if any(value != int(value) for value in present):
            failures.append(("index", name, "%r is not integral: %s" % (channel_name, present[:8])))
        if [int(value) for value in present] != expect["index_values"]:
            failures.append(("index", name, "%r holds %s, %s expected" % (channel_name, present, expect["index_values"])))
        indexes[layer] = hashlib.sha256(raw).hexdigest()

    if len(set(indexes.values())) > 1:
        failures.append(("index", name, "the rendered layers' indexes differ: %s" % indexes))
    digest = next(iter(indexes.values()), None)
    frame = expect["frame_of"](name)
    if digest is not None and frame is not None:
        observed.setdefault(frame, {})[name] = digest
    return {"file": name, "parts": names, "index_sha256": indexes}


def check_digests(observed, held, os_name, failures):
    for frame, by_file in sorted(observed.items(), key=lambda item: int(item[0])):
        digests = set(by_file.values())
        if len(digests) > 1:
            failures.append(("index", "frame %s" % frame, "the files of one runner differ: %s" % by_file))
        expected = (held.get(os_name) or {}).get(frame)
        seen = sorted(digests)[0]
        if expected is None:
            failures.append(("digest", "frame %s" % frame, "no digest held for %s; this runner gives %s" % (os_name, seen)))
        elif expected not in digests or len(digests) > 1:
            failures.append(("digest", "frame %s" % frame, "%s held for %s, this runner gives %s" % (expected, os_name, sorted(digests))))


def check_driven(path, held, failures):
    if not os.path.exists(path):
        failures.append(("driven", "driven.json", "missing"))
        return None
    with open(path, encoding="utf-8") as handle:
        driven = json.load(handle)
    if driven.get("autoexec"):
        failures.append(("driven", "driven.json", "Blender ran with scripts allowed: not as on a node"))
    for frame, values in sorted(held.items(), key=lambda item: int(item[0])):
        seen = driven.get("frames", {}).get(frame)
        if seen != values:
            failures.append(("driven", "frame %s" % frame, "%s held, %s seen" % (values, seen)))
    return driven


def check_validate(path, expect, forbidden, failures):
    if not os.path.exists(path):
        failures.append(("inventory", "validate.json", "missing"))
        return None
    with open(path, encoding="utf-8") as handle:
        text = handle.read()
    result = json.loads(text)

    if result.get("SceneEngine") != expect["scene_engine"]:
        failures.append(("inventory", "SceneEngine", "%r, %r expected" % (result.get("SceneEngine"), expect["scene_engine"])))
    if result.get("RenderedViewLayers") != expect["rendered_layers"]:
        failures.append(("inventory", "RenderedViewLayers", "%r, %r expected" % (result.get("RenderedViewLayers"), expect["rendered_layers"])))
    objects = [[item.get("Name"), item.get("Type"), item.get("PassIndex"), item.get("HideRender")] for item in result.get("Objects") or []]
    if objects != expect["objects"]:
        failures.append(("inventory", "Objects", "%r, %r expected" % (objects, expect["objects"])))
    drivers = result.get("ScriptedDrivers") or []
    patterns = expect["scripted_drivers"]
    if len(drivers) != len(patterns) or not all(
            driver.startswith(pattern["starts"]) and driver.endswith(pattern["ends"])
            for driver, pattern in zip(drivers, patterns)):
        failures.append(("inventory", "ScriptedDrivers", "%r, %r expected" % (drivers, patterns)))
    for name, value in expect["scene"].items():
        if name not in result or result[name] != value or isinstance(result[name], bool):
            failures.append(("inventory", name, "%r, %r expected" % (result.get(name), value)))

    messages = (result.get("Issues") or []) + (result.get("Warnings") or [])
    for wanted in expect["named_files"]:
        if not any(wanted in message for message in messages):
            failures.append(("paths", "validate.json", "no message names %s: %s" % (wanted, messages)))
    lower = text.lower()
    for check, value in forbidden:
        if value in lower:
            failures.append(("paths", "validate.json", "the runner's %s: %r" % (check, value)))
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--files", required=True)
    parser.add_argument("--expected", required=True)
    parser.add_argument("--os", required=True, choices=["linux", "windows", "macos"])
    parser.add_argument("--summary")
    parser.add_argument("--report")
    parser.add_argument("--record")
    args = parser.parse_args()

    with open(args.expected, encoding="utf-8") as handle:
        expected = json.load(handle)
    manifest_path = os.path.join(args.files, "manifest.json")
    if not os.path.exists(manifest_path):
        print("No manifest.json in %s: the render step wrote nothing to check." % args.files)
        return 1
    with open(manifest_path, encoding="utf-8") as handle:
        manifest = json.load(handle)

    failures = []
    observed = {}
    files = []
    expect = dict(expected, frame_of=lambda file_name: file_name.rsplit("-", 1)[-1].split(".")[0].lstrip("0") or None)

    cases = {case["name"]: case for case in manifest.get("cases", [])}
    for name in manifest.get("planned", []):
        if name not in cases or not cases[name].get("files"):
            failures.append(("shape", name, "no file was rendered"))
    for case in manifest.get("cases", []):
        for file_name in case.get("files", []):
            entry = check_file(os.path.join(args.files, file_name), expect, case.get("depth", "16"), failures, observed)
            if entry is not None:
                entry["case"] = case["name"]
                files.append(entry)
    missing = sorted(set(str(frame) for frame in expected["frames"]) - set(observed), key=int)
    if missing:
        failures.append(("index", "frames", "no index read for frames %s" % missing))

    check_digests(observed, expected["digests"], args.os, failures)
    driven = check_driven(os.path.join(args.files, "driven.json"), expected["driven"], failures)
    forbidden = forbidden_values(manifest)
    validate = check_validate(os.path.join(args.files, "validate.json"), expected, forbidden, failures)

    seen_digests = {frame: sorted(set(by_file.values()))[0] for frame, by_file in observed.items()}
    if args.record:
        with open(args.record, "w", encoding="utf-8") as handle:
            json.dump({args.os: dict(sorted(seen_digests.items(), key=lambda item: int(item[0])))}, handle, indent=2)
    report = {
        "os": args.os,
        "blender": manifest.get("blender"),
        "files": files,
        "digests": seen_digests,
        "driven": driven,
        "validate": validate,
        "failures": [{"check": check, "item": item, "detail": detail} for check, item, detail in failures],
    }
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    lines = ["## Render Blender check (%s)" % args.os, "", "Blender: %s" % (manifest.get("blender") or "?"), ""]
    lines.append("| File | Parts | Object index SHA-256 |")
    lines.append("|---|---|---|")
    for entry in files:
        lines.append("| %s | %s | %s |" % (entry["file"], ", ".join(entry["parts"]),
                                          ", ".join(sorted(set(entry["index_sha256"].values())))))
    lines.append("")
    lines.append("Index digests of this runner (held per operating system in expected.json):")
    lines.append("")
    lines.append("```json")
    lines.append(json.dumps({args.os: dict(sorted(seen_digests.items(), key=lambda item: int(item[0])))}, indent=2))
    lines.append("```")
    if driven is not None:
        lines.append("")
        lines.append("Driven values: `%s`" % json.dumps(driven.get("frames")))
    lines.append("")
    if failures:
        lines.append("### FAILED: %d finding(s)" % len(failures))
        lines.append("")
        for check, item, detail in failures:
            lines.append("- **%s** `%s`: %s" % (check, item, detail))
    else:
        lines.append("### Passed: the file's shape, the index digests of %s, the driven values and the inventory." % args.os)
    text = "\n".join(lines) + "\n"
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(text)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
