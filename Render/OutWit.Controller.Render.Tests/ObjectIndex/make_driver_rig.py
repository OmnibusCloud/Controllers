"""Builds a scene whose drivers read custom properties, for what Render.ValidateBlend says of it.

Run inside Blender:

    blender -b --factory-startup --python-exit-code 1 --python make_driver_rig.py -- <out.blend>

Three properties are set by a driver and read by another driver of the same data block, which Blender may evaluate too
early: "place" of the object "Box", one number of its array "shade", and "tilt" of the scene (read as a property of the
active scene). Left alone is what Blender waits for or nobody has to wait for: a driven property of another object and
of the scene ("turn"), a driven transform channel, a property that nothing drives (the scene's "seed"), a driven
property that nobody reads, and a driver that is switched off.
"""

import sys

import bpy


def arguments():
    return sys.argv[sys.argv.index("--") + 1:]


def drive(owner, path, expression, index=-1, **variables):
    """Sets a number by an expression; each variable is (a data block or None for the active scene, its path)."""
    curve = owner.driver_add(path, index) if index >= 0 else owner.driver_add(path)
    curve.driver.type = "SCRIPTED"
    for name, (source, source_path) in variables.items():
        variable = curve.driver.variables.new()
        variable.name = name
        if source is None:
            variable.type = "CONTEXT_PROP"
            variable.targets[0].context_property = "ACTIVE_SCENE"
        else:
            variable.type = "SINGLE_PROP"
            variable.targets[0].id_type = source.id_type
            variable.targets[0].id = source
        variable.targets[0].data_path = source_path
    curve.driver.expression = expression
    if not curve.driver.is_simple_expression:
        raise SystemExit("not a simple expression: " + expression)
    return curve


def empty(name):
    made = bpy.data.objects.new(name, None)
    scene.collection.objects.link(made)
    return made


scene = bpy.context.scene
for old in list(bpy.data.objects):
    bpy.data.objects.remove(old, do_unlink=True)
scene.render.engine = "CYCLES"
scene.camera = bpy.data.objects.new("Lens", bpy.data.cameras.new("Lens"))
scene.collection.objects.link(scene.camera)
scene["seed"] = 7.0
scene["turn"] = 0.0
scene["tilt"] = 0.0

box, follower, lamp = empty("Box"), empty("Follower"), bpy.data.lights.new("Lamp", type="POINT")
scene.collection.objects.link(bpy.data.objects.new("Lamp", lamp))
box["place"] = 0.0
box["shade"] = [0.0, 0.0]
drive(box, '["place"]', "frame + seed", seed=(scene, '["seed"]'))
drive(box, '["shade"]', "frame * 2", index=1)
drive(scene, '["tilt"]', "frame * 0.1")
drive(scene, '["turn"]', "tilt * 2", tilt=(None, '["tilt"]'))
drive(box, "location", "place", index=0, place=(box, '["place"]'))
drive(follower, "location", "place + 1", index=0, place=(box, '["place"]'))
drive(follower, "rotation_euler", "turn", index=2, turn=(None, '["turn"]'))
drive(box, "rotation_euler", "shade", index=2, shade=(box, '["shade"][1]'))
drive(lamp, "energy", "shade", shade=(box, '["shade"][1]'))

holder, safe, quiet = empty("Holder"), empty("Safe"), empty("Quiet")
quiet["alone"] = 0.0
quiet["old"] = 0.0
drive(holder, "location", "frame", index=0)
drive(safe, "location", "place", index=0, place=(holder, "location[0]"))
drive(quiet, '["alone"]', "frame")
drive(quiet, '["old"]', "frame").mute = True
drive(quiet, "location", "old", index=0, old=(quiet, '["old"]'))

bpy.ops.wm.save_as_mainfile(filepath=arguments()[0], compress=False)
print("RENDER_INDEX driver rig saved")
