"""Configures one render the way the Render controller's generated Python does, plus the pass.

Run inside Blender, after the controller's own command-line options and before the frame range:

    blender -b scene.blend --python-exit-code 1 -E <engine id> -o <base> -F OPEN_EXR_MULTILAYER
            --python configure.py -s 1 -e 4 -a -- engine=cycles samples=16 report=<json> [options]

Options after "--" (key=value):
    engine        cycles | eevee
    samples       render samples (Cycles samples, Eevee TAA samples)
    report        where to write what was configured and the per-frame times
    format        cli: leave the output format to -F (the controller's path)
                  python: also make the output a multilayer EXR from Python
    index         1: turn the object index pass on (the planned PassObjectIndex)
    crypto        1: turn the Cryptomatte object pass on
"""

import json
import sys
import time

import bpy


def options():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return dict(arg.split("=", 1) for arg in args if "=" in arg)


def enum_keys(struct, name):
    try:
        return list(struct.bl_rna.properties[name].enum_items.keys())
    except (KeyError, AttributeError):
        return []


def image_settings_state(settings):
    return {
        "file_format": getattr(settings, "file_format", None),
        "media_type": getattr(settings, "media_type", None),
        "exr_codec": getattr(settings, "exr_codec", None),
        "color_depth": getattr(settings, "color_depth", None),
        "color_mode": getattr(settings, "color_mode", None),
    }


def make_multilayer(settings):
    """Blender 5 offers OPEN_EXR_MULTILAYER as a file format only once the media type is MULTI_LAYER_IMAGE."""
    steps = []
    try:
        if "MULTI_LAYER_IMAGE" in enum_keys(settings, "media_type"):
            settings.media_type = "MULTI_LAYER_IMAGE"
            steps.append("media_type=MULTI_LAYER_IMAGE")
        if settings.file_format != "OPEN_EXR_MULTILAYER":
            settings.file_format = "OPEN_EXR_MULTILAYER"
            steps.append("file_format=OPEN_EXR_MULTILAYER")
    except (TypeError, ValueError, AttributeError) as error:
        steps.append("refused: " + str(error))
    return steps


def driven_values(scene, first, last):
    """The driven properties per frame, from the scene's own depsgraph (frame_set evaluates the drivers)."""
    values = []
    current = scene.frame_current
    for frame in range(first, last + 1):
        scene.frame_set(frame)
        cube = scene.objects.get("Cube")
        sphere = scene.objects.get("Sphere")
        values.append({
            "frame": frame,
            "cube_x": cube.matrix_world.translation.x if cube else None,
            "sphere_z": sphere.matrix_world.translation.z if sphere else None,
        })
    scene.frame_set(current)
    return values


def main():
    opts = options()
    engine = opts.get("engine", "cycles")
    samples = int(opts.get("samples", "16"))
    scene = bpy.context.scene
    settings = scene.render.image_settings

    report = {
        "blender": bpy.app.version_string,
        "engine_requested": engine,
        "after_cli": image_settings_state(settings),
        "file_format_items": enum_keys(settings, "file_format"),
        "media_type_items": enum_keys(settings, "media_type"),
        "exr_codec_items": enum_keys(settings, "exr_codec"),
        "engine_items": enum_keys(bpy.types.RenderSettings, "engine"),
    }

    # Engine and device, as BlenderRenderArgsBuilder.BuildDeviceConfigurationPython writes them
    # (Cycles forced to the CPU, as its fallback does; Eevee by whichever id this Blender has).
    if engine == "cycles":
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = samples
    else:
        keys = report["engine_items"]
        preferred = "BLENDER_EEVEE_NEXT"
        scene.render.engine = preferred if preferred in keys else ("BLENDER_EEVEE" if "BLENDER_EEVEE" in keys else preferred)
        eevee = getattr(scene, "eevee", None)
        if eevee is not None:
            if hasattr(eevee, "taa_render_samples"):
                eevee.taa_render_samples = samples
            if hasattr(eevee, "taa_samples"):
                eevee.taa_samples = samples

    # The controller's full-frame chunk settings.
    scene.render.use_border = False
    scene.render.use_crop_to_border = False
    scene.frame_step = 1

    if opts.get("format") == "python":
        report["format_from_python"] = make_multilayer(settings)

    if opts.get("index", "1") == "1":
        for layer in scene.view_layers:
            layer.use_pass_object_index = True
    if opts.get("crypto") == "1":
        for layer in scene.view_layers:
            layer.use_pass_cryptomatte_object = True

    if opts.get("first") and opts.get("last"):
        report["driven"] = driven_values(scene, int(opts["first"]), int(opts["last"]))

    report["engine_used"] = scene.render.engine
    report["before_render"] = image_settings_state(settings)
    report["view_layers"] = [
        {
            "name": layer.name,
            "use": bool(getattr(layer, "use", True)),
            "use_pass_object_index": bool(getattr(layer, "use_pass_object_index", False)),
            "use_pass_cryptomatte_object": bool(getattr(layer, "use_pass_cryptomatte_object", False)),
        }
        for layer in scene.view_layers
    ]
    report["frames"] = []
    report_path = opts.get("report")

    def write_report():
        if report_path:
            with open(report_path, "w", encoding="utf-8") as handle:
                json.dump(report, handle, indent=2)

    starts = {}

    def on_render_pre(current_scene, *_):
        starts[current_scene.frame_current] = time.perf_counter()

    def on_render_post(current_scene, *_):
        frame = current_scene.frame_current
        report["frames"].append({
            "frame": frame,
            "seconds": time.perf_counter() - starts.get(frame, time.perf_counter()),
        })
        write_report()

    bpy.app.handlers.render_pre.append(on_render_pre)
    bpy.app.handlers.render_post.append(on_render_post)
    write_report()
    print("VISION_SPIKE_CONFIGURED=" + json.dumps({k: report[k] for k in ("engine_used", "after_cli", "before_render")}))
    sys.stdout.flush()


main()
