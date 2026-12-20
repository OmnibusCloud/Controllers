"""Puts Cycles on whatever Metal device there is, a virtual machine's paravirtual one included: the render that does not end."""
import bpy
prefs = bpy.context.preferences.addons["cycles"].preferences
prefs.compute_device_type = "METAL"
prefs.refresh_devices()
for device in prefs.devices:
    device.use = device.type != "CPU"
    print("SPIKE_DEVICE", device.type, device.name, device.use, flush=True)
bpy.context.scene.cycles.device = "GPU"
