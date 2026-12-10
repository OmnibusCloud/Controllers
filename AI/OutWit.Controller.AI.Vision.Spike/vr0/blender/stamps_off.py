"""Switches every metadata field off, as the Render controller does before any render (its own stage).

Run inside Blender before the configuration script:  ... --python stamps_off.py --python configure_vr0.py ...

Every boolean use_stamp* property of every scene goes off, and the metadata source is forced to the
scene, so no sequencer strip's metadata is copied into a file. What a file still carries after this
is what the experiment reports.
"""

import json
import sys

import bpy


def stamp_fields(settings):
    return [p.identifier for p in settings.bl_rna.properties
            if p.identifier.startswith("use_stamp") and p.type == "BOOLEAN"]


def stamps_off(settings):
    for name in stamp_fields(settings):
        try:
            setattr(settings, name, False)
        except (AttributeError, TypeError):
            pass
    try:
        settings.metadata_input = "SCENE"
    except (AttributeError, TypeError):
        pass


def main():
    left = []
    for scene in bpy.data.scenes:
        stamps_off(scene.render)
        left.extend(scene.name + ":" + name for name in stamp_fields(scene.render) if getattr(scene.render, name, False))
    print("VISION_VR0_STAMPS_OFF=" + json.dumps({"fields": stamp_fields(bpy.context.scene.render), "left_on": left}))
    sys.stdout.flush()


main()
