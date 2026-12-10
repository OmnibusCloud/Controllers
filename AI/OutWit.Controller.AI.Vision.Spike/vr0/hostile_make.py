"""Writes the hostile EXR files of the reader test, and cases.json describing them.

    python hostile_make.py --seed <64x64 multipart EXR from the rig> [--large <1024x1024 frame>] --out <folder>

Two sources:
- the seed, a real frame as R-4 reads it (Blender 5.1, multipart, Combined half + Object Index float,
  ZIP), cut, its offset tables broken, its compression and chunks lied about, and fuzzed;
- files written here from nothing (scanline, NONE): huge or overflowing windows, thousands of parts
  and channels, zero-size and negative windows, broken attributes.

Each case says the task size R-4 would hold it to, and what a correct reader does: "error" (refuse),
"read" (a valid file: the controls), "either" (fuzzed or merely strange files that may still be valid).
"""

import argparse
import json
import os
import random
import struct
import sys
import zlib

MAGIC = 20000630
LINES = {0: 1, 1: 1, 2: 1, 3: 16, 4: 32, 5: 16, 6: 32, 7: 32, 8: 32, 9: 256, 10: 256, 11: 32}
SIZES = {0: 4, 1: 2, 2: 4}
SEED = 20261210


# --------------------------------------------------------------------------- writing from nothing

def attribute(name, kind, value):
    return name.encode("latin-1") + b"\0" + kind.encode("latin-1") + b"\0" + struct.pack("<i", len(value)) + value


def chlist(channels):
    body = b"".join(name.encode("latin-1") + b"\0" + struct.pack("<iB3xii", ptype, 0, xs, ys)
                    for name, ptype, xs, ys in channels)
    return body + b"\0"


def box(x0, y0, x1, y1):
    return struct.pack("<iiii", x0, y0, x1, y1)


def standard_attributes(channels, compression, window, display=None):
    display = window if display is None else display
    return [
        ("channels", "chlist", chlist(channels)),
        ("compression", "compression", bytes([compression])),
        ("dataWindow", "box2i", box(*window)),
        ("displayWindow", "box2i", box(*display)),
        ("lineOrder", "lineOrder", b"\0"),
        ("pixelAspectRatio", "float", struct.pack("<f", 1.0)),
        ("screenWindowCenter", "v2f", struct.pack("<ff", 0.0, 0.0)),
        ("screenWindowWidth", "float", struct.pack("<f", 1.0)),
    ]


def header(attributes):
    return b"".join(attribute(*item) for item in attributes) + b"\0"


def line_bytes(channels, width):
    return sum(SIZES.get(ptype, 4) for _, ptype, _, _ in channels) * width


def zip_block(raw):
    """OpenEXR's ZIP: the bytes split into even and odd halves, a delta predictor, zlib; raw if no smaller."""
    half = (len(raw) + 1) // 2
    split = bytearray(len(raw))
    split[:half] = raw[0::2]
    split[half:] = raw[1::2]
    predicted = bytearray(split)
    for i in range(1, len(split)):
        predicted[i] = (split[i] - split[i - 1] + 128) & 0xFF
    packed = zlib.compress(bytes(predicted), 6)
    return packed if len(packed) < len(raw) else bytes(raw)


def pattern(size, salt):
    return bytes(((i * 7 + salt) % 13) * 9 for i in range(size))


def single_part(channels, window, display=None, compression=0, offsets="valid", chunks=None, extra=(),
                version=2, table_entries=None):
    """A scanline file. offsets: "valid" (one chunk per line block), "same" (every entry -> the first chunk),
    or None (no table, no chunks: a file that ends after its header)."""
    attrs = standard_attributes(channels, compression, window, display) + list(extra)
    head = struct.pack("<iI", MAGIC, version) + header(attrs)
    if offsets is None:
        return head
    width = window[2] - window[0] + 1
    height = window[3] - window[1] + 1
    lines = LINES.get(compression, 1)
    count = table_entries if table_entries is not None else (height + lines - 1) // lines
    table_size = 8 * count
    start = len(head) + table_size
    payload = b"\0" * (line_bytes(channels, width) * lines)
    if chunks is None:
        if offsets == "same":
            chunks = [struct.pack("<ii", window[1], len(payload)) + payload]
        elif compression == 3:
            chunks = []
            for i in range(count):
                rows = min(lines, height - i * lines)
                block = zip_block(pattern(line_bytes(channels, width) * rows, i))
                chunks.append(struct.pack("<ii", window[1] + i * lines, len(block)) + block)
        else:
            chunks = [struct.pack("<ii", window[1] + i * lines, len(payload)) + payload for i in range(count)]
    entries = []
    position = start
    for chunk in chunks:
        entries.append(position)
        position += len(chunk)
    if offsets == "same":
        entries = [start] * count
    return head + b"".join(struct.pack("<Q", e) for e in entries) + b"".join(chunks)


def multi_part(parts, version=2 | 0x1000, chunk_count_override=None, chunks="valid", compression=0):
    """A multipart scanline file (NONE or ZIP): parts is a list of (name, channels, window)."""
    lines = LINES[compression]
    heads = []
    counts = []
    for number, (name, channels, window) in enumerate(parts):
        height = window[3] - window[1] + 1
        blocks_needed = (height + lines - 1) // lines
        count = blocks_needed if chunk_count_override is None else chunk_count_override
        counts.append(blocks_needed)
        attrs = standard_attributes(channels, compression, window) + [
            ("name", "string", name.encode("latin-1")),
            ("type", "string", b"scanlineimage"),
            ("chunkCount", "int", struct.pack("<i", count)),
        ]
        heads.append(header(attrs))
    head = struct.pack("<iI", MAGIC, version) + b"".join(heads) + b"\0"
    if chunks is None:
        return head
    blocks = []
    for number, (name, channels, window) in enumerate(parts):
        width = window[2] - window[0] + 1
        height = window[3] - window[1] + 1
        for block in range(counts[number]):
            rows = min(lines, height - block * lines)
            raw = pattern(line_bytes(channels, width) * rows, block + number)
            payload = zip_block(raw) if compression == 3 else raw
            blocks.append((number, struct.pack("<iii", number, window[1] + block * lines, len(payload)) + payload))
    table_size = 8 * sum(counts)
    position = len(head) + table_size
    tables = []
    for number, block in blocks:
        tables.append(struct.pack("<Q", position))
        position += len(block)
    return head + b"".join(tables) + b"".join(block for _, block in blocks)


INDEX = [("ViewLayer.Object Index.X", 2, 1, 1)]
RGBA = [("ViewLayer.Combined.A", 1, 1, 1), ("ViewLayer.Combined.B", 1, 1, 1),
        ("ViewLayer.Combined.G", 1, 1, 1), ("ViewLayer.Combined.R", 1, 1, 1)]


# --------------------------------------------------------------------------- reading the seed

def cstring(data, pos):
    end = data.index(b"\0", pos)
    return data[pos:end].decode("latin-1"), end + 1


def parse(data):
    """The seed's layout: every attribute's place, the offset tables, and every chunk."""
    _, version = struct.unpack_from("<iI", data, 0)
    multipart = bool(version & 0x1000)
    pos = 8
    parts = []
    while True:
        start = pos
        attributes = {}
        while True:
            name, pos = cstring(data, pos)
            if name == "":
                break
            kind, pos = cstring(data, pos)
            (size,) = struct.unpack_from("<i", data, pos)
            attributes[name] = {"kind": kind, "size_at": pos, "at": pos + 4, "size": size}
            pos += 4 + size
        if not attributes:
            break
        parts.append({"start": start, "end": pos, "attributes": attributes})
        if not multipart:
            break
    headers_end = pos
    tables = []
    position = headers_end
    for part in parts:
        attrs = part["attributes"]
        if "chunkCount" in attrs:
            (count,) = struct.unpack_from("<i", data, attrs["chunkCount"]["at"])
        else:
            x0, y0, x1, y1 = struct.unpack_from("<iiii", data, attrs["dataWindow"]["at"])
            count = (y1 - y0 + 1 + LINES[data[attrs["compression"]["at"]]] - 1) // LINES[data[attrs["compression"]["at"]]]
        entries = list(struct.unpack_from("<%dQ" % count, data, position))
        tables.append({"at": position, "count": count, "entries": entries})
        position += 8 * count
    return {"multipart": multipart, "parts": parts, "headers_end": headers_end, "tables": tables,
            "tables_end": position}


def patched(data, at, value):
    out = bytearray(data)
    out[at:at + len(value)] = value
    return bytes(out)


def with_table(data, layout, part, entries):
    table = layout["tables"][part]
    return patched(data, table["at"], b"".join(struct.pack("<Q", e & 0xFFFFFFFFFFFFFFFF) for e in entries))


# --------------------------------------------------------------------------- the cases

def seed_cases(seed, layout, rng):
    cases = []

    def case(group, name, data, expect="error"):
        cases.append((group, name, data, expect, [64, 64]))

    parts = layout["parts"]
    tables = layout["tables"]
    first_chunk = min(tables[0]["entries"])
    head_size = 12 if layout["multipart"] else 8

    case("control", "seed", seed, "read")

    points = sorted({0, 1, 4, 7, 8, 9, 24, (parts[0]["start"] + parts[0]["end"]) // 2, parts[0]["end"],
                     (parts[-1]["start"] + parts[-1]["end"]) // 2, layout["headers_end"] - 1, layout["headers_end"],
                     layout["headers_end"] + 4, (layout["headers_end"] + layout["tables_end"]) // 2,
                     layout["tables_end"], layout["tables_end"] + 4, first_chunk + head_size + 10,
                     len(seed) // 2, len(seed) - 100, len(seed) - 1})
    for point in points:
        case("truncated", "at-%d" % point, seed[:point])

    entries = tables[0]["entries"]
    case("offsets", "first-beyond-eof", with_table(seed, layout, 0, [len(seed) + 1000] + entries[1:]))
    case("offsets", "all-at-2^40", with_table(seed, layout, 0, [1 << 40] * len(entries)))
    case("offsets", "first-zero", with_table(seed, layout, 0, [0] + entries[1:]), "either")
    case("offsets", "first-negative", with_table(seed, layout, 0, [-1] + entries[1:]))
    case("offsets", "all-the-same-chunk", with_table(seed, layout, 0, [entries[0]] * len(entries)), "either")
    case("offsets", "reversed", with_table(seed, layout, 0, list(reversed(entries))), "either")
    case("offsets", "into-the-header", with_table(seed, layout, 0, [8] + entries[1:]))
    case("offsets", "last-byte", with_table(seed, layout, 0, [len(seed) - 1] + entries[1:]))
    case("offsets", "at-2^62", with_table(seed, layout, 0, [1 << 62] + entries[1:]))
    zeroed = seed
    for number in range(len(tables)):
        zeroed = with_table(zeroed, layout, number, [0] * tables[number]["count"])
    case("offsets", "every-table-zeroed", zeroed, "either")
    if len(tables) > 1 and tables[0]["count"] == tables[1]["count"]:
        swapped = with_table(seed, layout, 0, tables[1]["entries"])
        swapped = with_table(swapped, layout, 1, tables[0]["entries"])
        case("offsets", "parts-swapped", swapped, "either")

    compression_at = parts[0]["attributes"]["compression"]["at"]
    for name, value in (("255", 255), ("dwaa", 8), ("dwab", 9), ("piz", 4), ("none", 0), ("zips", 2),
                        ("b44", 6), ("pxr24", 5), ("rle", 1), ("lj2k", 12), ("zstd", 13), ("htj2k32", 11)):
        # PXR24 keeps half data as zlib-compressed bytes of the same size: the ZIP chunks decode as
        # PXR24 without an error, to other pixels. Only a codec pin tells.
        expect = "either" if name == "pxr24" else "error"
        case("compression", "part0-says-" + name, patched(seed, compression_at, bytes([value])), expect)
    if len(parts) > 1:
        case("compression", "part1-says-255", patched(seed, parts[1]["attributes"]["compression"]["at"], bytes([255])))

    chunk = first_chunk
    (size,) = struct.unpack_from("<i", seed, chunk + head_size - 4)
    garbage = bytes(rng.getrandbits(8) for _ in range(size))
    case("chunks", "zlib-garbage", patched(seed, chunk + head_size, garbage))
    bomb = zlib.compress(b"\0" * (64 * 1024 * 1024), 9)
    bomb_head = (struct.pack("<iii", 0, 0, len(bomb)) if layout["multipart"] else struct.pack("<ii", 0, len(bomb)))
    bombed = seed + bomb_head + bomb
    bombed = with_table(bombed, layout, 0, [len(seed)] + entries[1:])
    case("chunks", "zlib-bomb-64MiB", bombed)
    case("chunks", "size-2^31-1", patched(seed, chunk + head_size - 4, struct.pack("<i", 0x7FFFFFFF)))
    case("chunks", "size-negative", patched(seed, chunk + head_size - 4, struct.pack("<i", -1)))
    case("chunks", "size-zero", patched(seed, chunk + head_size - 4, struct.pack("<i", 0)))
    case("chunks", "y-1000", patched(seed, chunk + head_size - 8, struct.pack("<i", 1000)))
    if layout["multipart"]:
        case("chunks", "part-7", patched(seed, chunk, struct.pack("<i", 7)))
        case("chunks", "part-negative", patched(seed, chunk, struct.pack("<i", -1)))
    case("chunks", "size-past-eof", patched(seed, chunk + head_size - 4, struct.pack("<i", len(seed))))

    window_at = parts[0]["attributes"]["dataWindow"]["at"]
    case("windows", "seed-part0-65535sq", patched(seed, window_at, box(0, 0, 65535, 65535)))
    case("windows", "seed-part0-width-0", patched(seed, window_at, box(0, 0, -1, 63)))
    case("windows", "seed-part0-negative", patched(seed, window_at, box(0, 0, -2, -2)))

    head_end = layout["tables_end"]
    for number in range(40):
        data = bytearray(seed)
        flips = rng.randint(1, 16)
        limit = head_end if number % 2 == 0 else len(seed)
        for _ in range(flips):
            data[rng.randrange(8, limit)] = rng.getrandbits(8)
        case("fuzz", "%02d-%s-%d-bytes" % (number, "header" if number % 2 == 0 else "anywhere", flips), bytes(data), "either")
    return cases


def crafted_cases():
    cases = []

    def case(group, name, data, expect="error", task=(64, 64)):
        cases.append((group, name, data, expect, list(task)))

    valid = (0, 0, 63, 63)
    case("control", "crafted-zip-64", single_part(INDEX, valid, compression=3), "read")
    case("control", "crafted-multipart-zip-64", multi_part([("ViewLayer.Combined", RGBA, valid),
                                                            ("ViewLayer.Object Index", INDEX, valid)], compression=3), "read")
    case("codec", "crafted-none-64", single_part(INDEX, valid), "either")
    case("codec", "crafted-multipart-none-64", multi_part([("ViewLayer.Combined", RGBA, valid),
                                                           ("ViewLayer.Object Index", INDEX, valid)]), "either")

    case("dimensions", "65536sq-float", single_part(INDEX, (0, 0, 65535, 65535), offsets="same"))
    case("dimensions", "20000sq-float", single_part(INDEX, (0, 0, 19999, 19999), offsets="same"))
    many = [("c%02d" % i, 2, 1, 1) for i in range(16)]
    case("dimensions", "4096sq-16-float-channels", single_part(many, (0, 0, 4095, 4095), offsets="same"))
    case("dimensions", "width-2^20+1", single_part(INDEX, (0, 0, 1 << 20, 0), offsets=None))
    case("dimensions", "height-2^20+1", single_part(INDEX, (0, 0, 0, 1 << 20), offsets=None))
    case("dimensions", "1x2^20-table-cut", single_part(INDEX, (0, 0, 0, (1 << 20) - 1), offsets=None) + b"\0" * 100)
    case("dimensions", "int-overflow", single_part(INDEX, (-2 ** 31, -2 ** 31, 2 ** 31 - 1, 2 ** 31 - 1), offsets=None))
    case("dimensions", "xmax-int-max", single_part(INDEX, (0, 0, 2 ** 31 - 1, 0), offsets=None))
    case("dimensions", "display-window-huge", single_part(INDEX, valid, display=(-2 ** 31, -2 ** 31, 2 ** 31 - 1, 2 ** 31 - 1)), "either")

    one = (0, 0, 0, 0)
    case("parts", "5000-parts", multi_part([("p%04d" % i, INDEX, one) for i in range(5000)]))
    case("parts", "1000-parts", multi_part([("p%04d" % i, INDEX, one) for i in range(1000)]), "either")
    case("parts", "chunkcount-int-max", multi_part([("p", INDEX, valid)], chunk_count_override=2 ** 31 - 1, chunks=None))
    case("parts", "chunkcount-negative", multi_part([("p", INDEX, valid)], chunk_count_override=-1, chunks=None))
    case("parts", "chunkcount-5-for-64-lines", multi_part([("p", INDEX, valid)], chunk_count_override=5))
    case("parts", "second-header-missing",
         multi_part([("a", INDEX, valid), ("b", INDEX, valid)], chunks=None)[:-1][:-200])
    deep = struct.pack("<iI", MAGIC, 2 | 0x1000) + header(standard_attributes(INDEX, 0, valid) + [
        ("name", "string", b"p"), ("type", "string", b"deepscanline"), ("chunkCount", "int", struct.pack("<i", 64)),
        ("version", "int", struct.pack("<i", 1))]) + b"\0"
    case("parts", "deep-part", deep + b"\0" * 600)
    odd = struct.pack("<iI", MAGIC, 2 | 0x1000) + header(standard_attributes(INDEX, 0, valid) + [
        ("name", "string", b"p"), ("type", "string", b"nonsense"), ("chunkCount", "int", struct.pack("<i", 64))]) + b"\0"
    case("parts", "unknown-part-type", odd + b"\0" * 600)
    nameless = struct.pack("<iI", MAGIC, 2 | 0x1000) + header(standard_attributes(INDEX, 0, valid) + [
        ("type", "string", b"scanlineimage"), ("chunkCount", "int", struct.pack("<i", 64))]) + b"\0"
    case("parts", "part-without-name", nameless + b"\0" * 600)
    case("parts", "two-parts-one-name", multi_part([("same", INDEX, valid), ("same", INDEX, valid)]))

    case("windows", "width-0", single_part(INDEX, (0, 0, -1, 63), offsets=None) + b"\0" * 64)
    case("windows", "height-0", single_part(INDEX, (0, 0, 63, -1), offsets=None) + b"\0" * 64)
    case("windows", "width-negative", single_part(INDEX, (0, 0, -2, 63), offsets=None) + b"\0" * 64)
    case("windows", "both-zero", single_part(INDEX, (5, 5, 4, 4), offsets=None) + b"\0" * 64)
    case("windows", "negative-origin-64", single_part(INDEX, (-10, -10, 53, 53)), "either")
    case("windows", "display-inverted", single_part(INDEX, valid, display=(63, 63, 0, 0)), "either")
    case("windows", "data-outside-display", single_part(INDEX, (1000, 1000, 1063, 1063), display=valid), "either")

    case("attributes", "5000-channels", single_part([("c%04d" % i, 2, 1, 1) for i in range(5000)], (0, 0, 3, 3)))
    case("attributes", "pixel-type-7", single_part([("ViewLayer.Object Index.X", 7, 1, 1)], valid))
    case("attributes", "sampling-0", single_part([("ViewLayer.Object Index.X", 2, 0, 0)], valid))
    case("attributes", "sampling-2^30", single_part([("ViewLayer.Object Index.X", 2, 1 << 30, 1 << 30)], valid))
    case("attributes", "duplicate-channels", single_part(INDEX + INDEX, valid))
    base = single_part(INDEX, valid)
    case("attributes", "attribute-size-int-max",
         struct.pack("<iI", MAGIC, 2) + b"channels\0chlist\0" + struct.pack("<i", 0x7FFFFFFF) + b"\0" * 100)
    case("attributes", "attribute-size-negative",
         struct.pack("<iI", MAGIC, 2) + b"channels\0chlist\0" + struct.pack("<i", -5) + b"\0" * 100)
    case("attributes", "name-without-end", struct.pack("<iI", MAGIC, 2) + b"A" * (1 << 20))
    case("attributes", "20000-attributes", struct.pack("<iI", MAGIC, 2) + header(
        standard_attributes(INDEX, 0, valid) + [("x%05d" % i, "int", struct.pack("<i", i)) for i in range(20000)]))
    case("attributes", "long-name-without-flag", struct.pack("<iI", MAGIC, 2) + header(
        standard_attributes(INDEX, 0, valid) + [("n" * 300, "int", struct.pack("<i", 1))]) + b"\0" * 600)
    case("attributes", "type-name-40", struct.pack("<iI", MAGIC, 2) + header(
        standard_attributes(INDEX, 0, valid) + [("x", "t" * 40, struct.pack("<i", 1))]) + b"\0" * 600)
    without = [item for item in standard_attributes(INDEX, 0, valid)]
    for missing in ("channels", "compression", "dataWindow", "displayWindow", "lineOrder"):
        attrs = [item for item in without if item[0] != missing]
        case("attributes", "missing-" + missing, struct.pack("<iI", MAGIC, 2) + header(attrs) + b"\0" * 600)
    attrs = [(n, k, (b"\x09" if n == "lineOrder" else v)) for n, k, v in without]
    case("attributes", "line-order-9", struct.pack("<iI", MAGIC, 2) + header(attrs) + b"\0" * 600)
    case("attributes", "chlist-without-end", struct.pack("<iI", MAGIC, 2) + attribute(
        "channels", "chlist", chlist(INDEX)[:-1]) + b"\0" * 600)
    case("attributes", "tiled-flag-no-tiles", patched(base, 4, struct.pack("<I", 2 | 0x200)))
    tiled = struct.pack("<iI", MAGIC, 2 | 0x200) + header(standard_attributes(INDEX, 0, valid) + [
        ("tiles", "tiledesc", struct.pack("<IIB", 0, 0, 0))]) + b"\0" * 600
    case("attributes", "tiles-0x0", tiled)
    case("attributes", "deep-flag", patched(base, 4, struct.pack("<I", 2 | 0x800)))
    case("attributes", "version-3", patched(base, 4, struct.pack("<I", 3)))
    case("attributes", "unknown-flag-bits", patched(base, 4, struct.pack("<I", 2 | 0x10000)))
    case("attributes", "empty-file", b"")
    case("attributes", "magic-only", struct.pack("<i", MAGIC))
    case("attributes", "png-bytes", b"\x89PNG\r\n\x1a\n" + b"\0" * 100)
    return cases


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--seed", required=True)
    parser.add_argument("--large")
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    with open(args.seed, "rb") as handle:
        seed = handle.read()
    layout = parse(seed)
    rng = random.Random(SEED)
    cases = seed_cases(seed, layout, rng) + crafted_cases()
    if args.large and os.path.exists(args.large):
        with open(args.large, "rb") as handle:
            cases.append(("control", "large-1024", handle.read(), "read", [1024, 1024]))

    os.makedirs(args.out, exist_ok=True)
    manifest = []
    for group, name, data, expect, task in cases:
        file = "%s--%s.exr" % (group, name)
        with open(os.path.join(args.out, file), "wb") as handle:
            handle.write(data)
        manifest.append({"file": file, "group": group, "name": name, "expect": expect, "task": task,
                         "bytes": len(data)})
    with open(os.path.join(args.out, "cases.json"), "w", encoding="utf-8") as handle:
        json.dump(manifest, handle, indent=1)
    summary = {
        "cases": len(manifest),
        "seed": {"multipart": layout["multipart"], "parts": len(layout["parts"]),
                 "chunks": [t["count"] for t in layout["tables"]], "bytes": len(seed)},
        "largest_case_bytes": max(item["bytes"] for item in manifest),
    }
    print("hostile: " + json.dumps(summary))
    return 0


if __name__ == "__main__":
    sys.exit(main())
