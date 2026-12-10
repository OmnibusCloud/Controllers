"""Reads the rig's driven values frame by frame, the way a render node evaluates them.

Run inside Blender, on the rig, without --factory-startup and with --disable-autoexec, as the Render
controller runs Blender on a node (no script of the scene may run, so a driver that needs Python fails):

    blender -b --disable-autoexec <rig.blend> --python-exit-code 1 --python read_driven.py -- <out.json> <first> <last>

For every frame: the cube's X location (the simple-expression driver), the sphere's Z location and the
cube material's roughness (the two drivers that need Python), as the depsgraph evaluates them, each as
the exact hex of its float.
"""

import json
import sys

import bpy


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def roughness(depsgraph):
    material = bpy.data.materials.get("CubeMaterial")
    if material is None:
        return None
    tree = getattr(material.evaluated_get(depsgraph), "node_tree", None)
    if tree is None:
        return None
    for node in tree.nodes:
        if node.type == "BSDF_PRINCIPLED":
            return float(node.inputs["Roughness"].default_value)
    return None


def main():
    out_path, first, last = arguments()[:3]
    scene = bpy.context.scene
    frames = {}
    for frame in range(int(first), int(last) + 1):
        scene.frame_set(frame)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        cube = scene.objects["Cube"].evaluated_get(depsgraph)
        sphere = scene.objects["Sphere"].evaluated_get(depsgraph)
        value = roughness(depsgraph)
        frames[str(frame)] = {
            "cube_x": float(cube.matrix_world.translation.x).hex(),
            "sphere_z": float(sphere.matrix_world.translation.z).hex(),
            "roughness": None if value is None else float(value).hex(),
        }

    result = {
        "blender": bpy.app.version_string,
        "autoexec": bool(bpy.context.preferences.filepaths.use_scripts_auto_execute),
        "frames": frames,
    }
    with open(out_path, "w", encoding="utf-8") as handle:
        json.dump(result, handle, indent=2)
    print("RENDER_INDEX_DRIVEN=" + json.dumps(frames))


main()
