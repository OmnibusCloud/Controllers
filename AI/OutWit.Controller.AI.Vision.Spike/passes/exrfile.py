"""What an EXR file holds: its header read by hand, its pixels read by the reference OpenEXR library.

The header is parsed here (magic, flags, channel list, compression, data window), so the facts
about the file do not depend on any reader. The pixels come from the OpenEXR Python bindings,
the reference the .NET readers are held to.
"""

import hashlib
import json
import os
import struct

import numpy as np

MAGIC = 20000630

COMPRESSIONS = {
    0: "NONE", 1: "RLE", 2: "ZIPS", 3: "ZIP", 4: "PIZ", 5: "PXR24", 6: "B44", 7: "B44A",
    8: "DWAA", 9: "DWAB", 10: "HTJ2K256", 11: "HTJ2K32", 12: "LJ2K", 13: "ZSTD",
}

PIXEL_TYPES = {0: "uint", 1: "half", 2: "float"}

# The channels a dataset needs, by the end of their names: "<view layer>.<pass>.<channel>".
COMBINED = (".Combined.R", ".Combined.G", ".Combined.B", ".Combined.A")
# Blender 5 names the object index pass "Object Index" in the file; earlier versions wrote "IndexOB".
INDEXES = (".Object Index.X", ".IndexOB.X")


def _cstring(data, pos):
    end = data.index(b"\0", pos)
    return data[pos:end].decode("utf-8", "replace"), end + 1


def _attributes(data, pos):
    """The attributes of one header, up to the null byte that ends it."""
    attributes = []
    while True:
        name, pos = _cstring(data, pos)
        if name == "":
            return attributes, pos
        kind, pos = _cstring(data, pos)
        (size,) = struct.unpack_from("<i", data, pos)
        pos += 4
        attributes.append((name, kind, data[pos:pos + size]))
        pos += size


def _part(attributes):
    part = {"channels": [], "attributes": {}, "strings": {}}
    for name, kind, value in attributes:
        part["attributes"][name] = kind
        if name == "channels" and kind == "chlist":
            cpos = 0
            while cpos < len(value) and value[cpos] != 0:
                cname, cpos = _cstring(value, cpos)
                pixel_type, _linear, x_sampling, y_sampling = struct.unpack_from("<iB3xii", value, cpos)
                cpos += 16
                part["channels"].append({
                    "name": cname,
                    "type": PIXEL_TYPES.get(pixel_type, str(pixel_type)),
                    "sampling": [x_sampling, y_sampling],
                })
        elif name == "compression":
            part["compression"] = COMPRESSIONS.get(value[0], str(value[0]))
        elif name == "dataWindow":
            x0, y0, x1, y1 = struct.unpack_from("<iiii", value, 0)
            part["data_window"] = [x0, y0, x1, y1]
            part["width"] = x1 - x0 + 1
            part["height"] = y1 - y0 + 1
        elif kind == "string":
            # Every text a renderer leaves in the header (Blender's metadata: file, date, render time, ...).
            part["strings"][name] = value.decode("utf-8", "replace")[:200]
    return part


def read_header(path):
    """Every part's header: a multipart file (what Blender 5 writes for a multilayer EXR) has one per pass."""
    with open(path, "rb") as handle:
        data = handle.read(4 * 1024 * 1024)
    magic, version = struct.unpack_from("<ii", data, 0)
    if magic != MAGIC:
        return {"is_exr": False}
    header = {
        "is_exr": True,
        "version": version & 0xFF,
        "tiled": bool(version & 0x200),
        "long_names": bool(version & 0x400),
        "deep": bool(version & 0x800),
        "multipart": bool(version & 0x1000),
        "parts": [],
    }
    pos = 8
    while True:
        attributes, pos = _attributes(data, pos)
        if not attributes:
            break
        header["parts"].append(_part(attributes))
        if not header["multipart"]:
            break
    first = header["parts"][0] if header["parts"] else {}
    header["channels"] = [dict(channel, part=part.get("strings", {}).get("name", ""))
                          for part in header["parts"] for channel in part["channels"]]
    header["compression"] = first.get("compression")
    header["compressions"] = sorted({part.get("compression") for part in header["parts"]})
    header["width"] = first.get("width")
    header["height"] = first.get("height")
    header["strings"] = first.get("strings", {})
    header["part_names"] = [part.get("strings", {}).get("name", "") for part in header["parts"]]
    return header


def read_pixels(path):
    """Every channel of every part as a numpy array, by its full name."""
    import OpenEXR  # noqa: PLC0415 - only the analysis needs the bindings

    result = {}
    with OpenEXR.File(path, separate_channels=True) as handle:
        parts = list(getattr(handle, "parts", []) or [None])
        for index, part in enumerate(parts):
            channels = getattr(part, "channels", None) if part is not None else None
            if channels is None or callable(channels):
                channels = handle.channels(index)
            part_name = ""
            try:
                part_name = part.name() if part is not None and callable(getattr(part, "name", None)) else ""
            except Exception:  # noqa: BLE001
                part_name = ""
            for name, channel in channels.items():
                full = name if ("." in name or not part_name) else part_name + "." + name
                pixels = np.asarray(channel.pixels)
                if pixels.ndim == 3:
                    for plane, suffix in enumerate("RGBA"[:pixels.shape[2]]):
                        result[full + "." + suffix] = pixels[:, :, plane]
                else:
                    result[full] = pixels
    return result


def find(channels, suffix):
    for name in channels:
        if name.endswith(suffix):
            return name
    return None


def find_index(channels):
    for suffix in INDEXES:
        name = find(channels, suffix)
        if name is not None:
            return name
    return None


def as_float32(array):
    return np.ascontiguousarray(array.astype("<f4", copy=False))


def digest(array):
    return hashlib.sha256(as_float32(array).tobytes()).hexdigest()


def boxes(index):
    """The box of every object index value present: [x0, y0, x1, y1], inclusive, and its pixel count."""
    found = {}
    for value in np.unique(index):
        if value == 0:
            continue
        ys, xs = np.nonzero(index == value)
        found[str(int(value)) if float(value).is_integer() else repr(float(value))] = {
            "box": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
            "pixels": int(len(xs)),
        }
    return found


def analyse(path):
    """The facts of one file: header, the index channel's exactness, digests of the channels."""
    info = {"file": os.path.basename(path), "bytes": os.path.getsize(path)}
    info["header"] = read_header(path)
    if not info["header"].get("is_exr"):
        return info
    names = [channel["name"] for channel in info["header"]["channels"]]
    info["layers"] = sorted({name.rsplit(".", 1)[0] for name in names if "." in name})
    info["multilayer"] = any(name.count(".") >= 2 for name in names)
    try:
        channels = read_pixels(path)
    except Exception as error:  # noqa: BLE001 - a file the reference cannot read is a finding
        info["pixels_error"] = type(error).__name__ + ": " + str(error)
        return info

    index_name = find_index(channels)
    info["index_channel"] = index_name
    if index_name is not None:
        index = channels[index_name]
        values = index.astype(np.float64)
        finite = bool(np.all(np.isfinite(values)))
        integral = finite and bool(np.all(values == np.floor(values)))
        unique, counts = np.unique(values, return_counts=True)
        info["index"] = {
            "dtype": str(index.dtype),
            "integral": integral,
            "unique": [float(v) for v in unique[:32]],
            "unique_count": int(len(unique)),
            "counts": [int(c) for c in counts[:32]],
            "sha256": digest(index),
            "boxes": boxes(values) if integral else None,
        }

    combined = [find(channels, suffix) for suffix in COMBINED]
    if all(name is not None for name in combined):
        stacked = np.stack([as_float32(channels[name]) for name in combined])
        info["combined"] = {
            "dtype": str(channels[combined[0]].dtype),
            "sha256": hashlib.sha256(stacked.tobytes()).hexdigest(),
        }
    crypto = [name for name in channels if "Crypto" in name]
    if crypto:
        info["cryptomatte_channels"] = len(crypto)
    return info


def write_reference(path):
    """Beside x.exr: x.ref.json, and x.<n>.f32 with the float32 values of the channels a reader must give."""
    channels = read_pixels(path)
    base = path[:-4]
    reference = {"file": os.path.basename(path), "channels": {}}
    wanted = [find(channels, suffix) for suffix in COMBINED] + [find_index(channels)]
    for number, name in enumerate(name for name in wanted if name is not None):
        array = as_float32(channels[name])
        raw = "%s.%d.f32" % (base, number)
        with open(raw, "wb") as handle:
            handle.write(array.tobytes())
        reference["channels"][name] = {
            "dtype": str(channels[name].dtype),
            "width": int(array.shape[1]),
            "height": int(array.shape[0]),
            "raw": os.path.basename(raw),
            "sha256": hashlib.sha256(array.tobytes()).hexdigest(),
        }
    reference["all_channels"] = sorted(channels)
    with open(base + ".ref.json", "w", encoding="utf-8") as handle:
        json.dump(reference, handle, indent=2)
    return reference
