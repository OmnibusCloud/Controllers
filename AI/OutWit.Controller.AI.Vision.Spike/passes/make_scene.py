"""Builds the scene of the passes experiment and saves it as a .blend.

Run inside Blender:  blender -b --factory-startup --python make_scene.py -- <out.blend> <report.json>

A ground plane (pass index 0), a cube (pass index 1) and a sphere (pass index 2), a camera
and a sun. The cube's X location is driven by the frame number and a seed (the scene's custom
property "seed") through a simple expression, which Blender evaluates without running Python.
The sphere's Z location has a second driver whose expression needs Python: on a render node,
where scripts are not allowed to run, it is expected to stay at the sphere's own Z.
"""

import json
import math
import sys

import bmesh
import bpy
from mathutils import Vector

SEED = 7
FRAMES = 8
SIZE = 64

# A hash of (frame + seed) in [-1.5, 1.5): fract(sin(x) * 43758.5453) scaled.
CUBE_EXPRESSION = (
    "(sin((frame + seed) * 12.9898) * 43758.5453"
    " - floor(sin((frame + seed) * 12.9898) * 43758.5453)) * 3.0 - 1.5"
)

# The same kind of rig, but with a function only Python has: not a simple expression.
SPHERE_EXPRESSION = "0.6 + 0.0 * len(str(frame + seed))"

SPHERE_REST_Z = 2.0


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def material(name, color):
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
    mat.diffuse_color = color
    return mat


def mesh_object(scene, name, build, mat):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    build(bm)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    return obj


def seed_driver(obj, index, scene, expression):
    fcurve = obj.driver_add("location", index)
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
    world.color = (0.05, 0.05, 0.05)
    scene.world = world

    camera_data = bpy.data.cameras.new("Camera")
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    camera.location = (0.0, -7.0, 4.0)
    camera.rotation_euler = (Vector((0.0, 0.0, 0.5)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("Sun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(40.0), math.radians(10.0), math.radians(30.0))

    ground = mesh_object(
        scene, "Ground",
        lambda bm: bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=5.0),
        material("GroundMaterial", (0.4, 0.4, 0.4, 1.0)))
    ground.pass_index = 0

    cube = mesh_object(
        scene, "Cube",
        lambda bm: bmesh.ops.create_cube(bm, size=1.0),
        material("CubeMaterial", (0.8, 0.2, 0.1, 1.0)))
    cube.location = (0.0, 0.0, 0.5)
    cube.rotation_euler = (0.0, 0.0, math.radians(20.0))
    cube.pass_index = 1

    sphere = mesh_object(
        scene, "Sphere",
        lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=0.6),
        material("SphereMaterial", (0.1, 0.3, 0.8, 1.0)))
    sphere.location = (0.8, 1.0, SPHERE_REST_Z)
    sphere.pass_index = 2

    cube_driver = seed_driver(cube, 0, scene, CUBE_EXPRESSION)
    sphere_driver = seed_driver(sphere, 2, scene, SPHERE_EXPRESSION)

    bpy.ops.wm.save_as_mainfile(filepath=out_path)

    report = {
        "blender": bpy.app.version_string,
        "cube_driver": {
            "expression": cube_driver.expression,
            "is_simple_expression": bool(getattr(cube_driver, "is_simple_expression", False)),
            "is_valid": bool(cube_driver.is_valid),
        },
        "sphere_driver": {
            "expression": sphere_driver.expression,
            "is_simple_expression": bool(getattr(sphere_driver, "is_simple_expression", False)),
            "is_valid": bool(sphere_driver.is_valid),
            "rest_z": SPHERE_REST_Z,
        },
        "pass_index": {"Ground": ground.pass_index, "Cube": cube.pass_index, "Sphere": sphere.pass_index},
        "seed": SEED,
        "frames": FRAMES,
        "size": SIZE,
    }
    if report_path:
        with open(report_path, "w", encoding="utf-8") as handle:
            json.dump(report, handle, indent=2)
    print("VISION_SPIKE_SCENE=" + json.dumps(report))


main()
