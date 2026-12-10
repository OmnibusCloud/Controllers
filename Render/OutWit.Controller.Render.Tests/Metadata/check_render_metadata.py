"""Reads every file the render-metadata harness rendered, byte for byte, and fails when one says
anything about the machine that rendered it.

    python check_render_metadata.py --files <folder> [--summary <markdown>] [--report <json>]

<folder> is what BlenderRunnerOutputMetadataTests wrote: manifest.json (the cases, the work folder,
the files), scene.json (the metadata fields of the pinned Blender) and the rendered files.

PNG files are read chunk by chunk (tEXt, zTXt, iTXt and iCCP decompressed; tIME; every other chunk
kept as bytes); EXR files header by header and attribute by attribute (every part of a multipart
file). No image library is used, so no field can be skipped. The checks, by name:

    path         a path of the runner or of the work copy, anywhere in the file
    host         the runner's host name, anywhere in the file
    user         the user's name, anywhere in the file
    date         a date: in a text or attribute, today's date in the metadata bytes, a PNG tIME
                 chunk, an EXR capDate or utcOffset attribute
    stamp-field  a field Blender writes when a use_stamp* setting is on (File, Date, Hostname, ...)
    burnt-in     the pixels differ from its pair: the same scene rendered with every field off
    multilayer   the multilayer case wrote no multilayer file
    file         a planned case has no file, or a file is not the format its case asked for

Cycles' own per-layer timings (cycles.<layer>.render_time, synchronization_time, total_time) are
reported as the known limit, not failed: Cycles writes them into every file (a PNG text chunk, an
EXR attribute) whatever the settings.
Exit code 0 when every check passes, 1 otherwise.
"""

import argparse
import datetime
import getpass
import json
import os
import platform
import re
import socket
import struct
import sys
import zlib

PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
EXR_MAGIC = 20000630

# The keys Blender writes for its stamp fields (BKE_stamp_info_callback).
STAMP_KEYS = {
    "File", "Note", "Date", "Marker", "Time", "Frame", "FrameRange", "Camera", "Lens", "Scene",
    "Strip", "RenderTime", "Memory", "Hostname",
}

DATE_ATTRIBUTES = {"capDate", "utcOffset"}

# The file format each RenderFormat of a case writes, where its name differs.
FILE_FORMATS = {"EXRMultiLayer": "EXR"}

LIMIT_KEY = re.compile(r"^cycles\..*\.(render_time|synchronization_time|total_time)$")

STRUCTURAL_KEYS = {
    "channels", "compression", "dataWindow", "displayWindow", "lineOrder", "pixelAspectRatio",
    "screenWindowCenter", "screenWindowWidth", "chunkCount",
}

DATE_PATTERNS = [
    re.compile(r"(?<!\d)(19|20)\d\d[-/:. ](0?[1-9]|1[0-2])[-/:. ](0?[1-9]|[12]\d|3[01])(?!\d)"),
    re.compile(r"(?<!\d)(0?[1-9]|[12]\d|3[01])[-/. ](0?[1-9]|1[0-2])[-/. ](19|20)\d\d(?!\d)"),
    re.compile(r"(?<!\d)(0?[1-9]|1[0-2])/(0?[1-9]|[12]\d|3[01])/(19|20)\d\d(?!\d)"),
]

DATE_FORMATS = ["%Y/%m/%d", "%Y-%m-%d", "%Y:%m:%d", "%Y.%m.%d", "%d/%m/%Y", "%m/%d/%Y", "%d.%m.%Y", "%Y%m%d"]


# ---------------------------------------------------------------------------------------------- PNG

def read_png(data):
    if data[:8] != PNG_SIGNATURE:
        raise ValueError("not a PNG file")
    chunks = []
    pos = 8
    while pos + 8 <= len(data):
        (length,) = struct.unpack(">I", data[pos:pos + 4])
        kind = data[pos + 4:pos + 8].decode("latin-1")
        body = data[pos + 8:pos + 8 + length]
        chunks.append((kind, body))
        pos += 12 + length
        if kind == "IEND":
            break
    texts = []
    findings = []
    metadata = bytearray()
    for kind, body in chunks:
        if kind == "IDAT":
            continue
        metadata += kind.encode("latin-1") + body
        if kind == "tEXt":
            key, _, value = body.partition(b"\0")
            texts.append((key.decode("latin-1"), value.decode("latin-1")))
        elif kind == "zTXt":
            key, _, rest = body.partition(b"\0")
            value = zlib.decompress(rest[1:]).decode("latin-1")
            texts.append((key.decode("latin-1"), value))
            metadata += value.encode("utf-8")
        elif kind == "iTXt":
            key, _, rest = body.partition(b"\0")
            compressed, rest = rest[0], rest[2:]
            _language, _, rest = rest.partition(b"\0")
            _translated, _, value = rest.partition(b"\0")
            value = zlib.decompress(value) if compressed else value
            texts.append((key.decode("utf-8", "replace"), value.decode("utf-8", "replace")))
            metadata += value
        elif kind == "iCCP":
            _name, _, rest = body.partition(b"\0")
            metadata += zlib.decompress(rest[1:])
        elif kind == "tIME":
            year, month, day, hour, minute, second = struct.unpack(">HBBBBB", body[:7])
            findings.append(("date", "PNG tIME chunk %04d-%02d-%02d %02d:%02d:%02d"
                             % (year, month, day, hour, minute, second)))
    return {
        "format": "PNG",
        "chunks": [kind for kind, _ in chunks],
        "texts": texts,
        "metadata": bytes(metadata),
        "findings": findings,
        "pixels": lambda: png_pixels(chunks),
    }


def png_pixels(chunks):
    """The unfiltered rows of a non-interlaced PNG."""
    header = next(body for kind, body in chunks if kind == "IHDR")
    width, height, depth, color, _compression, _filter, interlace = struct.unpack(">IIBBBBB", header)
    if interlace:
        raise ValueError("interlaced PNG")
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[color]
    stride = (width * channels * depth + 7) // 8
    step = max(1, channels * depth // 8)
    raw = zlib.decompress(b"".join(body for kind, body in chunks if kind == "IDAT"))
    rows = []
    previous = bytearray(stride)
    pos = 0
    for _ in range(height):
        kind = raw[pos]
        line = bytearray(raw[pos + 1:pos + 1 + stride])
        pos += 1 + stride
        for i in range(stride):
            left = line[i - step] if i >= step else 0
            up = previous[i]
            corner = previous[i - step] if i >= step else 0
            if kind == 1:
                line[i] = (line[i] + left) & 0xFF
            elif kind == 2:
                line[i] = (line[i] + up) & 0xFF
            elif kind == 3:
                line[i] = (line[i] + (left + up) // 2) & 0xFF
            elif kind == 4:
                guess = left + up - corner
                pa, pb, pc = abs(guess - left), abs(guess - up), abs(guess - corner)
                predictor = left if pa <= pb and pa <= pc else (up if pb <= pc else corner)
                line[i] = (line[i] + predictor) & 0xFF
        rows.append(bytes(line))
        previous = line
    return width, height, rows


# ---------------------------------------------------------------------------------------------- EXR

def cstring(data, pos):
    end = data.index(b"\0", pos)
    return data[pos:end].decode("utf-8", "replace"), end + 1


def read_exr(data):
    magic, version = struct.unpack_from("<ii", data, 0)
    if magic != EXR_MAGIC:
        raise ValueError("not an EXR file")
    multipart = bool(version & 0x1000)
    parts = []
    texts = []
    findings = []
    pos = 8
    while True:
        attributes = []
        while True:
            name, pos = cstring(data, pos)
            if name == "":
                break
            kind, pos = cstring(data, pos)
            (size,) = struct.unpack_from("<i", data, pos)
            pos += 4
            value = data[pos:pos + size]
            pos += size
            attributes.append((name, kind, value))
        if not attributes:
            break
        parts.append(attributes)
        if not multipart:
            break
    channels = []
    for attributes in parts:
        for name, kind, value in attributes:
            if name in DATE_ATTRIBUTES:
                findings.append(("date", "EXR attribute %s" % name))
            if kind == "string":
                texts.append((name, value.decode("utf-8", "replace")))
            elif kind == "stringvector":
                vpos = 0
                while vpos + 4 <= len(value):
                    (length,) = struct.unpack_from("<i", value, vpos)
                    texts.append((name, value[vpos + 4:vpos + 4 + length].decode("utf-8", "replace")))
                    vpos += 4 + length
            else:
                texts.append((name, None))
            if name == "channels" and kind == "chlist":
                cpos = 0
                while cpos < len(value) and value[cpos] != 0:
                    channel, cpos = cstring(value, cpos)
                    cpos += 16
                    channels.append(channel)
    return {
        "format": "EXR",
        "multipart": multipart,
        "parts": len(parts),
        "channels": channels,
        "texts": texts,
        "metadata": data[8:pos],
        "findings": findings,
        "pixels": None,
    }


def read_file(path):
    with open(path, "rb") as handle:
        data = handle.read()
    if data[:8] == PNG_SIGNATURE:
        info = read_png(data)
    elif len(data) >= 8 and struct.unpack_from("<i", data, 0)[0] == EXR_MAGIC:
        info = read_exr(data)
    else:
        raise ValueError("neither PNG nor EXR")
    info["data"] = data
    return info


# ------------------------------------------------------------------------------------- the forbidden

def variants(path):
    """A path as it may be written: either separator, without the trailing one, in lower case."""
    path = path.strip().rstrip("/\\")
    if len(path) < 4:
        return set()
    return {form.lower() for form in (path, path.replace("\\", "/"), path.replace("/", "\\"))}


def forbidden_values(manifest):
    """(check, value) pairs: what no file may hold."""
    values = set()
    for key in ("rootDir", "workDir", "homeDir", "tempDir"):
        for form in variants(manifest.get(key) or ""):
            values.add(("path", form))
    for path in manifest.get("blendFiles", []):
        for form in variants(path):
            values.add(("path", form))
    if manifest.get("rootDir"):
        values.add(("path", os.path.basename(manifest["rootDir"].rstrip("/\\")).lower()))
    for name in ("RUNNER_TEMP", "GITHUB_WORKSPACE", "RUNNER_TOOL_CACHE", "RUNNER_WORKSPACE", "HOME",
                 "USERPROFILE", "TEMP", "TMP", "TMPDIR", "APPDATA", "LOCALAPPDATA"):
        for form in variants(os.environ.get(name, "")):
            values.add(("path", form))

    hosts = {socket.gethostname(), platform.node(), os.environ.get("COMPUTERNAME", ""),
             os.environ.get("HOSTNAME", ""), os.environ.get("RUNNER_NAME", "")}
    for host in list(hosts):
        hosts.add(host.split(".")[0])
    for host in hosts:
        if len(host.strip()) >= 3:
            values.add(("host", host.strip().lower()))

    users = {os.environ.get(name, "") for name in ("USER", "USERNAME", "LOGNAME")}
    try:
        users.add(getpass.getuser())
    except Exception:  # noqa: BLE001 - no user database entry: the environment names are enough
        pass
    for user in users:
        if len(user.strip()) >= 3:
            values.add(("user", user.strip().lower()))
    return sorted(values)


def todays_dates():
    days = set()
    for now in (datetime.datetime.now(), datetime.datetime.now(datetime.timezone.utc)):
        for delta in (-1, 0, 1):
            days.add((now + datetime.timedelta(days=delta)).date())
    return sorted({day.strftime(fmt) for day in days for fmt in DATE_FORMATS})


# ------------------------------------------------------------------------------------------- checks

def check_file(info, forbidden, dates):
    findings = list(info["findings"])
    lower = info["data"].lower()
    for check, value in forbidden:
        for encoding in ("utf-8", "utf-16-le"):
            if value.encode(encoding) in lower:
                findings.append((check, "%r (%s)" % (value, encoding)))
                break
    metadata = info["metadata"].lower()
    for day in dates:
        if day.encode("ascii") in metadata:
            findings.append(("date", "today's date %r in the metadata" % day))
    for key, value in info["texts"]:
        if key in STAMP_KEYS:
            findings.append(("stamp-field", "%s = %r" % (key, value)))
        if value is not None and any(pattern.search(value) for pattern in DATE_PATTERNS):
            findings.append(("date", "%s = %r" % (key, value)))
    return findings


def same_pixels(first, second):
    width_a, height_a, rows_a = first
    width_b, height_b, rows_b = second
    if (width_a, height_a) != (width_b, height_b):
        return "sizes differ: %dx%d and %dx%d" % (width_a, height_a, width_b, height_b)
    differ = sum(1 for row_a, row_b in zip(rows_a, rows_b) if row_a != row_b)
    return None if differ == 0 else "%d of %d rows differ" % (differ, height_a)


def is_multilayer(info):
    return info.get("parts", 0) > 1 or any(channel.count(".") >= 2 for channel in info.get("channels", []))


def summary_keys(entry):
    shown = []
    for key, value in entry["keys"].items():
        if value is not None:
            shown.append("%s=%s" % (key, value))
        elif key not in STRUCTURAL_KEYS:
            shown.append(key)
    return ", ".join(shown).replace("|", "/") or "(none)"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--files", required=True)
    parser.add_argument("--summary")
    parser.add_argument("--report")
    args = parser.parse_args()

    manifest_path = os.path.join(args.files, "manifest.json")
    if not os.path.exists(manifest_path):
        print("No manifest.json in %s: the render step wrote nothing to check." % args.files)
        return 1
    with open(manifest_path, encoding="utf-8") as handle:
        manifest = json.load(handle)
    scene = {}
    scene_path = os.path.join(args.files, "scene.json")
    if os.path.exists(scene_path):
        with open(scene_path, encoding="utf-8") as handle:
            scene = json.load(handle)

    forbidden = forbidden_values(manifest)
    dates = todays_dates()
    failures = []
    files = []
    limits = set()
    pixels = {}

    cases = {case["name"]: case for case in manifest.get("cases", [])}
    pairs = {case["pair"] for case in manifest.get("cases", []) if case.get("pair")}
    for name in manifest.get("planned", []):
        if name not in cases or not cases[name].get("files"):
            failures.append(("file", name, "no file was rendered"))

    for case in manifest.get("cases", []):
        for file_name in case.get("files", []):
            try:
                info = read_file(os.path.join(args.files, file_name))
            except Exception as error:  # noqa: BLE001 - an unreadable file is a failed case
                failures.append(("file", file_name, "%s: %s" % (type(error).__name__, error)))
                continue
            expected_format = FILE_FORMATS.get(case["format"], case["format"])
            if info["format"] != expected_format:
                failures.append(("file", file_name, "is %s, the case asked for %s" % (info["format"], case["format"])))
            for check, detail in check_file(info, forbidden, dates):
                failures.append((check, file_name, detail))
            for key, _ in info["texts"]:
                if LIMIT_KEY.match(key):
                    limits.add(key)
            if (case["shape"] == "multilayer" or case["format"] == "EXRMultiLayer") and not is_multilayer(info):
                failures.append(("multilayer", file_name, "one part, channels %s" % info.get("channels")))
            if info["format"] == "PNG" and (case.get("pair") or case["name"] in pairs):
                pixels[case["name"]] = (file_name, info["pixels"]())
            files.append({
                "case": case["name"],
                "file": file_name,
                "format": info["format"],
                "parts": info.get("parts"),
                "chunks": info.get("chunks"),
                "keys": {key: (value[:120] if isinstance(value, str) else value) for key, value in info["texts"]},
            })

    for case in manifest.get("cases", []):
        if not case.get("pair") or case["name"] not in pixels:
            continue
        file_name, stamped = pixels[case["name"]]
        plain = pixels.get(case["pair"])
        if plain is None:
            failures.append(("burnt-in", file_name, "no render of %s to compare with" % case["pair"]))
            continue
        difference = same_pixels(stamped, plain[1])
        if difference is not None:
            failures.append(("burnt-in", file_name, "%s against %s" % (difference, plain[0])))

    report = {
        "blender": manifest.get("blender"),
        "fields": scene.get("fields"),
        "metadata_input_items": scene.get("metadata_input_items"),
        "forbidden": [{"check": check, "value": value} for check, value in forbidden],
        "files": files,
        "limits": sorted(limits),
        "failures": [{"check": check, "file": name, "detail": detail} for check, name, detail in failures],
    }
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)

    lines = ["## Render metadata (%s)" % platform.system(), ""]
    lines.append("Blender: %s" % (manifest.get("blender") or "?"))
    lines.append("")
    lines.append("Metadata fields of this Blender, all ON in the stamped scene: `%s`"
                 % ", ".join(scene.get("fields") or []))
    lines.append("")
    lines.append("| Case | File | Format | Parts | Keys left in the file |")
    lines.append("|---|---|---|---|---|")
    for entry in files:
        lines.append("| %s | %s | %s | %s | %s |" % (entry["case"], entry["file"], entry["format"],
                                                     entry["parts"] or "", summary_keys(entry)))
    lines.append("")
    lines.append("Checked against %d forbidden values (paths, host names, user names) and %d forms of today's date."
                 % (len(forbidden), len(dates)))
    if limits:
        lines.append("")
        lines.append("Known limit, not failed: Cycles writes `%s`." % "`, `".join(sorted(limits)))
    lines.append("")
    if failures:
        lines.append("### FAILED: %d finding(s)" % len(failures))
        lines.append("")
        for check, name, detail in failures:
            lines.append("- **%s** in `%s`: %s" % (check, name, detail))
    else:
        lines.append("### Passed: no file names the machine, its paths, its user or a date.")
    text = "\n".join(lines) + "\n"
    print(text)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as handle:
            handle.write(text)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
