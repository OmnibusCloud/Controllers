"""The template kit objects-on-plane: every number of the scene, in one place.

make_kit.py builds the .blend from these numbers inside Blender; make_expected.py writes the manifest and the
expectations of a run from them without Blender; check_kit.py holds a rendered chunk's rows to them. Nothing here
imports Blender.

The scene: ten kitchen objects (three mugs, three bowls, two plates, two bottles), each with its own pass_index, one
to a slot of a 4 x 3 grid on a large plane, seen by a fixed camera from above at an angle. Frame N is sample N. Every
object's place in its slot (x, y), its turn about z, and whether it is on the plane at all are simple expressions of
`frame` and the scene's `seed`, which Blender evaluates without running Python:

    x        = slot x + JITTER * sin((frame + seed) * fx + px)
    y        = slot y + JITTER * cos((frame + seed) * fy + py)
    turn     = (frame + seed) * fr
    z        = rest z - SINK * (sin((frame + seed) * fp + pp) <= threshold)

An object whose presence wave is at or below its threshold sinks under the plane, where no camera ray reaches it: it
is not in the frame's labels. The slots are far enough apart, and the camera high enough, that two objects on the
plane never cover each other and none leaves the frame: the labels of a frame are exactly the objects on the plane,
which this module predicts for any frame. The sun turns with the frame, so the shadows change; the object index does
not see shadows.
"""

import math

NAME = "objects-on-plane"
SEED = 7
FIRST_FRAME = 1
LAST_FRAME = 10000
WIDTH = 320
HEIGHT = 240
SAMPLES = 32

JITTER = 0.30
SINK = 6.0

# The camera: at CAMERA_LOCATION, turned CAMERA_TILT radians about x from looking straight down (atan(4.5 / 9)), so it
# looks at the origin; a 30 mm lens on a 36 mm sensor fitted to the width.
CAMERA_LOCATION = (0.0, -4.5, 9.0)
CAMERA_TILT = 0.4636476090008061
CAMERA_LENS = 30.0
CAMERA_SENSOR = 36.0

PLANE_SIZE = 40.0

CATEGORIES = [
    {"id": 1, "name": "mug", "supercategory": "kitchen"},
    {"id": 2, "name": "bowl", "supercategory": "kitchen"},
    {"id": 3, "name": "plate", "supercategory": "kitchen"},
    {"id": 4, "name": "bottle", "supercategory": "kitchen"},
]

# The kinds of object: their category, their half-extent in x and y about the origin (a mug's handle sticks out on
# +x), their height above the plane, and the z of the object's origin when it stands on the plane.
KINDS = {
    "mug": {"category": 1, "extent": (0.26, 0.40, 0.26, 0.26), "height": 0.46, "rest": 0.0},
    "bowl": {"category": 2, "extent": (0.42, 0.42, 0.42, 0.42), "height": 0.30, "rest": 0.30},
    "plate": {"category": 3, "extent": (0.46, 0.46, 0.46, 0.46), "height": 0.05, "rest": 0.0},
    "bottle": {"category": 4, "extent": (0.17, 0.17, 0.17, 0.17), "height": 0.90, "rest": 0.0},
}

# The ten objects: pass_index, kind, slot (x, y), colour, and the five rates and phases of their waves
# (presence rate, presence phase, presence threshold, jitter rates fx and fy, turn rate fr). The rates are
# incommensurate, so the objects come and go independently of each other.
SLOTS_X = (-3.3, -1.1, 1.1, 3.3)
SLOTS_Y = (-2.2, 0.0, 2.2)

OBJECTS = [
    {"pass_index": 1, "kind": "mug", "slot": (SLOTS_X[0], SLOTS_Y[0]), "colour": (0.80, 0.12, 0.10), "fp": 0.4130, "pp": 0.30, "t": -0.30, "fx": 0.371, "fy": 0.293, "fr": 0.131},
    {"pass_index": 2, "kind": "mug", "slot": (SLOTS_X[2], SLOTS_Y[1]), "colour": (0.95, 0.85, 0.75), "fp": 0.5170, "pp": 1.10, "t": -0.10, "fx": 0.443, "fy": 0.347, "fr": 0.149},
    {"pass_index": 3, "kind": "mug", "slot": (SLOTS_X[3], SLOTS_Y[2]), "colour": (0.10, 0.30, 0.75), "fp": 0.3310, "pp": 2.30, "t": 0.10, "fx": 0.517, "fy": 0.401, "fr": 0.167},
    {"pass_index": 4, "kind": "bowl", "slot": (SLOTS_X[1], SLOTS_Y[0]), "colour": (0.90, 0.70, 0.20), "fp": 0.4790, "pp": 0.70, "t": -0.20, "fx": 0.589, "fy": 0.455, "fr": 0.185},
    {"pass_index": 5, "kind": "bowl", "slot": (SLOTS_X[0], SLOTS_Y[2]), "colour": (0.20, 0.65, 0.30), "fp": 0.3730, "pp": 1.90, "t": 0.00, "fx": 0.661, "fy": 0.509, "fr": 0.203},
    {"pass_index": 6, "kind": "bowl", "slot": (SLOTS_X[3], SLOTS_Y[0]), "colour": (0.85, 0.85, 0.90), "fp": 0.5530, "pp": 2.90, "t": 0.20, "fx": 0.733, "fy": 0.563, "fr": 0.221},
    {"pass_index": 7, "kind": "plate", "slot": (SLOTS_X[1], SLOTS_Y[2]), "colour": (0.95, 0.95, 0.95), "fp": 0.4370, "pp": 0.50, "t": -0.40, "fx": 0.299, "fy": 0.617, "fr": 0.239},
    {"pass_index": 8, "kind": "plate", "slot": (SLOTS_X[0], SLOTS_Y[1]), "colour": (0.60, 0.40, 0.25), "fp": 0.3970, "pp": 1.50, "t": 0.00, "fx": 0.353, "fy": 0.671, "fr": 0.257},
    {"pass_index": 9, "kind": "bottle", "slot": (SLOTS_X[2], SLOTS_Y[0]), "colour": (0.15, 0.45, 0.20), "fp": 0.5890, "pp": 2.10, "t": -0.20, "fx": 0.407, "fy": 0.725, "fr": 0.275},
    {"pass_index": 10, "kind": "bottle", "slot": (SLOTS_X[2], SLOTS_Y[2]), "colour": (0.55, 0.30, 0.10), "fp": 0.3610, "pp": 0.90, "t": 0.30, "fx": 0.461, "fy": 0.779, "fr": 0.293},
]

# The phases of the jitter, from the pass index: px = 0.7 * pass_index, py = 0.5 * pass_index.
PX = 0.7
PY = 0.5

# How far a presence wave must be from its threshold on every frame of the scene: a smaller gap could round to the
# other side on another platform's sine.
PRESENCE_MARGIN = 1e-9

# How far inside the frame, as a share of its width and height, every object on the plane stays.
FRAME_MARGIN = 0.02


def number(value):
    """A number as a driver's expression writes it."""
    return repr(float(value))


def expressions(item):
    """The four driver expressions of an object: x, y, the turn about z, and z."""
    kind = KINDS[item["kind"]]
    index = item["pass_index"]
    sx, sy = item["slot"]
    return {
        "x": "%s + %s * sin((frame + seed) * %s + %s)" % (number(sx), number(JITTER), number(item["fx"]), number(PX * index)),
        "y": "%s + %s * cos((frame + seed) * %s + %s)" % (number(sy), number(JITTER), number(item["fy"]), number(PY * index)),
        "turn": "(frame + seed) * %s" % number(item["fr"]),
        "z": "%s - %s * (sin((frame + seed) * %s + %s) <= %s)" % (number(kind["rest"]), number(SINK), number(item["fp"]), number(item["pp"]), number(item["t"])),
    }


def wave(item, frame):
    """The presence wave of an object at a frame, as its z expression computes it."""
    return math.sin((frame + SEED) * item["fp"] + item["pp"])


def present(frame):
    """The pass indexes of the objects on the plane at a frame, ascending: the frame's labels."""
    return [item["pass_index"] for item in OBJECTS if wave(item, frame) > item["t"]]


def category_of(pass_index):
    return KINDS[next(item for item in OBJECTS if item["pass_index"] == pass_index)["kind"]]["category"]


def placement(item, frame):
    """Where an object stands at a frame: x, y, the turn about z (radians)."""
    index = item["pass_index"]
    t = frame + SEED
    sx, sy = item["slot"]
    return (sx + JITTER * math.sin(t * item["fx"] + PX * index),
            sy + JITTER * math.cos(t * item["fy"] + PY * index),
            t * item["fr"])


def project(point):
    """A world point in the camera's frame: (u, v) from the left and from the bottom, 0..1 inside the frame."""
    cx, cy, cz = CAMERA_LOCATION
    dx, dy, dz = point[0] - cx, point[1] - cy, point[2] - cz
    c, s = math.cos(CAMERA_TILT), math.sin(CAMERA_TILT)
    right = dx
    up = dy * c + dz * s
    forward = dy * s - dz * c
    scale = CAMERA_LENS / CAMERA_SENSOR
    return (0.5 + right / forward * scale, 0.5 + up / forward * scale * WIDTH / HEIGHT)


def corners(item, frame):
    """The eight corners of an object's box (its extent turned with it, from the plane to its top) at a frame."""
    kind = KINDS[item["kind"]]
    x, y, turn = placement(item, frame)
    left, right, front, back = kind["extent"][0], kind["extent"][1], kind["extent"][2], kind["extent"][3]
    c, s = math.cos(turn), math.sin(turn)
    points = []
    for ox in (-left, right):
        for oy in (-front, back):
            for oz in (0.0, kind["height"]):
                points.append((x + ox * c - oy * s, y + ox * s + oy * c, oz))
    return points


def footprint(item, frame):
    """The rectangle, in the frame, that holds the projection of an object's box: (u0, v0, u1, v1)."""
    projected = [project(point) for point in corners(item, frame)]
    us = [p[0] for p in projected]
    vs = [p[1] for p in projected]
    return min(us), min(vs), max(us), max(vs)


def design_problems(first=FIRST_FRAME, last=LAST_FRAME, limit=20):
    """Where the scene breaks its promise on frames first..last: a presence wave too near its threshold, an object
    that leaves the frame, two objects whose boxes could cover each other in the frame."""
    problems = []
    for frame in range(first, last + 1):
        for item in OBJECTS:
            if abs(wave(item, frame) - item["t"]) <= PRESENCE_MARGIN:
                problems.append("frame %d: object %d's presence wave is at its threshold" % (frame, item["pass_index"]))
        on = [item for item in OBJECTS if item["pass_index"] in present(frame)]
        boxes = {item["pass_index"]: footprint(item, frame) for item in on}
        for index, (u0, v0, u1, v1) in boxes.items():
            if u0 < FRAME_MARGIN or v0 < FRAME_MARGIN or u1 > 1 - FRAME_MARGIN or v1 > 1 - FRAME_MARGIN:
                problems.append("frame %d: object %d leaves the frame" % (frame, index))
        keys = sorted(boxes)
        for i, a in enumerate(keys):
            for b in keys[i + 1:]:
                pa, pb = boxes[a], boxes[b]
                if pa[0] < pb[2] and pb[0] < pa[2] and pa[1] < pb[3] and pb[1] < pa[3]:
                    problems.append("frame %d: objects %d and %d may cover each other" % (frame, a, b))
        if len(problems) >= limit:
            break
    return problems


def counts(first, last):
    """What the labels of frames first..last hold, by category: instances, frames with the category, and frames
    without any object."""
    by_category = {category["id"]: {"instances": 0, "frames": 0} for category in CATEGORIES}
    empty = 0
    for frame in range(first, last + 1):
        labels = present(frame)
        if not labels:
            empty += 1
        seen = set()
        for pass_index in labels:
            category = category_of(pass_index)
            by_category[category]["instances"] += 1
            seen.add(category)
        for category in seen:
            by_category[category]["frames"] += 1
    return by_category, empty


if __name__ == "__main__":
    found = design_problems()
    print("\n".join(found) if found else "the design holds on frames %d..%d" % (FIRST_FRAME, LAST_FRAME))
    for first, last in ((1, 64), (1, 1000), (1, 10000)):
        by_category, empty = counts(first, last)
        print(first, last, by_category, "empty", empty)
