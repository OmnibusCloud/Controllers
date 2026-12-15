"""Writes the kit's manifest and the machine-readable twin of EXPECTED.md from kit.py, without Blender.

    python -I make_expected.py            writes manifest.json and EXPECTED.json beside it
    python -I make_expected.py --check    holds the committed files to what it would write (exit 1 when they differ)

EXPECTED.json (vision-live-expected/1) is what `vision-live check <folder> --expected EXPECTED.json --run <name>`
holds a run's documents to. A number is either exact or {"min": a, "max": b}. The runs:

    preview        VisionPreview of frames 1..64: the first 32 frames in 4 chunks of 8, no copies
    64             VisionDataset of frames 1..64, every chunk twice (the Blender job's rehearsal of a run)
    1k, 10k        VisionDataset of frames 1..1,000 and 1..10,000 at the default rate (5 %)

The labels of a frame are exactly the objects kit.present() names, so the counts of an honest run are exact. The frames
with two agreeing copies depend on which chunks were sampled (a run's last chunk may be short), so they are ranges.
"""

import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402

SCHEMA = "vision-live-expected/1"
DEFAULT_RATE = 0.05
LARGE_RUN_FRAMES = 6400


def manifest():
    return {
        "schema": "vision-manifest/1",
        "name": kit.NAME,
        "categories": kit.CATEGORIES,
        "instances": [{"pass_index": item["pass_index"], "category_id": kit.KINDS[item["kind"]]["category"]} for item in kit.OBJECTS],
        "parameters": [
            {"name": "position", "range": "each object within %.2f m of its slot's centre in x and y" % kit.JITTER},
            {"name": "turn", "range": "any turn about z, at the object's own rate"},
            {"name": "presence", "range": "each object on the plane or under it, by its own wave and threshold"},
            {"name": "sun", "range": "the sun turns about z with the frame"},
        ],
        "licence": "CC0-1.0",
        "description": "Kitchen objects (mugs, bowls, plates, bottles) on a plane, seen from above at an angle: the test kit "
                       "of the Vision controller. Built from Blender's own primitives by a script; frame N is sample N.",
    }


def batch_size(frames):
    return 64 if frames >= LARGE_RUN_FRAMES else 32


def copied(chunks, rate):
    if chunks <= 0 or rate <= 0:
        return 0
    return max(1, min(chunks, math.ceil(chunks * min(rate, 1.0) - 1e-9)))


def agreed_range(first, last, batch, rate):
    """The frames that two copies may hold: the sampled chunks are any of the run's, and its last may be short."""
    frames = last - first + 1
    chunks = (frames + batch - 1) // batch
    sizes = [min(batch, frames - i * batch) for i in range(chunks)]
    sampled = copied(chunks, rate)
    if sampled == 0:
        return 0, 0
    ordered = sorted(sizes)
    return sum(ordered[:sampled]), sum(ordered[-sampled:])


def exact_or_range(low, high):
    return low if low == high else {"min": low, "max": high}


def honest(script, first, last, rate, batch, preview=False):
    frames = last - first + 1
    chunks = (frames + batch - 1) // batch
    by_category, empty = kit.counts(first, last)
    low, high = agreed_range(first, last, batch, rate)
    names = {category["id"]: category["name"] for category in kit.CATEGORIES}
    return {
        "script": script,
        # A run leaves the resolution and the samples to the scene (320 x 240, 32): from Vision 1.0.1 on its documents say
        # the resolution its frames were rendered at and the samples the template's inventory says (a preview: as asked, 0).
        "options": {"firstFrame": first, "lastFrame": last, "resolutionX": kit.WIDTH, "resolutionY": kit.HEIGHT, "samples": 0 if preview else kit.SAMPLES,
                    "denoise": False, "samplingRate": rate, "batchSize": batch, "preview": preview},
        "images": frames,
        "shards": chunks,
        "by_status": {"ok": frames, "structural": 0, "disputed": 0, "no_result": 0},
        "by_assurance": {"agreed": exact_or_range(low, high), "resolved": 0, "one_copy": exact_or_range(frames - high, frames - low), "unbound": 0},
        "without_objects": empty,
        "categories": {names[cid]: {"instances": counts["instances"], "frames": counts["frames"]} for cid, counts in by_category.items()},
        "structural": 0,
        "integrity": {"lies": 0, "disputes": 0, "disputed": 0, "no_result": 0, "binding": "bound",
                      "sampling": "none" if rate == 0 else "as_asked", "compared": copied(chunks, rate)},
        "alarms": [],
    }


def expected():
    return {
        "schema": SCHEMA,
        "kit": kit.NAME,
        "runs": {
            "preview": honest("VisionPreview", 1, 32, 0.0, 8, preview=True),
            "64": honest("VisionDataset", 1, 64, 1.0, 32),
            "1k": honest("VisionDataset", 1, 1000, DEFAULT_RATE, batch_size(1000)),
            "10k": honest("VisionDataset", 1, 10000, DEFAULT_RATE, batch_size(10000)),
        },
    }


def text(value):
    return json.dumps(value, indent=2, ensure_ascii=False) + "\n"


def main():
    files = {"manifest.json": text(manifest()), "EXPECTED.json": text(expected())}
    if "--check" in sys.argv[1:]:
        differ = [name for name, content in files.items()
                  if not os.path.exists(os.path.join(HERE, name)) or open(os.path.join(HERE, name), encoding="utf-8", newline="").read() != content]
        print("the committed files are what kit.py gives" if not differ else "not what kit.py gives: %s (run make_expected.py)" % ", ".join(differ))
        return 1 if differ else 0
    for name, content in files.items():
        with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as handle:
            handle.write(content)
    print("wrote %s" % ", ".join(files))
    return 0


if __name__ == "__main__":
    sys.exit(main())
