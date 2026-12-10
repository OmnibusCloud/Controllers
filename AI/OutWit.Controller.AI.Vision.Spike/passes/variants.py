"""Saves one rendered frame of the scene in every EXR codec and depth, and renders 1024x1024 frames.

Run inside Blender:  blender -b scene.blend --python-exit-code 1 --python variants.py -- out=<dir> report=<json>

Cycles on the CPU, the object index pass on, the output a multilayer EXR. The frame is rendered
once and saved once per codec, so every file holds the same pixels: the files differ only in
how they are packed, which is what a reader has to cope with.
"""

import json
import os
import sys
import time

import bpy

CODECS = ["NONE", "RLE", "ZIPS", "ZIP", "PIZ", "PXR24", "B44", "B44A", "DWAA", "DWAB", "HTJ2K"]
LARGE_CODECS = ["ZIP", "PIZ", "DWAA"]
LARGE_SIZE = 1024
LARGE_SAMPLES = 32


def options():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return dict(arg.split("=", 1) for arg in args if "=" in arg)


def enum_keys(struct, name):
    try:
        return list(struct.bl_rna.properties[name].enum_items.keys())
    except (KeyError, AttributeError):
        return []


def make_multilayer(settings):
    """Blender 5 offers OPEN_EXR_MULTILAYER as a file format only once the media type is MULTI_LAYER_IMAGE."""
    steps = []
    if "MULTI_LAYER_IMAGE" in enum_keys(settings, "media_type"):
        settings.media_type = "MULTI_LAYER_IMAGE"
        steps.append("media_type=MULTI_LAYER_IMAGE")
    if settings.file_format != "OPEN_EXR_MULTILAYER":
        settings.file_format = "OPEN_EXR_MULTILAYER"
        steps.append("file_format=OPEN_EXR_MULTILAYER")
    return ",".join(steps)


def stamps_off(scene):
    """Every metadata field Blender can write into a file, turned off; returns the ones that were on."""
    was_on = []
    for name in dir(scene.render):
        if name.startswith("use_stamp") and isinstance(getattr(scene.render, name), bool):
            if getattr(scene.render, name):
                was_on.append(name)
            try:
                setattr(scene.render, name, False)
            except (AttributeError, TypeError):
                pass
    return was_on


def save(scene, path, codec=None, depth=None):
    settings = scene.render.image_settings
    entry = {"file": os.path.basename(path), "codec": codec, "depth": depth}
    try:
        if codec is not None:
            settings.exr_codec = codec
        if depth is not None:
            settings.color_depth = depth
    except (TypeError, ValueError) as error:
        entry["error"] = "setting refused: " + str(error)
        return entry
    entry["exr_codec"] = settings.exr_codec
    entry["color_depth"] = settings.color_depth
    started = time.perf_counter()
    try:
        bpy.data.images["Render Result"].save_render(filepath=path, scene=scene)
        entry["save_seconds"] = time.perf_counter() - started
        entry["bytes"] = os.path.getsize(path) if os.path.exists(path) else None
    except Exception as error:  # noqa: BLE001 - every refusal is a finding
        entry["error"] = type(error).__name__ + ": " + str(error)
    return entry


def main():
    opts = options()
    out = opts["out"]
    os.makedirs(out, exist_ok=True)
    scene = bpy.context.scene
    settings = scene.render.image_settings

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.frame_set(1)
    for layer in scene.view_layers:
        layer.use_pass_object_index = True

    report = {
        "blender": bpy.app.version_string,
        "multilayer_by": make_multilayer(settings),
        "exr_codec_items": enum_keys(settings, "exr_codec"),
        "color_depth_items": enum_keys(settings, "color_depth"),
        "default_exr_codec": settings.exr_codec,
        "default_color_depth": settings.color_depth,
        "default_color_mode": settings.color_mode,
        "default_use_denoising": bool(scene.cycles.use_denoising),
        "small": [],
        "large": [],
    }
    default_codec = settings.exr_codec
    default_depth = settings.color_depth

    started = time.perf_counter()
    bpy.ops.render.render()
    report["small_render_seconds"] = time.perf_counter() - started

    report["small"].append(save(scene, os.path.join(out, "small_default.exr")))
    for codec in CODECS:
        if codec not in report["exr_codec_items"]:
            report["small"].append({"file": None, "codec": codec, "error": "not offered by this Blender"})
            continue
        report["small"].append(save(scene, os.path.join(out, "small_" + codec.lower() + ".exr"), codec, "32"))
    report["small"].append(save(scene, os.path.join(out, "small_zip_half.exr"), "ZIP", "16"))
    report["small"].append(save(scene, os.path.join(out, "small_piz_half.exr"), "PIZ", "16"))

    # What the file says about the machine when the metadata fields are off, and without the
    # denoiser's extra pass: the same frame rendered again.
    use_denoising = scene.cycles.use_denoising
    report["stamps_on_by_default"] = stamps_off(scene)
    scene.cycles.use_denoising = False
    bpy.ops.render.render()
    report["small"].append(save(scene, os.path.join(out, "small_nostamp_nodenoise.exr"), default_codec, default_depth))
    scene.cycles.use_denoising = use_denoising

    settings.exr_codec = default_codec
    settings.color_depth = default_depth
    scene.render.resolution_x = LARGE_SIZE
    scene.render.resolution_y = LARGE_SIZE
    scene.render.resolution_percentage = 100
    scene.cycles.samples = LARGE_SAMPLES
    started = time.perf_counter()
    bpy.ops.render.render()
    report["large_render_seconds"] = time.perf_counter() - started
    report["large_samples"] = LARGE_SAMPLES
    report["large"].append(save(scene, os.path.join(out, "large_default.exr")))
    for codec in LARGE_CODECS:
        if codec in report["exr_codec_items"]:
            report["large"].append(save(scene, os.path.join(out, "large_" + codec.lower() + ".exr"), codec, "32"))
    report["large"].append(save(scene, os.path.join(out, "large_zip_half.exr"), "ZIP", "16"))

    # The same frame without the denoiser (no "Noisy Image" pass): what a file costs without it.
    scene.cycles.use_denoising = False
    started = time.perf_counter()
    bpy.ops.render.render()
    report["large_nodenoise_render_seconds"] = time.perf_counter() - started
    report["large"].append(save(scene, os.path.join(out, "large_nodenoise_zip.exr"), "ZIP", "32"))
    report["large"].append(save(scene, os.path.join(out, "large_nodenoise_zip_half.exr"), "ZIP", "16"))
    report["large"].append(save(scene, os.path.join(out, "large_nodenoise_piz_half.exr"), "PIZ", "16"))

    with open(opts["report"], "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("VISION_SPIKE_VARIANTS=" + json.dumps({"multilayer_by": report["multilayer_by"], "default_exr_codec": default_codec}))


main()
