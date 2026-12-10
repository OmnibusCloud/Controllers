"""The control of the autoexec check: what the scene's Python does when Blender is allowed to run it.

Run inside Blender, on the scene, WITHOUT --disable-autoexec, with the user configuration whose
preferences allow scripts to run (BLENDER_USER_CONFIG):

    blender -b <scene.blend> --python-exit-code 1 --python probe_autoexec.py -- <out.json>

Writes whether the preferences allow scripts to run and the plane's Z location as the depsgraph
evaluates it on frame 1 (10.0 when the Python driver ran).
"""

import json
import sys

import bpy


def main():
    out_path = sys.argv[sys.argv.index("--") + 1]
    scene = bpy.context.scene
    scene.frame_set(1)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    plane = scene.objects["Plane"].evaluated_get(depsgraph)
    result = {
        "autoexec_preference": bool(bpy.context.preferences.filepaths.use_scripts_auto_execute),
        "plane_z": float(plane.matrix_world.translation.z),
    }
    with open(out_path, "w", encoding="utf-8") as handle:
        json.dump(result, handle)
    print("RENDER_AUTOEXEC_PROBE=" + json.dumps(result))


main()
