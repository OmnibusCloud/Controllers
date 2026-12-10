"""Builds the fixed rig of the Render Blender check and saves it as a .blend.

Run inside Blender:

    blender -b --factory-startup --python-exit-code 1 --python make_index_rig.py -- <out.blend> <absolute image path>

The rig, 64x64, Cycles:

- a ground plane (pass index 0), a cube (pass index 1) and a sphere (pass index 2), a camera and a sun;
- the cube's X location is driven by the frame and a seed (the scene's custom property "seed") through a
  simple expression, which Blender evaluates without Python: the way a dataset rig makes sample N from
  frame N;
- the sphere's Z location and the cube material's roughness are driven by expressions that need Python:
  a render node runs no Python, so both keep the value a failed driver leaves (Render.ValidateBlend lists
  them as scripted drivers);
- a cube hidden from renders (pass index 3): it must write no pixel;
- three view layers: "ViewLayer" and "Second" render, "Disabled" does not;
- two images no material uses (each kept by a fake user), whose files do not exist: one beside the
  scene ("//textures/missing_relative.png") and one outside its folder (the absolute path given), so
  that Render.ValidateBlend has a path of each kind to name;
- the denoiser off, so the options' Denoise = false leaves no denoising pass in the file.

Every number is written out, none computed by the platform's maths library (the camera's rotation
included), so every runner builds the same rig.
"""

import math
import sys

import bmesh
import bpy

SEED = 7
FRAMES = 4
SIZE = 64
SAMPLES = 16

# A hash of (frame + seed) in [-1.5, 1.5): fract(sin(x) * 43758.5453) scaled. Only Blender's simple
# expression evaluator runs it: no Python.
CUBE_EXPRESSION = (
    "(sin((frame + seed) * 12.9898) * 43758.5453"
    " - floor(sin((frame + seed) * 12.9898) * 43758.5453)) * 3.0 - 1.5"
)

# len() and str() are not in the simple expression evaluator: these need Python.
SPHERE_EXPRESSION = "0.6 + 0.0 * len(str(frame + seed))"
ROUGHNESS_EXPRESSION = "0.5 + 0.0 * len(str(frame))"

SPHERE_REST_Z = 2.0

# The camera at (0, -7, 4) looks at (0, 0, 0.5): a rotation about X by atan2(7, 3.5), written out.
CAMERA_ROTATION_X = 1.1071487177940904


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


def seeded_driver(owner, path, index, scene, expression):
    fcurve = owner.driver_add(path, index) if index is not None else owner.driver_add(path)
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


def missing_image(name, path):
    image = bpy.data.images.new(name, 4, 4)
    image.source = "FILE"
    image.filepath = path
    image.use_fake_user = True
    return image


def main():
    args = arguments()
    out_path = args[0]
    absolute_image = args[1]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = False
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
    camera.rotation_euler = (CAMERA_ROTATION_X, 0.0, 0.0)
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

    cube_material = material("CubeMaterial", (0.8, 0.2, 0.1, 1.0))
    cube = mesh_object(scene, "Cube", lambda bm: bmesh.ops.create_cube(bm, size=1.0), cube_material)
    cube.location = (0.0, 0.0, 0.5)
    cube.rotation_euler = (0.0, 0.0, math.radians(20.0))
    cube.pass_index = 1

    sphere = mesh_object(
        scene, "Sphere",
        lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=0.6),
        material("SphereMaterial", (0.1, 0.3, 0.8, 1.0)))
    sphere.location = (0.8, 1.0, SPHERE_REST_Z)
    sphere.pass_index = 2

    hidden = mesh_object(
        scene, "Hidden",
        lambda bm: bmesh.ops.create_cube(bm, size=1.2),
        material("HiddenMaterial", (0.9, 0.9, 0.1, 1.0)))
    hidden.location = (-0.9, 0.4, 0.6)
    hidden.pass_index = 3
    hidden.hide_render = True

    seeded_driver(cube, "location", 0, scene, CUBE_EXPRESSION)
    seeded_driver(sphere, "location", 2, scene, SPHERE_EXPRESSION)
    principled = next(node for node in cube_material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    seeded_driver(principled.inputs["Roughness"], "default_value", None, scene, ROUGHNESS_EXPRESSION)

    scene.view_layers[0].name = "ViewLayer"
    scene.view_layers.new("Second")
    disabled = scene.view_layers.new("Disabled")
    disabled.use = False

    # Saved once first, so that "//" (the scene's folder) means the folder the rig is saved in; the
    # images' paths are set and saved after that, as they are.
    bpy.ops.wm.save_as_mainfile(filepath=out_path)
    missing_image("MissingRelative", "//textures/missing_relative.png")
    missing_image("MissingAbsolute", absolute_image)
    bpy.ops.wm.save_mainfile()

    paths = sorted(image.filepath for image in bpy.data.images)
    print("RENDER_INDEX_RIG=%d objects, %d view layers, images %s" % (len(scene.objects), len(scene.view_layers), len(paths)))


main()
