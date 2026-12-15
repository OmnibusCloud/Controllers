# objects-on-plane: the expected result

The first template kit of the Vision controller. What a run must show follows from the kit's numbers alone
(`kit.py`), with no render: every object's place, turn and presence is a simple expression of the frame, the
slots are far enough apart and the camera high enough that no object covers another or leaves the frame, so
**the labels of frame N are exactly the objects `kit.present(N)` names**. `make_kit.py` holds the built scene to
that on every frame of its range before it saves the file (with Blender's own evaluation and its own camera
projection); the Render Blender check holds every rendered row of frames 1..64 to it. `EXPECTED.json` is the
machine-readable twin of this page, which `vision-live check --expected EXPECTED.json --run <name>` holds a
run's documents to; `make_expected.py` writes it and the manifest from `kit.py`, and the build server holds the
committed files to what it writes.

## The kit

| File | What |
|---|---|
| `kit.py` | every number of the scene: the objects, their slots, waves and thresholds, the camera, the render settings |
| `make_kit.py` | builds `objects-on-plane.blend` inside the Blender the Render controller pins, on a build server; never committed |
| `manifest.json` | `vision-manifest/1`: 4 classes, 10 instances (`pass_index` 1..10), licence CC0-1.0 |
| `EXPECTED.json` | the runs below, as `vision-live` reads them |
| `make_expected.py` | writes `manifest.json` and `EXPECTED.json`; `--check` holds the committed files to it |
| `check_kit.py`, `compare_kit.py` | the Render Blender check's holding of one runner's render, and of the operating systems against each other |
| `LICENSE.txt` | CC0-1.0: the kit has no asset of anyone else's |

The template: Cycles, one view layer, frames 1..10,000, 320 x 240, 32 samples, the denoiser off, the scene's
`seed` 7. Ten kitchen objects made of Blender's primitives (3 mugs, 3 bowls, 2 plates, 2 bottles), each on its own
slot of a 4 x 3 grid on a 40 m plane (`pass_index` 0), a camera 9 m up looking down at 26.6 degrees with a 30 mm
lens, and a sun that turns with the frame. Each object stands within 0.30 m of its slot's centre, turns at its own
rate, and is on the plane or 6 m under it by its own wave and threshold; 41 drivers in all, every one a simple
expression of `frame` and `seed`.

## The preflight

`VisionPreflight` of the 10k run's options: runnable; no refusal and no warning (the frames lie in the scene's
range; no `pass_index` is shared); engine `CYCLES`, one view layer, no scripted driver; the objects by
`pass_index` 1..10, one each, none hidden; nothing unused or unmapped; the scene's resolution 320 x 240 and 32
samples; 10,000 frames in 157 chunks of 64, 8 of them copied; the images at most 230,640 bytes a frame and their
archives' overhead.

## The runs

Every run leaves the resolution and the samples to the scene: from Vision 1.0.1 on its report and provenance say the
resolution its frames were rendered at (320 x 240, as its COCO files' images are) and the samples the template's
inventory says the scene sets (32); a preview, which does not read the inventory, says the samples as asked (0). These
are the expectations of a run of Vision 1.0.1 or later: `vision-live` says of a run of 1.0.0 that its integrity document
and its provenance are `/1`. Every honest run: every frame `ok` (`structural`, `disputed` and `no_result` 0), no structural failure, no lie,
no dispute, no result missing, binding `bound`, and **no alarm**. The counts are exact, the copied frames a range
(which chunks are sampled is Grid's choice, and a run's last chunk may be short).

| Run | Script, frames | Options | Images | Shards | Frames copied (`agreed`) | `one_copy` | Compared | Sampling |
|---|---|---|---|---|---|---|---|---|
| `preview` | `VisionPreview`, 1..32 (of 1..64) | batch 8, no copies | 32 | 4 | 0 | 32 | 0 | `none` |
| `64` | `VisionDataset`, 1..64 | batch 32, rate 1 | 64 | 2 | 64 | 0 | 2 | `as_asked` |
| `1k` | `VisionDataset`, 1..1,000 | batch 32, rate 0.05 | 1,000 | 32 | 40..64 | 936..960 | 2 | `as_asked` |
| `10k` | `VisionDataset`, 1..10,000 | batch 64, rate 0.05 | 10,000 | 157 | 464..512 | 9,488..9,536 | 8 | `as_asked` |

The classes, instances in frames, and the frames without any object:

| Run | mug | bowl | plate | bottle | Without objects |
|---|---|---|---|---|---|
| `preview` | 55 in 30 | 48 in 30 | 33 in 18 | 31 in 24 | 0 |
| `64` | 99 in 57 | 99 in 57 | 69 in 42 | 61 in 47 | 0 |
| `1k` | 1,597 in 906 | 1,499 in 876 | 1,128 in 807 | 963 in 738 | 2 |
| `10k` | 15,974 in 8,988 | 15,001 in 8,769 | 11,310 in 8,154 | 9,667 in 7,392 | 16 |

Every class is in far more than 1 % of the frames: no `category_rare`.

## Across machines

Cycles' object index can differ between the platforms' Blender builds by a pixel or two on an object's boundary.
Copies of a chunk rendered on two operating systems agree by equal label digests or within the tolerance (the same
objects; at most max(4, boundary pixels / 1,000) pixels differ, each on a boundary in both copies; counts within 2,
boxes within 1): `agreements_within_tolerance` may count them, and none of them is a disagreement. The presence of an
object never depends on a pixel, so the counts above hold on every platform.

Measured on the build server (the Render Blender check, the pinned Blender, the CPU): the first 64 frames' label digests
are equal on Linux, Windows and macOS, all 64 of them, and so is their digest as one chunk,
`17ec803a73a96da72b953ecca82e38aa238f2e9772869b9d437b899091389d2a`.
