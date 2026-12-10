"""Configures one VR-0 render: what R-1/R-2 would set, plus a second output, an 8-bit PNG, if asked.

Run inside Blender, after the controller's own options and before the frame range:

    blender -b rig.blend --python-exit-code 1 -E CYCLES -o <dir>/f_ -F OPEN_EXR_MULTILAYER
            [--python stamps_off.py] --python configure_vr0.py -s 1 -e 4 -a [--python png_after.py]
            -- key=value ...

Options after "--" (key=value):
    samples   Cycles samples
    size      resolution (square), 0 = the scene's
    depth     EXR colour depth: 16 (half) or 32; "scene" leaves it
    codec     EXR codec, e.g. ZIP; "scene" leaves it
    denoise   0 or 1: Cycles' denoiser set explicitly; "scene" leaves it
    view      the view transform: "scene" leaves it, otherwise a name (Standard, AgX, ...)
    dither    the dither intensity: "scene" leaves it, otherwise a number
    png       none | fo (compositor File Output node) | fogo (File Output node and a Group Output)
              | handler (Render Result saved from a render_write handler) | after (png_after.py)
    pngdir    where the second output goes
    report    the JSON report (configuration, the nodes' properties, per-frame times)

Every step that may be refused by this Blender is tried and its refusal recorded, so that one run
tells what works.
"""

import json
import os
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


def rna_dump(struct):
    """Every simple property of a Blender struct: what this Blender calls things."""
    result = {}
    if struct is None:
        return result
    for prop in struct.bl_rna.properties:
        name = prop.identifier
        if name == "rna_type":
            continue
        try:
            value = getattr(struct, name)
        except Exception as error:  # noqa: BLE001 - a property that cannot be read is a finding
            result[name] = "<%s>" % type(error).__name__
            continue
        if isinstance(value, (bool, int, float, str)) or value is None:
            result[name] = value
        else:
            try:
                result[name] = "<%s len=%d>" % (type(value).__name__, len(value))
            except TypeError:
                result[name] = "<%s>" % type(value).__name__
    return result


def image_settings_state(settings):
    return {key: getattr(settings, key, None)
            for key in ("media_type", "file_format", "exr_codec", "color_depth", "color_mode", "compression")}


def colormanagement_folder():
    for kind in ("DATAFILES",):
        try:
            folder = bpy.utils.system_resource(kind, path="colormanagement")
            if folder:
                return folder
        except Exception:  # noqa: BLE001
            pass
    try:
        return os.path.join(bpy.utils.resource_path("LOCAL"), "datafiles", "colormanagement")
    except Exception:  # noqa: BLE001
        return None


def transforms(scene, first, last):
    """Every labelled object's and the camera's evaluated transform per frame, as exact hex floats:
    the driver results (location, rotation) and the world matrix the renderer gets."""
    frames = []
    current = scene.frame_current
    for frame in range(first, last + 1):
        scene.frame_set(frame)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        rows = {}
        for obj in scene.objects:
            if not (obj.type == "CAMERA" or (obj.type == "MESH" and obj.pass_index > 0)):
                continue
            evaluated = obj.evaluated_get(depsgraph)
            rows[obj.name] = {
                "location": [float(v).hex() for v in evaluated.location],
                "rotation": [float(v).hex() for v in evaluated.rotation_euler],
                "matrix": [float(v).hex() for row in evaluated.matrix_world for v in row],
            }
        frames.append({"frame": frame, "objects": rows})
    scene.frame_set(current)
    return frames


def compositor_tree(scene, steps):
    """The scene's compositing node tree: a node group in Blender 5, scene.node_tree before."""
    if hasattr(scene, "compositing_node_group"):
        tree = bpy.data.node_groups.new("VisionPng", "CompositorNodeTree")
        scene.compositing_node_group = tree
        steps.append("scene.compositing_node_group")
    else:
        scene.use_nodes = True
        tree = scene.node_tree
        for node in list(tree.nodes):
            tree.nodes.remove(node)
        steps.append("scene.node_tree")
    try:
        scene.render.use_compositing = True
    except AttributeError:
        pass
    return tree


def output_socket(node, wanted):
    for socket in node.outputs:
        if socket.name == wanted:
            return socket
    return None


def file_output_node(tree, folder, steps, report):
    node = tree.nodes.new("CompositorNodeOutputFile")
    props = [p.identifier for p in node.bl_rna.properties]
    if "directory" in props:
        node.directory = folder + os.sep
        if "file_name" in props:
            node.file_name = "png_"
        steps.append("directory+file_name")
    elif "base_path" in props:
        node.base_path = os.path.join(folder, "png_")
        steps.append("base_path")

    fmt = node.format
    for key, value in (("media_type", "IMAGE"), ("file_format", "PNG"), ("color_mode", "RGB"), ("color_depth", "8")):
        try:
            if hasattr(fmt, key):
                setattr(fmt, key, value)
        except (TypeError, ValueError) as error:
            steps.append("format.%s refused: %s" % (key, error))

    # The input. Blender 5 has file_output_items; a new node has none, only the virtual socket that
    # makes one when a link is dragged to it in the editor (not when linked from Python). Blender 4 has
    # file_slots, with one slot already.
    items = getattr(node, "file_output_items", None)
    if items is not None:
        if len(items) == 0:
            for socket_type in ("RGBA", "COLOR", "NodeSocketColor"):
                try:
                    items.new(socket_type, "Image")
                    steps.append("file_output_items.new(%s)" % socket_type)
                    break
                except (TypeError, ValueError, RuntimeError) as error:
                    steps.append("file_output_items.new(%s) refused: %s" % (socket_type, error))
    elif hasattr(node, "file_slots") and len(node.file_slots) == 0:
        node.file_slots.new("Image")
        steps.append("file_slots.new")

    report["file_output_node"] = rna_dump(node)
    report["file_output_format"] = rna_dump(node.format)
    items = getattr(node, "file_output_items", None) or getattr(node, "file_slots", None)
    report["file_output_items"] = [rna_dump(item) for item in items] if items is not None else None
    report["file_output_inputs"] = [(socket.name, socket.bl_idname) for socket in node.inputs]
    return node


def setup_compositor(scene, folder, with_group_output, report):
    steps = []
    tree = compositor_tree(scene, steps)
    layers = tree.nodes.new("CompositorNodeRLayers")
    layers.scene = scene
    layers.layer = scene.view_layers[0].name
    report["render_layers_outputs"] = [socket.name for socket in layers.outputs if socket.enabled]
    image = output_socket(layers, "Image")

    node = file_output_node(tree, folder, steps, report)
    real = [socket for socket in node.inputs if socket.bl_idname != "NodeSocketVirtual"]
    if real:
        tree.links.new(image, real[0])
        steps.append("linked Image -> File Output input %r" % real[0].name)
    else:
        steps.append("File Output has no input")
    report["file_output_inputs_linked"] = [(socket.name, socket.bl_idname, socket.is_linked) for socket in node.inputs]

    if with_group_output:
        if hasattr(scene, "compositing_node_group"):
            try:
                tree.interface.new_socket(name="Image", in_out="OUTPUT", socket_type="NodeSocketColor")
                group_output = tree.nodes.new("NodeGroupOutput")
                tree.links.new(image, group_output.inputs[0])
                steps.append("Group Output")
            except Exception as error:  # noqa: BLE001
                steps.append("Group Output refused: %s" % error)
        else:
            composite = tree.nodes.new("CompositorNodeComposite")
            tree.links.new(image, composite.inputs[0])
            steps.append("Composite")
    report["compositor_steps"] = steps


def helper_scene(scene):
    """A scene that only carries the PNG's format and the main scene's colour management."""
    helper = bpy.data.scenes.new("VisionPngWriter")
    for key in ("view_transform", "look", "exposure", "gamma"):
        try:
            setattr(helper.view_settings, key, getattr(scene.view_settings, key))
        except (TypeError, ValueError, AttributeError):
            pass
    helper.display_settings.display_device = scene.display_settings.display_device
    helper.render.dither_intensity = scene.render.dither_intensity
    settings = helper.render.image_settings
    for key, value in (("media_type", "IMAGE"), ("file_format", "PNG"), ("color_mode", "RGB"), ("color_depth", "8")):
        try:
            if hasattr(settings, key):
                setattr(settings, key, value)
        except (TypeError, ValueError):
            pass
    for prop in helper.render.bl_rna.properties:
        if prop.identifier.startswith("use_stamp") and prop.type == "BOOLEAN":
            try:
                setattr(helper.render, prop.identifier, False)
            except (AttributeError, TypeError):
                pass
    return helper


def main():
    opts = options()
    scene = bpy.context.scene
    settings = scene.render.image_settings
    report = {
        "blender": bpy.app.version_string,
        "options": opts,
        "after_cli": image_settings_state(settings),
        "colormanagement": colormanagement_folder(),
        "errors": [],
    }

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = int(opts.get("samples", "16"))
    denoise = opts.get("denoise", "0")
    if denoise != "scene":
        scene.cycles.use_denoising = denoise == "1"
    size = int(opts.get("size", "0"))
    if size > 0:
        scene.render.resolution_x = size
        scene.render.resolution_y = size
        scene.render.resolution_percentage = 100
    scene.render.use_border = False
    scene.render.use_crop_to_border = False
    scene.frame_step = 1

    if settings.file_format.startswith("OPEN_EXR"):
        codec = opts.get("codec", "ZIP")
        depth = opts.get("depth", "16")
        try:
            if codec != "scene":
                settings.exr_codec = codec
            if depth != "scene":
                settings.color_depth = depth
        except (TypeError, ValueError) as error:
            report["errors"].append("exr settings: %s" % error)

    if opts.get("index", "1") == "1":
        for layer in scene.view_layers:
            if getattr(layer, "use", True):
                layer.use_pass_object_index = True

    view = opts.get("view", "scene")
    if view != "scene":
        try:
            scene.view_settings.view_transform = view
            scene.view_settings.look = "None"
        except (TypeError, ValueError) as error:
            report["errors"].append("view: %s" % error)
    dither = opts.get("dither", "scene")
    if dither != "scene":
        scene.render.dither_intensity = float(dither)

    report["view_settings"] = {
        "view_transform": scene.view_settings.view_transform,
        "look": scene.view_settings.look,
        "exposure": scene.view_settings.exposure,
        "gamma": scene.view_settings.gamma,
        "display_device": scene.display_settings.display_device,
        "view_transform_items": enum_keys(scene.view_settings, "view_transform"),
        "display_device_items": enum_keys(scene.display_settings, "display_device"),
    }
    report["dither_intensity"] = scene.render.dither_intensity
    report["use_denoising"] = bool(scene.cycles.use_denoising)
    report["png_compression_default"] = getattr(settings, "compression", None)

    method = opts.get("png", "none")
    folder = opts.get("pngdir")
    if folder:
        os.makedirs(folder, exist_ok=True)
    report["png_method"] = method
    handler_state = {"saved": [], "errors": []}
    try:
        if method in ("fo", "fogo"):
            setup_compositor(scene, folder, method == "fogo", report)
        elif method in ("handler", "after"):
            helper = helper_scene(scene)
            report["helper_scene"] = helper.name
            report["helper_image_settings"] = image_settings_state(helper.render.image_settings)
    except Exception as error:  # noqa: BLE001 - every refusal is a finding
        report["errors"].append("png setup: %s: %s" % (type(error).__name__, error))

    if opts.get("transforms") == "1":
        try:
            report["transforms"] = transforms(scene, int(opts["first"]), int(opts["last"]))
        except Exception as error:  # noqa: BLE001
            report["errors"].append("transforms: %s: %s" % (type(error).__name__, error))

    report["before_render"] = image_settings_state(settings)
    report["use_compositing"] = bool(getattr(scene.render, "use_compositing", False))
    report["frames"] = []
    report["handler"] = handler_state
    report_path = opts.get("report")
    times = {}

    def write_report():
        if report_path:
            with open(report_path, "w", encoding="utf-8") as handle:
                json.dump(report, handle, indent=2)

    def on_pre(current, *_):
        times[current.frame_current] = {"pre": time.perf_counter()}

    def on_post(current, *_):
        times.setdefault(current.frame_current, {})["post"] = time.perf_counter()

    def on_write(current, *_):
        frame = current.frame_current
        entry = times.setdefault(frame, {})
        entry["write"] = time.perf_counter()
        if method == "handler":
            started = time.perf_counter()
            try:
                path = os.path.join(folder, "h_%04d.png" % frame)
                helper = bpy.data.scenes["VisionPngWriter"]
                image = bpy.data.images.get("Render Result")
                if image is not None:
                    image.save_render(filepath=path, scene=helper)
                    handler_state["saved"].append(os.path.basename(path) + " (Render Result)")
                else:
                    # No Render Result image in a command-line animation render: the file just written.
                    written = current.render.frame_path(frame=frame)
                    loaded = bpy.data.images.load(written)
                    loaded.save_render(filepath=path, scene=helper)
                    bpy.data.images.remove(loaded)
                    handler_state["saved"].append(os.path.basename(path) + " (the written EXR)")
            except Exception as error:  # noqa: BLE001
                handler_state["errors"].append("frame %d: %s: %s" % (frame, type(error).__name__, error))
            entry["handler_seconds"] = time.perf_counter() - started
        pre = entry.get("pre", entry["write"])
        report["frames"].append({
            "frame": frame,
            "render_seconds": entry.get("post", entry["write"]) - pre,
            "to_write_seconds": entry["write"] - pre,
            "handler_seconds": entry.get("handler_seconds"),
        })
        write_report()

    bpy.app.handlers.render_pre.append(on_pre)
    bpy.app.handlers.render_post.append(on_post)
    bpy.app.handlers.render_write.append(on_write)
    report["configured_at"] = time.time()
    write_report()
    print("VISION_VR0_CONFIGURED=" + json.dumps({k: report.get(k) for k in ("before_render", "png_method", "errors")}))
    sys.stdout.flush()


main()
