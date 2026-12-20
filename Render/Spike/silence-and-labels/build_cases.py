"""Builds the spike's scenes, each saved as <out>/<case>.blend, and a JSON of what Blender says of each.

    blender -b --factory-startup --python build_cases.py -- <out>

Label scenes are 128x128; pass index 1 is the labelled object, 2 the wall behind it. A case that cannot be built is
recorded with its error and the others go on.
"""

import json
import math
import os
import sys
import traceback

import bpy

OUT = sys.argv[sys.argv.index("--") + 1]
NOTES = {}


def fresh(size=128, samples=4):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.use_denoising = False
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    for layer in scene.view_layers:
        layer.use_pass_object_index = True
    settings = scene.render.image_settings
    if hasattr(settings, "media_type"):
        settings.media_type = "MULTI_LAYER_IMAGE"
    settings.file_format = "OPEN_EXR_MULTILAYER"
    settings.exr_codec = "ZIP"
    settings.color_depth = "16"
    world = bpy.data.worlds.new("World")
    world.color = (0.4, 0.4, 0.45)
    scene.world = world
    data = bpy.data.cameras.new("Camera")
    camera = bpy.data.objects.new("Camera", data)
    camera.location = (0.0, -10.0, 0.0)
    camera.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    scene.collection.objects.link(camera)
    scene.camera = camera
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", type="SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (0.8, 0.1, 0.3)
    scene.collection.objects.link(sun)
    return scene


def material(name, alpha=None, checker=False):
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except (AttributeError, TypeError):
        pass
    tree = mat.node_tree
    shader = next(node for node in tree.nodes if node.type == "BSDF_PRINCIPLED")
    if alpha is not None:
        shader.inputs["Alpha"].default_value = alpha
    if checker:
        node = tree.nodes.new("ShaderNodeTexChecker")
        node.inputs["Scale"].default_value = 8.0
        node.inputs["Color1"].default_value = (1, 1, 1, 1)
        node.inputs["Color2"].default_value = (0, 0, 0, 1)
        tree.links.new(node.outputs["Color"], shader.inputs["Alpha"])
    return mat


def sphere(name, index, location=(0, 0, 0), radius=1.0, link=True, mat=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=radius, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.pass_index = index
    obj.data.materials.append(mat or material(name))
    if not link:
        for collection in list(obj.users_collection):
            collection.objects.unlink(obj)
    return obj


def quad(name, index, size, y, mat=None):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0, y, 0), rotation=(math.radians(90.0), 0, 0))
    obj = bpy.context.object
    obj.name = name
    obj.pass_index = index
    obj.data.materials.append(mat or material(name))
    return obj


def note(case, **more):
    scene = bpy.context.scene
    depsgraph = bpy.context.evaluated_depsgraph_get()
    instances = {}
    for item in depsgraph.object_instances:
        if item.is_instance:
            key = "source %d of instancer %d" % (item.object.original.pass_index, item.parent.original.pass_index if item.parent else -1)
            instances[key] = instances.get(key, 0) + 1
    NOTES[case] = {"scene_objects": {obj.name: obj.pass_index for obj in scene.objects}, "instances": instances, **more}


def save(case, **more):
    note(case, **more)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, case + ".blend"), compress=False)


def sharp():
    fresh()
    sphere("Thing", 1)
    quad("Wall", 2, 40, 6)
    save("label-sharp")


def lens():
    scene = fresh()
    sphere("Thing", 1)
    quad("Wall", 2, 40, 6)
    scene.camera.data.dof.use_dof = True
    scene.camera.data.dof.focus_distance = 16.0
    scene.camera.data.dof.aperture_fstop = 0.05
    save("label-lens")


def blur(case, on):
    scene = fresh()
    obj = sphere("Thing", 1, radius=0.6)
    quad("Wall", 2, 40, 6)
    driver = obj.driver_add("location", 0).driver
    driver.type = "SCRIPTED"
    driver.expression = "floor(frame) % 2 * 4 - 2"
    scene.render.use_motion_blur = on
    save(case, shutter=scene.render.motion_blur_shutter, position=str(getattr(scene.render, "motion_blur_position", "")),
         simple=bool(driver.is_simple_expression))


def veil():
    fresh()
    sphere("Thing", 1, mat=material("Veil", alpha=0.3))
    quad("Wall", 2, 40, 6)
    save("label-veil")


def leaf():
    fresh()
    quad("Leaf", 1, 3, 0, mat=material("Leaf", checker=True))
    quad("Wall", 2, 40, 6)
    save("label-leaf")


def leaf_world():
    fresh()
    quad("Leaf", 1, 3, 0, mat=material("Leaf", checker=True))
    save("label-leaf-world")


def copies_collection():
    scene = fresh()
    asset = bpy.data.collections.new("Asset")
    obj = sphere("Source", 5, radius=0.7, link=False)
    asset.objects.link(obj)
    for number, x in enumerate((-2.0, 2.0)):
        empty = bpy.data.objects.new("Copy%d" % number, None)
        empty.pass_index = 7 + number
        empty.location = (x, 0, 0)
        empty.instance_type = "COLLECTION"
        empty.instance_collection = asset
        scene.collection.objects.link(empty)
    bpy.context.view_layer.update()
    save("label-copies-collection")


def copies_nodes(case, primitive):
    scene = fresh()
    source = None if primitive else sphere("Source", 5, location=(0, 60, 0), radius=0.7)
    mesh = bpy.data.meshes.new("Scatter")
    scatter = bpy.data.objects.new("Scatter", mesh)
    scatter.pass_index = 9
    scene.collection.objects.link(scatter)
    group = bpy.data.node_groups.new("Scatter", "GeometryNodeTree")
    group.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    out = group.nodes.new("NodeGroupOutput")
    line = group.nodes.new("GeometryNodeMeshLine")
    line.inputs["Count"].default_value = 2
    line.inputs["Start Location"].default_value = (-2, 0, 0)
    line.inputs["Offset"].default_value = (4, 0, 0)
    place = group.nodes.new("GeometryNodeInstanceOnPoints")
    group.links.new(line.outputs[0], place.inputs["Points"])
    if primitive:
        shape = group.nodes.new("GeometryNodeMeshUVSphere")
        shape.inputs["Radius"].default_value = 0.7
        group.links.new(shape.outputs[0], place.inputs["Instance"])
    else:
        info = group.nodes.new("GeometryNodeObjectInfo")
        info.inputs["Object"].default_value = source
        for socket in info.inputs:
            if socket.name == "As Instance":
                socket.default_value = True
        group.links.new(info.outputs["Geometry"], place.inputs["Instance"])
    group.links.new(place.outputs[0], out.inputs[0])
    scatter.modifiers.new("Scatter", "NODES").node_group = group
    bpy.context.view_layer.update()
    save(case)


def copies_vertices():
    scene = fresh()
    mesh = bpy.data.meshes.new("Points")
    mesh.from_pydata([(-2, 0, 0), (2, 0, 0)], [], [])
    points = bpy.data.objects.new("Points", mesh)
    points.pass_index = 9
    points.instance_type = "VERTS"
    scene.collection.objects.link(points)
    child = sphere("Source", 5, radius=0.7)
    child.parent = points
    bpy.context.view_layer.update()
    save("label-copies-vertices")


def copies_particles():
    fresh()
    source = sphere("Source", 5, location=(0, 60, 0), radius=0.5)
    ground = quad("Emitter", 9, 4, 0)
    system = ground.modifiers.new("Scatter", "PARTICLE_SYSTEM").particle_system
    settings = system.settings
    settings.count = 4
    settings.frame_start = settings.frame_end = 1
    settings.lifetime = 100
    settings.physics_type = "NO"
    settings.render_type = "OBJECT"
    settings.instance_object = source
    settings.particle_size = 0.5
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()
    save("label-copies-particles")


def subset():
    scene = fresh()
    sphere("Thing", 1)
    quad("Wall", 2, 40, 6)
    scene.cycles.use_sample_subset = True
    scene.cycles.sample_offset = 1
    scene.cycles.sample_subset_length = 4
    save("label-subset")


def layer_samples():
    scene = fresh(samples=3)
    sphere("Thing", 1)
    scene.view_layers[0].samples = 7
    save("label-layer-samples", use_layer_samples=str(scene.cycles.use_layer_samples))


def crowd(scene, count=6, glass=True):
    for x in range(count):
        for z in range(count):
            bpy.ops.mesh.primitive_monkey_add(size=1.2, location=((x - count / 2 + 0.5) * 1.3, 0, (z - count / 2 + 0.5) * 1.3))
            obj = bpy.context.object
            modifier = obj.modifiers.new("Smooth", "SUBSURF")
            modifier.levels = modifier.render_levels = 2
            mat = material("M%d%d" % (x, z))
            if glass:
                shader = next(node for node in mat.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
                for name in ("Transmission Weight", "Transmission"):
                    if name in shader.inputs:
                        shader.inputs[name].default_value = 1.0
                        break
                shader.inputs["Roughness"].default_value = 0.2
            obj.data.materials.append(mat)


def time_samples():
    scene = fresh(size=1024, samples=4096)
    crowd(scene)
    save("time-samples")


def time_one_sample():
    scene = fresh(size=8192, samples=4)
    scene.cycles.use_auto_tile = False
    crowd(scene)
    save("time-one-sample")


def time_tiles():
    scene = fresh(size=6144, samples=16)
    scene.cycles.use_auto_tile = True
    scene.cycles.tile_size = 1024
    crowd(scene)
    save("time-tiles")


def time_scene():
    scene = fresh(size=64, samples=1)
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=10, y_subdivisions=10, size=8)
    modifier = bpy.context.object.modifiers.new("Dense", "SUBSURF")
    modifier.subdivision_type = "SIMPLE"
    modifier.levels = 0
    modifier.render_levels = 8
    for number in range(400):
        mesh = bpy.data.meshes.new("Small%d" % number)
        mesh.from_pydata([(0, 0, 0), (0.1, 0, 0), (0, 0, 0.1)], [], [(0, 1, 2)])
        obj = bpy.data.objects.new("Small%d" % number, mesh)
        obj.location = (number % 20 * 0.3 - 3, -1, number // 20 * 0.3 - 3)
        scene.collection.objects.link(obj)
    save("time-scene")


def time_denoise():
    scene = fresh(size=4096, samples=1)
    scene.cycles.use_denoising = True
    crowd(scene, count=3, glass=False)
    save("time-denoise")


def time_eevee():
    scene = fresh(size=1024, samples=1)
    keys = bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys()
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in keys else "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 64
    crowd(scene, count=3, glass=False)
    save("time-eevee")


CASES = [sharp, lens, lambda: blur("label-blur-off", False), lambda: blur("label-blur-on", True), veil, leaf, leaf_world,
         copies_collection, lambda: copies_nodes("label-copies-nodes", False), lambda: copies_nodes("label-copies-nodes-own", True),
         copies_vertices, copies_particles, subset, layer_samples, time_samples, time_one_sample, time_tiles, time_scene,
         time_denoise, time_eevee]

os.makedirs(OUT, exist_ok=True)
FAILED = []
for build in CASES:
    try:
        build()
    except Exception:  # noqa: BLE001 - the other cases go on
        FAILED.append(traceback.format_exc())
        print(FAILED[-1])
with open(os.path.join(OUT, "notes.json"), "w", encoding="utf-8") as handle:
    json.dump({"blender": bpy.app.version_string, "cases": NOTES, "failed": FAILED}, handle, indent=1)
