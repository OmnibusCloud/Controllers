"""Builds the VR-0 rig: many labelled objects moved by simple-expression drivers of the frame.

Run inside Blender:  blender -b --factory-startup --python-exit-code 1 --python make_rig.py -- <out.blend> <report.json>

What the rig is for:
- the PNG question: a frame with saturated colours and a bright emitter, so the view transform matters;
- the RLE question: masks with borders (objects leave the frame), holes (tori seen from above), many
  components (a fence of thin posts is one object; a pole in front splits what is behind it), occlusion.

Every object's X, Y and Z rotation are driven by simple expressions of `frame` and the scene's `seed`
(sin, cos, arithmetic), which Blender evaluates without running Python. The ground has pass index 0;
the labelled objects have 1..N. The view transform is left as the factory scene has it.
"""

import json
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SEED = 11
FRAMES = 64
SIZE = 1024

# (kind, size, base x, base y, z, amplitude x, amplitude y, colour, emission)
OBJECTS = [
    ("cube", 0.9, -3.2, 0.5, 0.45, 1.6, 0.8, (0.85, 0.15, 0.10, 1.0), 0.0),
    ("sphere", 0.55, -1.4, -0.6, 0.55, 1.2, 0.7, (0.10, 0.35, 0.85, 1.0), 0.0),
    ("torus", 0.6, 0.6, 0.2, 0.18, 1.4, 1.0, (0.90, 0.75, 0.10, 1.0), 0.0),
    ("cone", 0.5, 2.4, -0.4, 0.5, 1.1, 0.9, (0.15, 0.75, 0.25, 1.0), 0.0),
    ("cylinder", 0.4, 3.9, 1.2, 0.5, 1.5, 1.1, (0.60, 0.20, 0.70, 1.0), 0.0),
    ("monkey", 0.6, -4.6, 2.3, 0.6, 1.8, 1.0, (0.95, 0.55, 0.35, 1.0), 0.0),
    ("ico", 0.5, -0.2, 2.6, 0.5, 2.2, 0.9, (0.20, 0.80, 0.80, 1.0), 0.0),
    ("cube", 0.6, 1.8, 3.4, 0.3, 2.0, 1.2, (0.30, 0.30, 0.95, 1.0), 0.0),
    ("torus", 0.8, -2.6, 3.8, 0.2, 1.7, 1.0, (0.95, 0.95, 0.95, 1.0), 0.0),
    ("sphere", 0.35, 4.8, -1.6, 0.35, 1.0, 0.6, (1.00, 0.20, 0.60, 1.0), 6.0),
    ("cone", 0.7, -5.4, -0.8, 0.7, 1.3, 0.7, (0.55, 0.45, 0.25, 1.0), 0.0),
    ("cylinder", 0.25, 0.3, -1.8, 0.6, 2.6, 0.4, (0.80, 0.80, 0.20, 1.0), 0.0),
    ("monkey", 0.45, 3.1, 2.4, 0.45, 1.2, 1.3, (0.35, 0.65, 0.15, 1.0), 0.0),
    ("ico", 0.35, -3.9, -1.9, 0.35, 0.9, 0.5, (0.70, 0.10, 0.10, 1.0), 3.0),
    ("cube", 0.4, 5.6, 3.2, 0.2, 1.6, 1.5, (0.10, 0.10, 0.10, 1.0), 0.0),
    ("sphere", 0.7, -1.0, 5.2, 0.7, 2.5, 1.0, (0.45, 0.30, 0.80, 1.0), 0.0),
    ("torus", 0.45, 2.6, 0.9, 0.12, 1.0, 1.4, (0.10, 0.60, 0.95, 1.0), 0.0),
    ("cube", 0.3, -0.9, 1.1, 0.15, 0.8, 0.8, (0.95, 0.40, 0.05, 1.0), 0.0),
    ("sphere", 0.2, 1.2, -1.0, 0.2, 0.6, 0.5, (0.05, 0.95, 0.40, 1.0), 0.0),
    ("cone", 0.3, -2.2, -1.4, 0.3, 0.7, 0.6, (0.80, 0.10, 0.90, 1.0), 0.0),
]


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def material(name, color, emission):
    mat = bpy.data.materials.new(name)
    if getattr(mat, "node_tree", None) is None:
        try:
            mat.use_nodes = True
        except (AttributeError, TypeError):
            pass
    tree = getattr(mat, "node_tree", None)
    if tree is not None:
        for node in tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                node.inputs["Base Color"].default_value = color
                if emission > 0.0:
                    for key in ("Emission Color", "Emission"):
                        if key in node.inputs:
                            node.inputs[key].default_value = color
                            break
                    if "Emission Strength" in node.inputs:
                        node.inputs["Emission Strength"].default_value = emission
    mat.diffuse_color = color
    return mat


def torus(bm, major, minor, segments=32, rings=12):
    verts = []
    for i in range(segments):
        u = 2.0 * math.pi * i / segments
        row = []
        for j in range(rings):
            v = 2.0 * math.pi * j / rings
            r = major + minor * math.cos(v)
            row.append(bm.verts.new((r * math.cos(u), r * math.sin(u), minor * math.sin(v))))
        verts.append(row)
    for i in range(segments):
        for j in range(rings):
            a = verts[i][j]
            b = verts[(i + 1) % segments][j]
            c = verts[(i + 1) % segments][(j + 1) % rings]
            d = verts[i][(j + 1) % rings]
            bm.faces.new((a, b, c, d))


def build(kind, size):
    def make(bm):
        if kind == "cube":
            bmesh.ops.create_cube(bm, size=size)
        elif kind == "sphere":
            bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=size)
        elif kind == "ico":
            bmesh.ops.create_icosphere(bm, subdivisions=2, radius=size)
        elif kind == "cone":
            bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=24,
                                  radius1=size, radius2=0.0, depth=size * 2.0)
        elif kind == "cylinder":
            bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=24,
                                  radius1=size, radius2=size, depth=size * 3.0)
        elif kind == "monkey":
            bmesh.ops.create_monkey(bm, matrix=Matrix.Scale(size, 4))
        elif kind == "torus":
            torus(bm, size, size * 0.3)
        else:
            raise ValueError(kind)
    return make


def fence(bm):
    """Five thin posts and no rail: one object that is several disjoint pieces in the frame."""
    for post in range(5):
        geometry = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.transform(
            bm, verts=geometry["verts"],
            matrix=Matrix.Translation((post * 0.9 - 1.8, 0.0, 0.7)) @ Matrix.Diagonal((0.12, 0.12, 1.4, 1.0)))


def pole(bm):
    geometry = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=12,
                                     radius1=0.08, radius2=0.08, depth=6.0)
    bmesh.ops.translate(bm, verts=geometry["verts"], vec=(0.0, 0.0, 3.0))


def mesh_object(scene, name, make, mat):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    make(bm)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    return obj


def drive(obj, path, index, scene, expression):
    fcurve = obj.driver_add(path, index)
    driver = fcurve.driver
    driver.type = "SCRIPTED"
    variable = driver.variables.new()
    variable.name = "seed"
    variable.type = "SINGLE_PROP"
    variable.targets[0].id_type = "SCENE"
    variable.targets[0].id = scene
    variable.targets[0].data_path = '["seed"]'
    driver.expression = expression
    return driver


def number(value):
    return repr(round(value, 6))


def main():
    args = arguments()
    out_path = args[0]
    report_path = args[1] if len(args) > 1 else None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = FRAMES
    scene.render.resolution_x = SIZE
    scene.render.resolution_y = SIZE
    scene.render.resolution_percentage = 100
    scene["seed"] = SEED

    world = bpy.data.worlds.new("World")
    world.color = (0.05, 0.06, 0.08)
    scene.world = world

    camera_data = bpy.data.cameras.new("Camera")
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    camera.location = (0.0, -11.0, 7.5)
    camera.rotation_euler = (Vector((0.0, 1.2, 0.4)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 4.0
    sun = bpy.data.objects.new("Sun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(35.0), math.radians(15.0), math.radians(40.0))

    ground = mesh_object(
        scene, "Ground",
        lambda bm: bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=14.0),
        material("GroundMaterial", (0.35, 0.35, 0.35, 1.0), 0.0))
    ground.pass_index = 0

    report_objects = []
    drivers = []
    for number_index, (kind, size, bx, by, z, ax, ay, color, emission) in enumerate(OBJECTS, start=1):
        name = "%s.%02d" % (kind.capitalize(), number_index)
        obj = mesh_object(scene, name, build(kind, size), material(name + ".Material", color, emission))
        obj.location = (bx, by, z)
        obj.pass_index = number_index
        if kind == "torus":
            obj.rotation_euler = (math.radians(25.0), 0.0, 0.0)
        fx = 0.37 + 0.071 * number_index
        fy = 0.29 + 0.053 * number_index
        px = 0.7 * number_index
        drivers.append(drive(obj, "location", 0, scene,
                             "%s + %s * sin((frame + seed) * %s + %s)" % (number(bx), number(ax), number(fx), number(px))))
        drivers.append(drive(obj, "location", 1, scene,
                             "%s + %s * cos((frame + seed) * %s + %s)" % (number(by), number(ay), number(fy), number(px * 0.5))))
        drivers.append(drive(obj, "rotation_euler", 2, scene,
                             "(frame + seed) * %s" % number(0.11 + 0.017 * number_index)))
        report_objects.append({"name": name, "kind": kind, "pass_index": number_index, "emission": emission})

    fence_index = len(OBJECTS) + 1
    fence_object = mesh_object(scene, "Fence", fence, material("FenceMaterial", (0.65, 0.40, 0.20, 1.0), 0.0))
    fence_object.location = (0.0, 1.6, 0.0)
    fence_object.pass_index = fence_index
    drivers.append(drive(fence_object, "location", 0, scene, "1.5 * sin((frame + seed) * 0.21)"))
    report_objects.append({"name": "Fence", "kind": "fence", "pass_index": fence_index, "emission": 0.0})

    pole_index = len(OBJECTS) + 2
    pole_object = mesh_object(scene, "Pole", pole, material("PoleMaterial", (0.9, 0.9, 0.9, 1.0), 0.0))
    pole_object.location = (0.0, -2.8, 0.0)
    pole_object.pass_index = pole_index
    drivers.append(drive(pole_object, "location", 0, scene, "2.5 * sin((frame + seed) * 0.13 + 1.0)"))
    report_objects.append({"name": "Pole", "kind": "pole", "pass_index": pole_index, "emission": 0.0})

    bpy.ops.wm.save_as_mainfile(filepath=out_path)

    report = {
        "blender": bpy.app.version_string,
        "seed": SEED,
        "frames": FRAMES,
        "size": SIZE,
        "objects": report_objects,
        "drivers": len(drivers),
        "drivers_simple": sum(1 for d in drivers if bool(getattr(d, "is_simple_expression", False))),
        "drivers_valid": sum(1 for d in drivers if bool(d.is_valid)),
        "view_settings": {
            "view_transform": scene.view_settings.view_transform,
            "look": scene.view_settings.look,
            "exposure": scene.view_settings.exposure,
            "gamma": scene.view_settings.gamma,
            "display_device": scene.display_settings.display_device,
        },
        "dither_intensity": scene.render.dither_intensity,
    }
    if report_path:
        with open(report_path, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)
    print("VISION_VR0_RIG=" + json.dumps({k: report[k] for k in ("blender", "drivers", "drivers_simple", "view_settings")}))


main()
