"""Builds a scene whose object index labels cannot follow it, for what Render.ValidateBlend says of it.

Run inside Blender:

    blender -b --factory-startup --python-exit-code 1 --python make_label_rig.py -- <out.blend>

One of each: a camera with depth of field, motion blur, a half-transparent material ("Veil"), a material whose
opacity is a texture ("Leaf"), and two copies of an object of a collection that is not linked to the scene
("Mug", pass index 5), which no list of the scene's objects has. An opaque object ("Plain") and its material
are there to be left alone.
"""

import sys

import bpy


def arguments():
    return sys.argv[sys.argv.index("--") + 1:]


def face(name, pass_index, material=None, collection=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)], [], [(0, 1, 2, 3)])
    if material is not None:
        mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    obj.pass_index = pass_index
    (collection or bpy.context.scene.collection).objects.link(obj)
    return obj


def material(name, alpha=1.0, texture=False):
    made = bpy.data.materials.new(name)
    if made.node_tree is None:
        made.use_nodes = True
    shader = next(node for node in made.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Alpha"].default_value = alpha
    if texture:
        checker = made.node_tree.nodes.new("ShaderNodeTexChecker")
        made.node_tree.links.new(checker.outputs["Color"], shader.inputs["Alpha"])
    return made


scene = bpy.context.scene
for old in list(bpy.data.objects):
    bpy.data.objects.remove(old, do_unlink=True)
scene.render.engine = "CYCLES"
scene.render.use_motion_blur = True
scene.camera = bpy.data.objects.new("Lens", bpy.data.cameras.new("Lens"))
scene.collection.objects.link(scene.camera)
scene.camera.data.dof.use_dof = True

face("Plain", 1, material("Paint"))
face("Window", 2, material("Veil", alpha=0.3))
face("Plant", 3, material("Leaf", texture=True))

asset = bpy.data.collections.new("Asset")
face("Mug", 5, collection=asset)
for number in range(2):
    copy = bpy.data.objects.new("Copy%d" % number, None)
    copy.location = (number * 2.0, 0.0, 0.0)
    copy.instance_type = "COLLECTION"
    copy.instance_collection = asset
    scene.collection.objects.link(copy)

bpy.ops.wm.save_as_mainfile(filepath=arguments()[0], compress=False)
print("RENDER_INDEX label rig saved")
