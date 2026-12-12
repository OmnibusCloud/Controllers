"""Builds the template of the kit objects-on-plane and saves it as a .blend.

Run inside Blender (the one the Render controller pins), on a build server:

    blender -b --factory-startup --python-exit-code 1 --python make_kit.py -- <out.blend> <report.json>

Every number comes from kit.py, beside this script. The scene is made of Blender's own primitives (no asset of anyone
else's): ten kitchen objects with pass indexes 1..10 on a plane with pass index 0, a camera, a sun and a world colour.
Cycles, one view layer, the frame range 1..10000, 320 x 240, 32 samples, the denoiser off.

Every object's x, y, turn about z and z are driven by simple expressions of `frame` and the scene's `seed` (kit.py
says which), so a node renders sample N from frame N without running any Python. Before it saves the file, the
script holds what it built to kit.py, on every frame of the scene:

- every driver is a simple expression (Blender evaluates it without Python);
- the objects on the plane (z above it) are exactly the ones kit.present() names;
- the box of every object on the plane, projected by the scene's own camera (world_to_camera_view), stays inside the
  frame by kit.FRAME_MARGIN, and no two such boxes overlap: no object covers another, so a frame's labels are exactly
  its objects on the plane.

Any finding fails the script (exit 1) and is written to the report. The template is built once and the same file is
rendered on every operating system.
"""

import json
import math
import os
import sys

import bmesh
import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit  # noqa: E402


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def material(name, colour, roughness=0.5):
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
                node.inputs["Base Color"].default_value = (colour[0], colour[1], colour[2], 1.0)
                if "Roughness" in node.inputs:
                    node.inputs["Roughness"].default_value = roughness
    mat.diffuse_color = (colour[0], colour[1], colour[2], 1.0)
    return mat


def cylinder(bm, radius, bottom, top, segments=32, top_radius=None):
    geometry = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                                     radius2=radius if top_radius is None else top_radius, depth=top - bottom)
    bmesh.ops.translate(bm, verts=geometry["verts"], vec=(0.0, 0.0, (top + bottom) / 2.0))


def torus(bm, major, minor, matrix, segments=24, rings=10):
    verts = []
    for i in range(segments):
        u = 2.0 * math.pi * i / segments
        row = []
        for j in range(rings):
            v = 2.0 * math.pi * j / rings
            r = major + minor * math.cos(v)
            row.append(bm.verts.new(matrix @ Vector((r * math.cos(u), r * math.sin(u), minor * math.sin(v)))))
        verts.append(row)
    for i in range(segments):
        for j in range(rings):
            bm.faces.new((verts[i][j], verts[(i + 1) % segments][j], verts[(i + 1) % segments][(j + 1) % rings], verts[i][(j + 1) % rings]))


def mug(bm):
    # A body of radius 0.26 from the plane to 0.46, and a handle on +x whose outer edge is at x = 0.40.
    cylinder(bm, 0.26, 0.0, 0.46)
    torus(bm, 0.08, 0.03, Matrix.Translation((0.29, 0.0, 0.23)) @ Matrix.Rotation(math.radians(90.0), 4, "X"))


def bowl(bm):
    # The lower half of a sphere of radius 0.42, squashed to 0.30 deep: from z = -0.30 to 0 about its origin, which
    # stands 0.30 above the plane, so the bowl rests on it with its opening up.
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=0.42)
    upper = [vert for vert in bm.verts if vert.co.z > 1e-6]
    bmesh.ops.delete(bm, geom=upper, context="VERTS")
    bmesh.ops.scale(bm, vec=(1.0, 1.0, 0.30 / 0.42), verts=bm.verts)


def plate(bm):
    cylinder(bm, 0.46, 0.0, 0.05, segments=40)


def bottle(bm):
    cylinder(bm, 0.17, 0.0, 0.55, segments=24)
    cylinder(bm, 0.17, 0.55, 0.75, segments=24, top_radius=0.06)
    cylinder(bm, 0.06, 0.75, 0.90, segments=16)


BUILDERS = {"mug": mug, "bowl": bowl, "plate": plate, "bottle": bottle}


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
    driver = obj.driver_add(path, index).driver
    driver.type = "SCRIPTED"
    variable = driver.variables.new()
    variable.name = "seed"
    variable.type = "SINGLE_PROP"
    variable.targets[0].id_type = "SCENE"
    variable.targets[0].id = scene
    variable.targets[0].data_path = '["seed"]'
    driver.expression = expression
    return driver


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = kit.SAMPLES
    scene.cycles.use_denoising = False
    scene.frame_start = kit.FIRST_FRAME
    scene.frame_end = kit.LAST_FRAME
    scene.render.resolution_x = kit.WIDTH
    scene.render.resolution_y = kit.HEIGHT
    scene.render.resolution_percentage = 100
    scene["seed"] = kit.SEED

    world = bpy.data.worlds.new("World")
    world.color = (0.18, 0.19, 0.21)
    scene.world = world

    camera_data = bpy.data.cameras.new("Camera")
    camera_data.lens = kit.CAMERA_LENS
    camera_data.sensor_width = kit.CAMERA_SENSOR
    camera_data.sensor_fit = "AUTO"
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    camera.location = kit.CAMERA_LOCATION
    camera.rotation_euler = (kit.CAMERA_TILT, 0.0, 0.0)
    scene.camera = camera

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("Sun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (0.75, 0.0, 0.0)

    plane = mesh_object(scene, "Plane", lambda bm: bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=kit.PLANE_SIZE / 2.0),
                        material("Plane.Material", (0.55, 0.50, 0.42), 0.8))
    plane.pass_index = 0

    drivers = [drive(sun, "rotation_euler", 2, scene, "(frame + seed) * 0.37")]
    objects = []
    for item in kit.OBJECTS:
        name = "%s.%02d" % (item["kind"].capitalize(), item["pass_index"])
        obj = mesh_object(scene, name, BUILDERS[item["kind"]], material(name + ".Material", item["colour"]))
        obj.pass_index = item["pass_index"]
        obj.location = (item["slot"][0], item["slot"][1], kit.KINDS[item["kind"]]["rest"])
        expressions = kit.expressions(item)
        drivers.append(drive(obj, "location", 0, scene, expressions["x"]))
        drivers.append(drive(obj, "location", 1, scene, expressions["y"]))
        drivers.append(drive(obj, "location", 2, scene, expressions["z"]))
        drivers.append(drive(obj, "rotation_euler", 2, scene, expressions["turn"]))
        objects.append((item, obj))
    return scene, camera, objects, drivers


def hold(scene, camera, objects, drivers):
    """Holds the built scene to kit.py on every frame; the findings, at most 50."""
    problems = []
    simple = sum(1 for driver in drivers if bool(getattr(driver, "is_simple_expression", False)))
    if simple != len(drivers):
        problems.append("%d of %d drivers are not simple expressions" % (len(drivers) - simple, len(drivers)))

    # The extent of each object's mesh as Blender has it, against the extent kit.py promises.
    for item, obj in objects:
        kind = kit.KINDS[item["kind"]]
        xs = [v.co.x for v in obj.data.vertices]
        ys = [v.co.y for v in obj.data.vertices]
        zs = [v.co.z + kind["rest"] for v in obj.data.vertices]
        left, right, front, back = kind["extent"]
        if min(xs) < -left - 1e-4 or max(xs) > right + 1e-4 or min(ys) < -front - 1e-4 or max(ys) > back + 1e-4 \
                or min(zs) < -1e-4 or max(zs) > kind["height"] + 1e-4:
            problems.append("object %d's mesh is larger than kit.py says" % item["pass_index"])

    smallest_gap = 1.0
    nearest_edge = 1.0
    counted = {category["id"]: 0 for category in kit.CATEGORIES}
    for frame in range(kit.FIRST_FRAME, kit.LAST_FRAME + 1):
        scene.frame_set(frame)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = [(item, obj.evaluated_get(depsgraph)) for item, obj in objects]
        on = [(item, obj) for item, obj in evaluated if obj.matrix_world.translation.z > -1.0]
        names = [item["pass_index"] for item, _ in on]
        if names != kit.present(frame):
            problems.append("frame %d: on the plane %s, kit.py says %s" % (frame, names, kit.present(frame)))
        boxes = {}
        for item, obj in on:
            counted[kit.KINDS[item["kind"]]["category"]] += 1
            projected = [world_to_camera_view(scene, camera, obj.matrix_world @ Vector(corner)) for corner in obj.bound_box]
            us = [p.x for p in projected]
            vs = [p.y for p in projected]
            boxes[item["pass_index"]] = (min(us), min(vs), max(us), max(vs))
        for index, (u0, v0, u1, v1) in boxes.items():
            nearest_edge = min(nearest_edge, u0, v0, 1.0 - u1, 1.0 - v1)
            if min(u0, v0, 1.0 - u1, 1.0 - v1) < kit.FRAME_MARGIN:
                problems.append("frame %d: object %d comes nearer than %.2f to the frame's edge" % (frame, index, kit.FRAME_MARGIN))
        keys = sorted(boxes)
        for i, a in enumerate(keys):
            for b in keys[i + 1:]:
                pa, pb = boxes[a], boxes[b]
                gap = max(pb[0] - pa[2], pa[0] - pb[2], pb[1] - pa[3], pa[1] - pb[3])
                smallest_gap = min(smallest_gap, gap)
                if gap <= 0.0:
                    problems.append("frame %d: objects %d and %d may cover each other" % (frame, a, b))
        if len(problems) >= 50:
            break
    scene.frame_set(kit.FIRST_FRAME)
    return problems, simple, smallest_gap, nearest_edge, counted


def main():
    args = arguments()
    out_path, report_path = args[0], args[1]
    scene, camera, objects, drivers = build()
    problems, simple, smallest_gap, nearest_edge, counted = hold(scene, camera, objects, drivers)
    if not problems:
        bpy.ops.wm.save_as_mainfile(filepath=out_path)

    report = {
        "blender": bpy.app.version_string,
        "name": kit.NAME,
        "frames": [kit.FIRST_FRAME, kit.LAST_FRAME],
        "resolution": [kit.WIDTH, kit.HEIGHT],
        "samples": kit.SAMPLES,
        "objects": [{"pass_index": item["pass_index"], "kind": item["kind"]} for item, _ in objects],
        "drivers": len(drivers),
        "drivers_simple": simple,
        "view_layers": [layer.name for layer in scene.view_layers if layer.use],
        "smallest_gap": smallest_gap,
        "nearest_edge": nearest_edge,
        "instances_by_category": counted,
        "problems": problems,
    }
    with open(report_path, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("VISION_KIT=" + json.dumps({k: report[k] for k in ("blender", "drivers", "drivers_simple", "view_layers", "smallest_gap", "nearest_edge")}))
    if problems:
        print("\n".join(problems))
        raise SystemExit(1)


main()
