"""Builds the scene of the render-metadata check: every metadata field Blender has, switched ON.

Run inside Blender:

    blender -b --factory-startup --python-exit-code 1 --python make_stamped_scene.py -- \
        <stamped.blend> <plain.blend> <scene.json>

A 64x64 scene (ground, cube, camera, sun) over frames 1-2, with a timeline marker and a note, saved
twice: "stamped" has every boolean use_stamp* field of the render settings on (enumerated from
Blender's RNA, burnt-in text included) and the metadata taken from the sequencer strips; "plain" is
the same scene with every field off, the reference the burnt-in check compares pixels with.
scene.json lists the fields this Blender has and which of them the stamped scene holds on.
"""

import json
import math
import sys

import bpy


def arguments():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def stamp_fields(settings):
    return [prop.identifier for prop in settings.bl_rna.properties
            if prop.identifier.startswith("use_stamp") and prop.type == "BOOLEAN"]


def enum_items(settings, name):
    try:
        return [item.identifier for item in settings.bl_rna.properties[name].enum_items]
    except (KeyError, AttributeError):
        return []


def mesh_object(scene, name, operator, location, color):
    operator(location=location)
    obj = bpy.context.active_object
    obj.name = name
    material = bpy.data.materials.new(name + "Material")
    material.diffuse_color = color
    if getattr(material, "node_tree", None) is None:
        try:
            material.use_nodes = True
        except (AttributeError, TypeError):
            pass
    tree = getattr(material, "node_tree", None)
    if tree is not None:
        for node in tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                node.inputs["Base Color"].default_value = color
    obj.data.materials.append(material)
    return obj


def build_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 2
    scene.render.resolution_x = 64
    scene.render.resolution_y = 64
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("World")
    world.color = (0.2, 0.2, 0.2)
    scene.world = world

    mesh_object(scene, "Ground", lambda location: bpy.ops.mesh.primitive_plane_add(size=8.0, location=location),
                (0.0, 0.0, 0.0), (0.5, 0.5, 0.5, 1.0))
    cube = mesh_object(scene, "Cube", lambda location: bpy.ops.mesh.primitive_cube_add(size=1.0, location=location),
                       (0.0, 0.0, 0.5), (0.8, 0.2, 0.1, 1.0))
    cube.rotation_euler = (0.0, 0.0, math.radians(25.0))

    bpy.ops.object.camera_add(location=(0.0, -5.0, 3.0))
    camera = bpy.context.active_object
    camera.rotation_euler = (math.radians(62.0), 0.0, 0.0)
    scene.camera = camera

    bpy.ops.object.light_add(type="SUN", location=(0.0, 0.0, 5.0))
    sun = bpy.context.active_object
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(40.0), math.radians(10.0), math.radians(30.0))

    scene.timeline_markers.new("metadata-marker", frame=1)

    # A depth pass, so a multilayer file has more than one part.
    for layer in scene.view_layers:
        layer.use_pass_z = True
    return scene


def set_fields(settings, fields, value, metadata_input):
    for name in fields:
        setattr(settings, name, value)
    if metadata_input in enum_items(settings, "metadata_input"):
        settings.metadata_input = metadata_input


def main():
    stamped_path, plain_path, report_path = arguments()[:3]

    scene = build_scene()
    settings = scene.render
    fields = stamp_fields(settings)
    settings.stamp_note_text = "metadata-note"

    set_fields(settings, fields, True, "STRIPS")
    stamped_on = [name for name in fields if getattr(settings, name)]
    stamped_input = getattr(settings, "metadata_input", None)
    bpy.ops.wm.save_as_mainfile(filepath=stamped_path, copy=True)

    set_fields(settings, fields, False, "SCENE")
    plain_on = [name for name in fields if getattr(settings, name)]
    bpy.ops.wm.save_as_mainfile(filepath=plain_path, copy=True)

    report = {
        "blender": bpy.app.version_string,
        "fields": fields,
        "metadata_input_items": enum_items(settings, "metadata_input"),
        "stamped_on": stamped_on,
        "stamped_metadata_input": stamped_input,
        "plain_on": plain_on,
    }
    with open(report_path, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
    print("RENDER_METADATA_SCENE=" + json.dumps(report))

    if sorted(stamped_on) != sorted(fields) or plain_on:
        print("RENDER_METADATA_SCENE_ERROR: the stamped scene must hold every field on, the plain scene none")
        sys.exit(1)


main()
