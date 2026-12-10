"""After the frame range, in the same Blender process: each written EXR loaded and saved as a PNG.

Run inside Blender after -a:  ... -s 1 -e 4 -a --python png_after.py -- pngdir=<dir> exrdir=<dir> report=<json>

This is not the same render buffer: the PNG is made from the file Blender just wrote (half floats when
the EXR is half), through Blender's own colour management (the helper scene configure_vr0.py made, with
the main scene's view transform). The report gets the time per frame and what was refused.
"""

import glob
import json
import os
import sys
import time

import bpy


def options():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return dict(arg.split("=", 1) for arg in args if "=" in arg)


def main():
    opts = options()
    folder = opts["pngdir"]
    exr_folder = opts["exrdir"]
    report_path = opts["report"]
    with open(report_path, encoding="utf-8") as handle:
        report = json.load(handle)
    after = {"saved": [], "errors": [], "seconds": []}
    helper = bpy.data.scenes.get("VisionPngWriter")
    if helper is None:
        after["errors"].append("no helper scene")
    for path in sorted(glob.glob(os.path.join(exr_folder, "f_*.exr"))):
        started = time.perf_counter()
        try:
            image = bpy.data.images.load(path)
            after.setdefault("image_type", image.type)
            target = os.path.join(folder, "a_" + os.path.basename(path)[2:-4] + ".png")
            image.save_render(filepath=target, scene=helper)
            after["saved"].append(os.path.basename(target))
            bpy.data.images.remove(image)
        except Exception as error:  # noqa: BLE001 - every refusal is a finding
            after["errors"].append("%s: %s: %s" % (os.path.basename(path), type(error).__name__, error))
        after["seconds"].append(time.perf_counter() - started)
    report["after"] = after
    with open(report_path, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("VISION_VR0_AFTER=" + json.dumps({"saved": len(after["saved"]), "errors": after["errors"][:3]}))
    sys.stdout.flush()


main()
