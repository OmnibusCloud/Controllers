"""Makes the template of the GPU-against-CPU job: the rig, with the object index as the frame itself.

Run inside Blender:  blender -b rig.blend --python-exit-code 1 --python make_gpu_template.py -- <out.blend> <report.json>

The released Render controller cannot write a multilayer EXR, so the template carries what R-2 would
set, by hand: the object index pass on, and a compositor that sends the pass to the render's output.
Rendered by an unmodified Render.FrameBatch with Format EXR and ColorDepth 32, every pixel of the frame's
R, G and B is the object index as a float32. Nothing in the template needs Python on the node.
Stamps and the denoiser are off in the file (the controller leaves both to the scene).
"""

import json
import sys

import bpy


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def main():
    args = arguments()
    out_path = args[0]
    report_path = args[1] if len(args) > 1 else None
    scene = bpy.context.scene
    report = {"blender": bpy.app.version_string, "steps": []}

    for layer in scene.view_layers:
        layer.use_pass_object_index = True
    scene.render.engine = "CYCLES"
    scene.cycles.use_denoising = False
    for prop in scene.render.bl_rna.properties:
        if prop.identifier.startswith("use_stamp") and prop.type == "BOOLEAN":
            try:
                setattr(scene.render, prop.identifier, False)
            except (AttributeError, TypeError):
                pass

    if hasattr(scene, "compositing_node_group"):
        tree = bpy.data.node_groups.new("VisionObjectIndex", "CompositorNodeTree")
        scene.compositing_node_group = tree
        report["steps"].append("compositing_node_group")
    else:
        scene.use_nodes = True
        tree = scene.node_tree
        for node in list(tree.nodes):
            tree.nodes.remove(node)
        report["steps"].append("node_tree")
    scene.render.use_compositing = True

    layers = tree.nodes.new("CompositorNodeRLayers")
    layers.scene = scene
    layers.layer = scene.view_layers[0].name
    names = [socket.name for socket in layers.outputs if socket.enabled]
    report["render_layers_outputs"] = names
    index = next((s for s in layers.outputs if s.enabled and s.name in ("Object Index", "IndexOB")), None)
    if index is None:
        raise RuntimeError("no object index output on the Render Layers node: %s" % names)
    report["index_socket"] = index.name

    if hasattr(scene, "compositing_node_group"):
        tree.interface.new_socket(name="Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        output = tree.nodes.new("NodeGroupOutput")
        tree.links.new(index, output.inputs[0])
        report["steps"].append("Object Index -> Group Output")
    else:
        output = tree.nodes.new("CompositorNodeComposite")
        tree.links.new(index, output.inputs[0])
        report["steps"].append("Object Index -> Composite")

    bpy.ops.wm.save_as_mainfile(filepath=out_path)
    if report_path:
        with open(report_path, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)
    print("VISION_VR0_GPU_TEMPLATE=" + json.dumps(report))


main()
