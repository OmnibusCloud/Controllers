"""Builds the scene of the autoexec check: Python that a scene carries, which a render node must never run.

Run inside Blender:

    blender -b --factory-startup --python-exit-code 1 --python make_autoexec_scene.py -- <out.blend> <marker file>

The scene, 64x64, Cycles, one sample:

- a camera at (0, 0, 3) looking straight down, a black world;
- a white emitting plane that fills the camera's view, at Z = 0;
- a driver on the plane's Z location whose expression needs Python ("10.0 + 0.0 * len(str(frame))"):
  when Python drivers run it lifts the plane to Z = 10, out of view, and the frame is black; when they
  do not, the driver fails, the plane stays at Z = 0 and the frame is white;
- a text block registered as a module ("Register" on), which Blender runs when it loads the file if
  scripts may run: it writes the marker file.

Built with --factory-startup, so nothing of it runs while it is built.
"""

import sys

import bmesh
import bpy

DRIVER_EXPRESSION = "10.0 + 0.0 * len(str(frame))"

PROBE_TEXT = "outwit_autoexec_probe.py"


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def emission_material():
    material = bpy.data.materials.new("Glow")
    if getattr(material, "node_tree", None) is None:
        try:
            material.use_nodes = True
        except (AttributeError, TypeError):
            pass
    tree = material.node_tree
    for node in list(tree.nodes):
        tree.nodes.remove(node)
    emission = tree.nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    emission.inputs["Strength"].default_value = 1.0
    output = tree.nodes.new("ShaderNodeOutputMaterial")
    tree.links.new(emission.outputs["Emission"], output.inputs["Surface"])
    return material


def main():
    out_path, marker_path = arguments()[:2]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 64
    scene.render.resolution_y = 64
    scene.render.resolution_percentage = 100
    scene.frame_start = 1
    scene.frame_end = 2

    world = bpy.data.worlds.new("World")
    world.color = (0.0, 0.0, 0.0)
    scene.world = world

    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    camera.location = (0.0, 0.0, 3.0)
    camera.rotation_euler = (0.0, 0.0, 0.0)
    scene.camera = camera

    mesh = bpy.data.meshes.new("Plane")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=10.0)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(emission_material())
    plane = bpy.data.objects.new("Plane", mesh)
    scene.collection.objects.link(plane)
    plane.location = (0.0, 0.0, 0.0)

    driver = plane.driver_add("location", 2).driver
    driver.type = "SCRIPTED"
    driver.expression = DRIVER_EXPRESSION

    text = bpy.data.texts.new(PROBE_TEXT)
    text.write("import sys\n")
    text.write("with open(%r, 'a', encoding='utf-8') as handle:\n" % marker_path)
    text.write("    handle.write('the scene\\'s registered script ran: ' + ' '.join(sys.argv[1:4]) + '\\n')\n")
    text.use_module = True

    bpy.ops.wm.save_as_mainfile(filepath=out_path)
    print("RENDER_AUTOEXEC_SCENE=saved")


main()
