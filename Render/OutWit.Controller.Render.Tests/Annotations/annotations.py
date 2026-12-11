"""render-annotations/1 and the image archive of Render.FrameBatch.Annotated, read without the controller.

The rows are parsed with the standard library, the masks decoded by pycocotools (COCO's own RLE), the
archive and its PNGs read byte by byte. check_annotated.py (one runner's files) and compare_annotated.py
(two or three operating systems) are built on it, and it is what a host that reads the format can follow:

- canonical(row), frame_digest(row), package_digest(rows): the label digests, recomputed from the rows;
- check_row(row): a row held to its own masks and to the format's rules;
- read_archive(data), png_chunks(data): the archive's entries and each PNG's chunks, held to the format;
- compare_rows(a, b): two copies of a frame, by digest, else by the tolerance rule for copies rendered on
  different platforms (Cycles' object index can differ there by a pixel or two on object boundaries).
"""

import hashlib
import json
import re
import struct
import zlib

import numpy as np
from pycocotools import mask as coco_mask

SCHEMA = "render-annotations/1"
ROW_KEYS = ["schema", "frame", "width", "height", "status", "layer", "image", "image_sha256", "index", "objects",
            "label_digest"]
INDEX_KEYS = ["integral", "values", "background_pixels"]
OBJECT_KEYS = ["pass_index", "pixels", "box", "rle"]
STATUSES = ["ok", "size_mismatch", "index_not_integral", "index_out_of_range", "image_invalid", "labels_too_large"]
FAULTS = ["download_failed", "blender_failed", "index_missing", "exr_unreadable", "archive_too_large",
          "annotations_too_large", "upload_failed"]

MAX_VALUE = 32767
MAX_OBJECTS = 4096
MAX_ROW_BYTES = 1024 * 1024
MAX_BLOB_BYTES = 64 * 1024 * 1024
MAX_ARCHIVE_BYTES = 256 * 1024 * 1024

ENTRY = re.compile(r"^images/frame_(-?\d{9,})\.png$")
KEPT_CHUNKS = {"IHDR", "IDAT", "IEND", "sRGB", "gAMA", "cHRM", "pHYs"}
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
DOS_DATE_1980 = (0 << 9) | (1 << 5) | 1


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def entry_name(frame):
    return "images/frame_%09d.png" % frame


# ------------------------------------------------------------------------------------------ digests

def canonical(row):
    """The canonical text of a row's labels: what its label digest is the SHA-256 of."""
    labels = {
        "frame": row["frame"],
        "width": row["width"],
        "height": row["height"],
        "index": {key: row["index"][key] for key in INDEX_KEYS},
        "objects": [{key: item[key] for key in OBJECT_KEYS}
                    for item in sorted(row["objects"], key=lambda item: item["pass_index"])],
    }
    return json.dumps(labels, separators=(",", ":"), ensure_ascii=True)


def frame_digest(row):
    return sha256(canonical(row).encode("utf-8"))


def package_digest(rows):
    """The package's label digest: the SHA-256 of the frames' digests, one a line, in frame order."""
    return sha256("".join(frame_digest(row) + "\n" for row in rows).encode("utf-8"))


# --------------------------------------------------------------------------------------------- rows

def parse_rows(data):
    """The rows of a blob, and the bytes of each line (with its line feed)."""
    if data and not data.endswith(b"\n"):
        raise ValueError("the blob does not end with a line feed")
    rows = []
    for line in data.split(b"\n")[:-1] if data else []:
        row = json.loads(line.decode("utf-8"), object_pairs_hook=_ordered)
        rows.append((row, len(line) + 1))
    return rows


def _ordered(pairs):
    keys = [key for key, _ in pairs]
    if len(set(keys)) != len(keys):
        raise ValueError("a key twice: %s" % keys)
    result = dict(pairs)
    result["__keys__"] = keys
    return result


def keys_of(value):
    return value.get("__keys__", [key for key in value if key != "__keys__"])


def decode_mask(rle, height, width):
    """An object's mask, height x width, from its compressed RLE (column-major, as COCO writes it)."""
    return coco_mask.decode({"size": [height, width], "counts": rle.encode("ascii")}).astype(bool)


def label_image(row):
    """The object index the row's masks give: pass_index per pixel, 0 for the background."""
    height, width = row["height"], row["width"]
    image = np.zeros((height, width), dtype=np.int32)
    for item in row["objects"]:
        mask = decode_mask(item["rle"], height, width)
        if (image[mask] != 0).any():
            raise ValueError("objects %d overlap" % item["pass_index"])
        image[mask] = item["pass_index"]
    return image


def check_row(row, line_bytes=0):
    """What is wrong with a row, as sentences; empty when nothing is."""
    problems = []
    if keys_of(row) != ROW_KEYS:
        return ["keys %s, not %s" % (keys_of(row), ROW_KEYS)]
    if row["schema"] != SCHEMA:
        problems.append("schema %r" % row["schema"])
    for key in ("frame", "width", "height"):
        if not isinstance(row[key], int) or isinstance(row[key], bool):
            problems.append("%s is not an integer" % key)
    if problems:
        return problems
    width, height = row["width"], row["height"]
    if width <= 0 or height <= 0:
        problems.append("size %dx%d" % (width, height))
    if row["status"] not in STATUSES:
        problems.append("status %r" % row["status"])
    if line_bytes > MAX_ROW_BYTES:
        problems.append("the line is %d bytes" % line_bytes)

    index = row["index"]
    if keys_of(index) != INDEX_KEYS:
        return problems + ["index keys %s" % keys_of(index)]
    values = index["values"]
    if not isinstance(index["integral"], bool):
        problems.append("integral is not a boolean")
    if values != sorted(set(values)) or any(not isinstance(v, int) or v < 0 or v > MAX_VALUE for v in values):
        problems.append("values are not ascending distinct integers in 0..%d" % MAX_VALUE)
    background = index["background_pixels"]
    if not isinstance(background, int) or background < 0 or background > width * height:
        problems.append("background_pixels %r" % background)

    objects = row["objects"]
    for item in objects:
        if keys_of(item) != OBJECT_KEYS:
            problems.append("object keys %s" % keys_of(item))
            return problems
    passes = [item["pass_index"] for item in objects]
    if passes != sorted(set(passes)) or any(p < 1 or p > MAX_VALUE for p in passes):
        problems.append("objects are not by ascending distinct pass_index in 1..%d" % MAX_VALUE)

    status = row["status"]
    if status == "ok":
        if row["image"] != entry_name(row["frame"]):
            problems.append("image %r" % row["image"])
        if not isinstance(row["image_sha256"], str) or not re.fullmatch(r"[0-9a-f]{64}", row["image_sha256"]):
            problems.append("image_sha256 %r" % row["image_sha256"])
        if not index["integral"]:
            problems.append("an ok row whose index is not integral")
        if len(objects) > MAX_OBJECTS:
            problems.append("%d objects" % len(objects))
        expected_values = ([0] if background > 0 else []) + passes
        if values != expected_values:
            problems.append("values %s, the objects and the background give %s" % (values[:20], expected_values[:20]))
        if background + sum(item["pixels"] for item in objects) != width * height:
            problems.append("the background and the objects do not cover the frame")
        for item in objects:
            mask = decode_mask(item["rle"], height, width)
            rle = coco_mask.encode(np.asfortranarray(mask.astype(np.uint8)))
            box = [int(round(v)) for v in coco_mask.toBbox(rle).tolist()]
            area = int(coco_mask.area(rle))
            counts = rle["counts"].decode("ascii") if isinstance(rle["counts"], bytes) else rle["counts"]
            if area != item["pixels"] or item["pixels"] <= 0:
                problems.append("object %d: %d pixels, its mask has %d" % (item["pass_index"], item["pixels"], area))
            if box != item["box"]:
                problems.append("object %d: box %s, its mask gives %s" % (item["pass_index"], item["box"], box))
            if counts != item["rle"]:
                problems.append("object %d: its RLE is not the one pycocotools writes for its mask" % item["pass_index"])
        try:
            label_image(row)
        except ValueError as error:
            problems.append(str(error))
    else:
        if row["image"] is not None or row["image_sha256"] is not None or objects:
            problems.append("a %s row with an image or objects" % status)
        if status == "size_mismatch" and (index["integral"] or values or background or row["layer"] is not None):
            problems.append("a size_mismatch row whose index was read")
        if status == "index_not_integral" and (index["integral"] or values):
            problems.append("an index_not_integral row with values")
        if status == "index_out_of_range" and (not index["integral"] or values):
            problems.append("an index_out_of_range row with values")
        if status in ("image_invalid", "labels_too_large") and not index["integral"]:
            problems.append("a %s row whose index is not integral" % status)

    if row["label_digest"] != frame_digest(row):
        problems.append("label_digest is not the digest of the row's labels")
    return problems


# ------------------------------------------------------------------------------------------ archive

def read_archive(data):
    """The archive's entries in file order, as (name, bytes), and what is wrong with it."""
    problems = []
    entries = []
    if len(data) > MAX_ARCHIVE_BYTES:
        problems.append("%d bytes" % len(data))
    end_at = len(data) - 22
    if end_at < 0 or struct.unpack_from("<I", data, end_at)[0] != 0x06054B50:
        return entries, ["no end record where it belongs (a comment, or not a zip)"]
    (_, disk, cd_disk, here, total, cd_size, cd_offset, comment) = struct.unpack_from("<IHHHHIIH", data, end_at)
    if disk or cd_disk or here != total or comment:
        problems.append("end record: disk %d/%d, entries %d/%d, comment %d" % (disk, cd_disk, here, total, comment))
    if cd_offset + cd_size != end_at:
        problems.append("the central directory does not end at the end record")

    position = 0
    for number in range(total):
        (signature, needed, flags, method, time, date, crc, csize, usize, name_length,
         extra_length) = struct.unpack_from("<IHHHHHIIIHH", data, position)
        name = data[position + 30:position + 30 + name_length].decode("ascii")
        body = data[position + 30 + name_length + extra_length:position + 30 + name_length + extra_length + csize]
        if signature != 0x04034B50:
            problems.append("entry %d: no local header" % number)
            break
        if (needed, flags, method, time, date, extra_length) != (10, 0, 0, 0, DOS_DATE_1980, 0):
            problems.append("entry %s: version %d, flags %d, method %d, time %d, date %d, extra %d"
                            % (name, needed, flags, method, time, date, extra_length))
        if csize != usize or zlib.crc32(body) & 0xFFFFFFFF != crc:
            problems.append("entry %s: sizes %d/%d or its CRC" % (name, csize, usize))
        entries.append((name, body, position))
        position += 30 + name_length + extra_length + csize
    if position != cd_offset:
        problems.append("bytes between the entries and the central directory")

    central = cd_offset
    for number, (name, body, offset) in enumerate(entries):
        (signature, made_by, needed, flags, method, time, date, crc, csize, usize, name_length, extra_length,
         comment_length, disk_start, internal, external, local) = struct.unpack_from("<IHHHHHHIIIHHHHHII", data, central)
        central_name = data[central + 46:central + 46 + name_length].decode("ascii")
        if (signature, made_by, needed, flags, method, time, date, extra_length, comment_length, disk_start, internal,
                external) != (0x02014B50, 20, 10, 0, 0, 0, DOS_DATE_1980, 0, 0, 0, 0, 0):
            problems.append("central entry %d is not as the format says" % number)
        if central_name != name or local != offset or csize != len(body) or usize != len(body):
            problems.append("central entry %d does not match its local header" % number)
        central += 46 + name_length + extra_length + comment_length

    frames = []
    for name, _, _ in entries:
        match = ENTRY.match(name)
        if not match:
            problems.append("entry name %r" % name)
        else:
            frames.append(int(match.group(1)))
    if frames != sorted(frames) or len(set(frames)) != len(frames):
        problems.append("entries are not in frame order, once each")
    return [(name, body) for name, body, _ in entries], problems


def png_chunks(data):
    """A PNG's chunk types in order, its header (width, height, depth, colour type, interlace), and what is
    wrong with it."""
    problems = []
    if not data.startswith(PNG_SIGNATURE):
        return [], None, ["not a PNG"]
    position = len(PNG_SIGNATURE)
    chunks = []
    header = None
    while position < len(data):
        (length,) = struct.unpack_from(">I", data, position)
        kind = data[position + 4:position + 8]
        body = data[position + 8:position + 8 + length]
        (crc,) = struct.unpack_from(">I", data, position + 8 + length)
        if zlib.crc32(kind + body) & 0xFFFFFFFF != crc:
            problems.append("chunk %r: its CRC" % kind)
        name = kind.decode("latin-1")
        chunks.append(name)
        if name == "IHDR":
            width, height, depth, colour, _, _, interlace = struct.unpack(">IIBBBBB", body)
            header = (width, height, depth, colour, interlace)
        position += 12 + length
        if name == "IEND":
            break
    if position != len(data):
        problems.append("bytes after IEND")
    if not chunks or chunks[0] != "IHDR" or chunks[-1] != "IEND":
        problems.append("chunks %s" % chunks)
    foreign = sorted(set(chunks) - KEPT_CHUNKS)
    if foreign:
        problems.append("chunks the filter drops: %s" % foreign)
    if header is not None and (header[2], header[3], header[4]) != (8, 2, 0):
        problems.append("not a non-interlaced 8-bit RGB PNG: %s" % (header,))
    return chunks, header, problems


# ----------------------------------------------------------------------------------- the comparison

def boundary(labels):
    """True where a pixel has a 4-neighbour of another value (the frame's edge counts as the same)."""
    edge = np.zeros(labels.shape, dtype=bool)
    edge[1:, :] |= labels[1:, :] != labels[:-1, :]
    edge[:-1, :] |= labels[:-1, :] != labels[1:, :]
    edge[:, 1:] |= labels[:, 1:] != labels[:, :-1]
    edge[:, :-1] |= labels[:, :-1] != labels[:, 1:]
    return edge


def compare_rows(a, b):
    """Two copies of one frame. "digest" when their label digests are equal; else "tolerance" when the
    owner's rule holds: the same objects; at most max(4, boundary pixels / 1000) pixels differ, each on a
    boundary in both copies; every pixel count within 2 and every box coordinate within 1; else "differ".
    The measures come with it."""
    if a["label_digest"] == b["label_digest"]:
        return {"agree": "digest"}
    result = {"agree": "differ"}
    if a["status"] != b["status"] or a["status"] != "ok" or (a["width"], a["height"]) != (b["width"], b["height"]):
        result["why"] = "status or size"
        return result
    objects_a = {item["pass_index"]: item for item in a["objects"]}
    objects_b = {item["pass_index"]: item for item in b["objects"]}
    labels_a = label_image(a)
    labels_b = label_image(b)
    differ = labels_a != labels_b
    boundary_a = boundary(labels_a)
    boundary_b = boundary(labels_b)
    boundary_pixels = int(min(boundary_a.sum(), boundary_b.sum()))
    limit = max(4, boundary_pixels // 1000)
    common = set(objects_a) & set(objects_b)
    count_delta = max((abs(objects_a[p]["pixels"] - objects_b[p]["pixels"]) for p in common), default=0)
    box_delta = max((max(abs(x - y) for x, y in zip(objects_a[p]["box"], objects_b[p]["box"])) for p in common),
                    default=0)
    result.update({
        "objects_differ": len(set(objects_a) ^ set(objects_b)),
        "pixels_differ": int(differ.sum()),
        "limit": limit,
        "boundary_pixels": boundary_pixels,
        "off_boundary_in_one": int((differ & ~(boundary_a & boundary_b)).sum()),
        "off_boundary_in_both": int((differ & ~boundary_a & ~boundary_b).sum()),
        "count_delta": int(count_delta),
        "box_delta": int(box_delta),
    })
    if (result["objects_differ"] == 0 and result["pixels_differ"] <= limit and result["off_boundary_in_one"] == 0
            and count_delta <= 2 and box_delta <= 1):
        result["agree"] = "tolerance"
    return result
