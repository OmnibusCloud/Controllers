# OutWit.Controller.AI.Vision.Model

The data side of the Vision controller. Vision makes **labelled synthetic image datasets** (COCO:
boxes, instance masks, classes) from a Blender template whose randomisation is driven by the frame
number: sample *i* is frame *i*. Render renders and labels each chunk of frames on a node
(`Render.FrameBatch.Annotated`, Render ≥ 1.24.0); Vision runs on the host only, and checks, settles and
assembles what Render returns.

This package holds what an application shares with the host:

- the template's **manifest** (`vision-manifest/1`), read and checked with words;
- the **options** of a run (`vision.options@1`) and how they resolve, and the **preflight**
  (`vision.preflight@1`);
- `Annotations`: the reader of Render's `render-annotations/1` rows, the **label digest** bit for bit as
  Render computes it, COCO's compressed **RLE** decoded and held to each row's box and pixel count, the
  checker of the **images archive**, and the **tolerance comparison** of two copies of a frame;
- the **COCO writer** of a shard;
- the **ledger** a run's settlement writes, and the **documents** written from it, with their closed
  schemas under `docs/`.

It references `OutWit.Controller.Render.Model` (the result of `Render.FrameBatch.Annotated` and the words
of its rows and faults) and never ships a copy of it in a module: on a host it is Render's.

No type and no document names a machine, a user, a folder, a ticket or a time of a machine. Machines are
counts.

**1.0.3** changes no document, word or wire layout. It adds:

- two sizes the preflight refuses with the word `frames`: more than 140 million frames times labelled objects
  (`VisionOptionsRules.MAX_FRAME_OBJECTS`), which the host could not keep, and images and copies that may take more than
  the server lets one job store, for a caller that says how much (the `VisionPreflightRules.Evaluate` with a
  `storageRoom`, `VisionOptionsRules.StorageUpperBound`);
- in the cross-document validator, the four alarms it did not hold: `category_absent`, `category_rare`,
  `count_mismatch` and `blender_versions`;
- `VisionManifestData.CategoryMap`, the class of every `pass_index`: the writers look an object's class up where they
  searched the manifest for it.

**1.0.2** takes at most 100,000 frames a run (200,000 before): every frame of it fits the one message a server sends a
machine, whatever share of the run the machine gets. The limit is in `vision-capabilities/2` (`ceilings.frames`), whose schema
holds its value.

**1.0.1** (1.0.0 and 1.0.1 are on GitHub Packages only) writes three documents under their next names
([The documents' names](#the-documents-names)) and adds:

- the recheck round: the word `recheck` among the rounds (`VisionRunWords.RECHECK`, between `repair` and
  `dispute`), and a fan-out's `reason` (`VisionLedgerFanOutData.Reason`, `RECHECK_REASONS`): why the recheck
  round ran, null for the other rounds;
- a dispute's `frames_beyond_tolerance` (`VisionLedgerChunkData.FramesBeyondTolerance`,
  `VisionRowComparison.FramesBeyondTolerance`): of the frames whose digests differ, those beyond the
  tolerance rule;
- the resolution a run's frames were rendered at and the samples the scene sets, in the report's and the
  provenance's options and the provenance's Render options, where the options leave them to the scene
  (`VisionDocuments.ResolvedOptions`, `ResolvedRenderOptions`; the samples from the template's inventory,
  `VisionLedgerData.SceneSamples`);
- the cross-document validator (`VisionDocumentsValidator`, below).

## The manifest

A JSON blob uploaded with the template (`vision-manifest/1`): the dataset's name, its classes, and the
`pass_index` of every instance that may appear with its class. An instance is an object with its own
`pass_index`; 0 is the background. `VisionManifestReader` reads it, `VisionManifestWriter` writes it.

<!-- example: manifest -->
```json
{
  "schema": "vision-manifest/1",
  "name": "objects-on-plane",
  "categories": [
    {"id": 1, "name": "mug", "supercategory": "kitchen"},
    {"id": 2, "name": "bowl", "supercategory": "kitchen"}
  ],
  "instances": [
    {"pass_index": 1, "category_id": 1},
    {"pass_index": 2, "category_id": 1},
    {"pass_index": 3, "category_id": 2}
  ],
  "parameters": [
    {"name": "camera_jitter", "range": "±0.2 m"}
  ],
  "licence": "CC0-1.0",
  "description": "Mugs and bowls on a plane, a test rig of the Vision controller."
}
```

| Field | Rule |
|---|---|
| `schema` | `vision-manifest/1` |
| `name` | 1..64 characters |
| `categories` | 1..1,000; `id` unique, 1..65,535; `name` 1..64 characters, unique; `supercategory` optional, at most 64 |
| `instances` | every `pass_index` that may appear, 1..32,767, unique; `category_id` one of `categories` |
| `parameters`, `licence`, `description` | optional text the dataset carries to its COCO `info` and `licenses` and to the report, never interpreted; at most 4 KB each (the parameters' texts together) |

A manifest that breaks a rule is refused with the word of the first rule it breaks
(`VisionManifestWords`): `too_large` (over 1 MiB), `not_json`, `keys`, `schema`, `name`, `categories`,
`category_id`, `category_name`, `instances`, `pass_index`, `category_unknown`, `parameters`, `licence`,
`description`. Whether the template uses every entry, and labels nothing the manifest does not map, is the
preflight's question.

## The options

`VisionOptionsData`, published as the job document `vision.options@1`. A number left at 0 is "not set";
the frame range has no default; a new instance holds the default sampling rate. A member the options do
not have is refused.

<!-- example: options -->
```json
{
  "firstFrame": 1,
  "lastFrame": 64,
  "resolutionX": 16,
  "resolutionY": 12,
  "samples": 0,
  "denoise": false,
  "samplingRate": 0.05,
  "batchSize": 0,
  "preview": false
}
```

| Option | Default | Range |
|---|---|---|
| `firstFrame`, `lastFrame` | none | from frame 1, at most 100,000 frames |
| `resolutionX`, `resolutionY` | the scene's | set together; product at most 1,048,576 |
| `samples` | the scene's | 1..4,096 |
| `denoise` | `false` | Render sets the denoiser explicitly either way |
| `samplingRate` | 0.05 | 0.02..1: the share of chunks rendered twice, on two machines |
| `batchSize` | 64 from 6,400 frames, else 32 | 32..64; a chunk is a shard |
| `preview` | `false` | set by `Vision.Preview` only: the options are a preview's |

`VisionOptionsRules.Check` names each option out of range with its word (`frames`, `resolution`,
`samples`, `sampling_rate`, `batch_size`); `Resolve` gives the options as a run uses them. A **preview**
is told by its flag, `preview`, never by its shape: `VisionOptionsRules.Preview` (what `Vision.Preview`
does) makes the options of a preview of a run, the first 32 frames of the range in chunks of 8 with a
sampling rate of 0 (no copies), and sets the flag. `Check` holds a preview's options to that shape (1 to
32 frames, `batchSize` 8, `samplingRate` 0) and a dataset's to a dataset's, which never take the
preview's chunks of 8.
Everything else that reaches Render is pinned by Vision and Render, not offered: Cycles, on the node's
GPU when it has one and else on its CPU (Render 1.25.0; the labels agree across devices within the
tolerance for copies), a multilayer EXR of half floats with ZIP, the object index, every stamp off,
8-bit RGB PNG.

## The preflight

`VisionPreflightRules.Evaluate` is the preflight as one pure function of the template's inventory (what
`Render.ValidateBlend` reports), the manifest and the options. Its result, `VisionPreflightData`, is
published as the job document `vision.preflight@1`: the engine, the rendered view layers, the objects
counted by `pass_index` (never named), the drivers that are not simple expressions, the manifest against
the template, the options as resolved, the frames, the chunks (a chunk is a shard), the copies the
sampling asks for (chunks × rate, rounded up, one at least) and the upper bound of the images' bytes (a
bound, never an estimate: no render time is predicted). Two rendered objects that share a `pass_index`
are a warning (`index_shared`): the dataset labels them as one instance.

The scene's settings, which `Render.ValidateBlend` reports from Render 1.24.0 on, resolve what the options
leave to the scene: the resolution the scene renders (its resolution times its percentage, divided by 100
and rounded down, as Blender renders it) and its Cycles samples, each held to the options' ranges
(`resolution`, `samples`), and the bound of the bytes is taken at that resolution. Frames that leave the
scene's frame range are a warning (`frames_outside_scene`): a rig often breaks past the range it was
built for. An inventory without the scene's settings (a Render before 1.24.0) leaves the resolution and
the samples at 0, the scene's, unknown; the bound then takes every frame at the 1,048,576-pixel ceiling,
and no range is warned about.

<!-- example: preflight -->
```json
{
  "runnable": true,
  "refusals": [],
  "warnings": [
    {
      "code": "index_shared",
      "detail": "2 rendered objects carry pass_index 1: they are labelled as one instance"
    }
  ],
  "engine": "CYCLES",
  "viewLayers": ["ViewLayer"],
  "inventory": [
    {"passIndex": 1, "objects": 2, "hidden": 0},
    {"passIndex": 2, "objects": 1, "hidden": 0},
    {"passIndex": 3, "objects": 1, "hidden": 0}
  ],
  "scriptedDrivers": [],
  "manifestWord": "",
  "categories": 2,
  "instances": 3,
  "instancesUnused": [],
  "categoriesUnused": [],
  "indicesUnmapped": [],
  "options": {
    "firstFrame": 1,
    "lastFrame": 64,
    "resolutionX": 16,
    "resolutionY": 12,
    "samples": 0,
    "denoise": false,
    "samplingRate": 0.05,
    "batchSize": 32,
    "preview": false
  },
  "frames": 64,
  "chunks": 2,
  "copiesExpected": 1,
  "bytesUpperBound": 56364
}
```

| Refusal | When |
|---|---|
| `engine_not_cycles` | the scene's engine is not Cycles, or the inventory does not say (a Render before 1.24.0) |
| `view_layers` | the scene does not render exactly one view layer |
| `scripted_driver` | a driver is not a simple expression: without autoexec it fails silently on the node |
| `manifest_invalid` | the manifest is refused (its word in `manifestWord`) |
| `index_unmapped` | an object carries a non-zero `pass_index` the manifest does not list |
| `category_unused` | an instance no object carries, or a category no instance names |
| `frames`, `resolution`, `samples`, `sampling_rate`, `batch_size` | an option out of range; `resolution` and `samples` also when the options leave them to the scene and the scene's are; `frames` also when the run is too large: more than 140 million frames times labelled objects, or images and copies that may take more than the server lets one job store |

| Warning | When |
|---|---|
| `index_shared` | two or more rendered objects carry one `pass_index` |
| `frames_outside_scene` | the frames the run renders leave the scene's frame range |

**The preflight speaks in this closed list of words, and has none for what `Render.ValidateBlend` says in sentences**: a
missing texture, font or library, a simulation that is not baked (`IsValid` false, its `Issues`), depth of field, motion
blur, half-transparent materials or copies of one object (its `Warnings`). A caller reads them in the inventory itself,
the job's variable `inventory`. `VisionDataset` refuses a template whose `IsValid` is false (from Vision 1.0.3 on).

## Reading what Render returns

`Render.FrameBatch.Annotated` returns, per chunk, an images archive and a `render-annotations/1` blob, each
named by its id and its SHA-256, and the chunk's label digest (`RenderAnnotatedBatchData`). The rows are
the node's word. The code under `Annotations` is what a host, and an application that draws a preview's
boxes and masks, holds them to; it decodes no image and no EXR.

### The rows

`VisionAnnotationsReader` reads a blob (JSON lines, one a frame, each ended by a line feed, at most 1 MiB
a row and 64 MiB a blob) and takes only what Render writes:

<!-- example: row -->
```json
{"schema":"render-annotations/1","frame":1,"width":16,"height":12,"status":"ok","layer":"ViewLayer","image":"images/frame_000000001.png","image_sha256":"0cf457e24a479f02fd4d34540389f720f0807dcff92a7562108165b2637ea82f","index":{"integral":true,"values":[0,1,2,3],"background_pixels":144},"objects":[{"pass_index":1,"pixels":12,"box":[1,1,4,3],"rle":"=3900000S4"},{"pass_index":2,"pixels":12,"box":[11,1,3,4],"rle":"U448000g0"},{"pass_index":3,"pixels":24,"box":[3,7,6,4],"rle":"[148000000000]2"}],"label_digest":"46e566427b30ec9a7e52d8aab2b0752ac75d9ab4e81807e848a7ec07aeffd202"}
```

A row is refused with the word of the first rule it breaks (`VisionAnnotationsWords`): `row_too_large`,
`not_json`, `keys` (the keys in the format's order, once each), `schema`, `number`, `status` (one of
Render's row statuses), `index`, `objects` (by ascending distinct `pass_index`, at most 4,096; an `ok`
row's values exactly its background and its objects), `image`, `status_fields` (a row that is not `ok`
has no image, no objects, and an index its status reads), `rle`, `pixels`, `box`, `coverage` (masks that
overlap, or that do not cover the frame with the background), `digest`. `ReadChunk` also holds a chunk's
blob to its frames (`frames`: exactly the chunk's, once each, in frame order) and to the package digest
its result claims (`package_digest`).

### The label digest

`VisionLabelDigest` gives Render's digests bit for bit. A frame's digest is the SHA-256, lowercase hex, of
the canonical UTF-8 text of its labels:

```
{"frame":17,"width":4,"height":3,"index":{"integral":true,"values":[0,1,7],"background_pixels":7},"objects":[{"pass_index":1,"pixels":3,"box":[0,0,1,3],"rle":"039"},{"pass_index":7,"pixels":2,"box":[3,1,1,2],"rle":":2"}]}
```

the keys in that order, the objects by ascending `pass_index`, no whitespace, integers in decimal, each
text as Python's `json.dumps(labels, separators=(",", ":"))` writes it (the RLE's alphabet needs one
escape: a backslash is written as two). A chunk's digest is the SHA-256 of its frames' digests, each
followed by a line feed, in frame order. The status, the layer, the image and its digest, times and
versions are never in either. The tests hold the digest to every golden row of Render's fixtures, to the
example above (`ebc5f942…`) and to every row of the tolerance vectors, each digest computed by Python.

### The masks

`VisionRle` reads COCO's compressed RLE as pycocotools writes it (column-major runs, background first)
and takes only a string pycocotools' encoder could have written for a mask of the frame: every character
in its alphabet (ASCII 48..111), no run cut short, the runs summing to the frame, no empty run but the
first, and the string the one the encoder writes for those runs. A mask's pixel count and box come from
its runs (pycocotools' `area` and `toBbox`). `VisionRowCheck` holds every object's pixel count and box to
its own mask, and the masks to each other and to the background. The tests hold the decoder to Render's
corpus of 257 masks and index images with pycocotools' strings, counts and boxes.

### The images archive

`VisionImageArchiveChecker` holds a chunk's archive to what Render writes, from the end record, the central
directory, each local header and each PNG's chunk headers:

- a zip of **stored** entries named `images/frame_<frame, 9 digits>.png`, exactly the images of the
  chunk's `ok` rows, in frame order, each entry's bytes the SHA-256 its row names and the CRC-32 its
  headers name;
- every entry's time 1980-01-01 00:00; no extra field, no comment, no data descriptor, no attributes, no
  64-bit extension; the entries following each other from the first byte to the central directory; at
  most 256 MiB;
- every PNG well formed (IHDR first, the image data in one run, IEND last, every chunk's CRC), 8-bit RGB,
  not interlaced, of the task's size, with only the chunks Render keeps: IHDR, IDAT, IEND, sRGB, gAMA,
  cHRM, pHYs.

An archive that breaks a rule is refused with its word (`VisionArchiveWords`) and the entry it was found
in. The tests' archives are held, on the build server, to Render's own checker of the format.

### Two copies of a frame

Cycles' object index can differ between the platforms' Blender builds by a pixel or two on object
boundaries. `VisionRowComparison` compares two copies by the tolerance rule: they agree bit for bit when
their label digests are equal (`digest`); otherwise they still agree (`tolerance`) when both are `ok`, of
one size, with the same objects, at most max(4, boundary pixels / 1000) differing pixels, **each on an
object boundary in both copies** (a pixel is on a boundary when a 4-neighbour inside the frame has
another label), every pixel count within ±2 and every box coordinate within ±1; else they `differ`. Two
copies of a chunk agree when every frame does. The tests hold the comparison, measure by measure, to
Render's `annotations.compare_rows` on vectors Python wrote: the three platforms' renders of one frame,
changes within the rule, and pairs crafted to break each clause alone.

## A shard's COCO file

`VisionCocoWriter` writes standard COCO `instances` over a shard's own images: `info` with the
manifest's description, version `"1"`, the controller and the day the dataset was assembled, from the server;
one licence, the manifest's; an image a frame (its id the frame number, its file the archive's entry); an
annotation an object (its id frame × 65,536 + `pass_index`, its class from the manifest, `bbox` integer
`[x, y, w, h]` of the visible pixels, `area` the pixel count, `segmentation` the compressed RLE with
`size` `[h, w]`, `iscrowd` 0, and an extra `pass_index`); the manifest's categories. A row that is not the
dataset's, or a `pass_index` the manifest does not map, is refused before a byte is written. The build
server loads every COCO file the tests write in pycocotools and round-trips every mask.

<!-- example: coco -->
```json
{
  "info": {
    "description": "Mugs and bowls on a plane, a test rig of the Vision controller.",
    "url": "",
    "version": "1",
    "year": 2026,
    "contributor": "OutWit.Controller.AI.Vision 1.0.3",
    "date_created": "2026-12-11"
  },
  "licenses": [
    {"id": 1, "name": "CC0-1.0", "url": ""}
  ],
  "images": [
    {"id": 1, "file_name": "images/frame_000000001.png", "width": 16, "height": 12, "license": 1},
    {"id": 2, "file_name": "images/frame_000000002.png", "width": 16, "height": 12, "license": 1}
  ],
  "annotations": [
    {
      "id": 65537,
      "image_id": 1,
      "category_id": 1,
      "segmentation": {
        "size": [12, 16],
        "counts": "=3900000S4"
      },
      "area": 12,
      "bbox": [1, 1, 4, 3],
      "iscrowd": 0,
      "pass_index": 1
    },
    {
      "id": 65538,
      "image_id": 1,
      "category_id": 1,
      "segmentation": {
        "size": [12, 16],
        "counts": "U448000g0"
      },
      "area": 12,
      "bbox": [11, 1, 3, 4],
      "iscrowd": 0,
      "pass_index": 2
    },
    {
      "id": 65539,
      "image_id": 1,
      "category_id": 2,
      "segmentation": {
        "size": [12, 16],
        "counts": "[148000000000]2"
      },
      "area": 24,
      "bbox": [3, 7, 6, 4],
      "iscrowd": 0,
      "pass_index": 3
    },
    {
      "id": 131073,
      "image_id": 2,
      "category_id": 1,
      "segmentation": {
        "size": [12, 16],
        "counts": "i03900000g3"
      },
      "area": 12,
      "bbox": [2, 1, 4, 3],
      "iscrowd": 0,
      "pass_index": 1
    },
    {
      "id": 131074,
      "image_id": 2,
      "category_id": 1,
      "segmentation": {
        "size": [12, 16],
        "counts": "V448000f0"
      },
      "area": 12,
      "bbox": [11, 2, 3, 4],
      "iscrowd": 0,
      "pass_index": 2
    },
    {
      "id": 131075,
      "image_id": 2,
      "category_id": 2,
      "segmentation": {
        "size": [12, 16],
        "counts": "g148000000000Q2"
      },
      "area": 24,
      "bbox": [4, 7, 6, 4],
      "iscrowd": 0,
      "pass_index": 3
    }
  ],
  "categories": [
    {"id": 1, "name": "mug", "supercategory": "kitchen"},
    {"id": 2, "name": "bowl", "supercategory": "kitchen"}
  ]
}
```

## The ledger

`VisionLedgerData` is the settled run, the blob `Vision.Settle` writes and every document is written
from: the manifest and the options as resolved, the Render options the run sent, the frames' resolution,
every chunk as the settlement left it (every result that came back for it, taken, refused or a node's
fault; its assurance; how its copies agreed, by digest or within the tolerance; its dispute; its repair;
the settled digest; the answer the dataset takes, the first by the ascending SHA-256 of its archive among
those whose labels are the settled ones; its frames with their status, structural word, digest and
objects), every fan-out in numbers, the results refused and the nodes' faults by word, the binding, the
sampling, the versions and the inputs' digests. `VisionLedgerFrames` makes a settled chunk's frames from
its rows and the manifest: a row Render did not write as `ok` fails with its own word, an `ok` row with a
`pass_index` the manifest does not map fails with `index_unmapped`.

## The documents

`VisionDocuments` makes each document from a ledger and `VisionDocumentWriter` writes it: compact UTF-8
JSON, its members in one fixed order, a count by word naming every word of its list, a member that does
not apply written null. Every schema under `docs/` is closed and every list of words in it is an enum
held to this package's lists.

| Document | Schema | What |
|---|---|---|
| `dataset.json` | `vision-dataset/1` | the shards (per shard the node-made images archive and the host-made COCO file), the frames held by assurance and left out by status |
| `samples.jsonl` | `vision-samples/1` | one line a frame of the range, excluded frames too |
| `report.json` | `vision-report/1` | counts and distributions, the options, the sampling, the alarms |
| `integrity.json` | `vision-integrity/2` | copies, disputes, lies, refusals, faults, binding (Smt's `smt-integrity/1` with packages as chunks) |
| `provenance.json` | `vision-provenance/2` | versions, digests, the options and the Render options as resolved (the resolution the frames were rendered at and the samples the scene sets, where the options leave them to the scene) |
| (capabilities) | `vision-capabilities/2` | engines, ceilings, defaults, the tolerance rule, every word, the reader |
| `shard-NNNNN.json` | `vision-coco.schema.json` | a shard's COCO file |
| (manifest) | `vision-manifest/1` | what a template ships with |

### The documents' names

A document names its format in its `schema` field (a line of `samples.jsonl` is the format of the report it came
with). Under one name nothing is added, removed or renamed, and no word is added to a list: a document that changes
any of them is written under the next name, and a schema's descriptions alone may be made clearer under the same
one. A controller writes one name of each document, and the files under `docs/` are the schemas of those names; a
schema's `$id` is a name of its file, not an address, and stays. An application reads `schema` first and says plainly
when it meets a name it does not know.

| Document | Vision 1.0.0 | Vision 1.0.1 | What changed |
|---|---|---|---|
| `integrity.json` | `/1` | **`/2`** | a fan-out's `round` may be `recheck`, and every run lists that round; every fan-out has `reason`; every dispute has `frames_beyond_tolerance` |
| `provenance.json` | `/1` | **`/2`** | `schemas`, a closed list of the documents' names, has the names of this table; nothing else |
| (capabilities) | `/1` | **`/2`** | `rounds` has `recheck`; a new list, `recheck_reasons`; `schemas` has the names of this table |
| `dataset.json`, `samples.jsonl`, `report.json`, the manifest | `/1` | `/1` | nothing |

`VisionDocumentWords.SCHEMAS` are the names written, `PREVIOUS_SCHEMAS` the three that 1.0.0 wrote and 1.0.1 does
not. Nothing in this repository reads the three old ones: the validator and `vision-live check` say which document is
one and hold it to nothing else. Their schemas are in the packages of 1.0.0.

### What they say

A frame is in the dataset when its status is `ok`; its labels are `agreed` (two bound copies on two
machines, one digest or within the tolerance), `resolved` (a dispute's majority), `one_copy` (not sampled,
or sampled and left with one answer) or `unbound` (copies compared, but the platform did not bind them to
their chunk: never counted as two machines). A frame is left out as `structural` (a check failed: no lie,
honest copies fail it the same way), `disputed` (a dispute that stands) or `no_result`. Shard names are
positional (`shard-` and the chunk's index). The node-made archive of a shard is never repacked, so it
may hold the image of a frame the host excluded; the shard's COCO file lists its own images only.

The examples below are a clean run of 64 frames in two chunks of 32, the first sampled.

<!-- example: dataset -->
```json
{
  "schema": "vision-dataset/1",
  "name": "objects-on-plane",
  "frames": {"first": 1, "last": 64},
  "images": 64,
  "annotations": 159,
  "categories": 2,
  "shards": [
    {
      "name": "shard-00000",
      "first_frame": 1,
      "last_frame": 32,
      "images": 32,
      "images_file": "shard-00000.zip",
      "images_sha256": "bda82852f26a53d17f1f77ffadf5e831d8714a290973fe1dfc1575e7554a7c83",
      "images_bytes": 40032,
      "annotations_file": "shard-00000.json",
      "annotations_sha256": "6f278f4620688f526fdba3e14c469b972eea07d0c43108e225f46a4cd0a0dcc6"
    },
    {
      "name": "shard-00001",
      "first_frame": 33,
      "last_frame": 64,
      "images": 32,
      "images_file": "shard-00001.zip",
      "images_sha256": "bb100c91009d85a274af5b59af8bafebc6a606004320a5d9cdb76cb7e42bbc2e",
      "images_bytes": 41032,
      "annotations_file": "shard-00001.json",
      "annotations_sha256": "69ea595c8bd5d364229f44a0f5e8b3ea589c77015be04859c9b54257a675817d"
    }
  ],
  "excluded": {"structural": 0, "disputed": 0, "no_result": 0},
  "assurance": {"agreed": 32, "resolved": 0, "one_copy": 32, "unbound": 0}
}
```

<!-- example: samples -->
```json
{"frame":1,"status":"ok","structural":null,"shard":"shard-00000","objects":3,"assurance":"agreed","label_digest":"46e566427b30ec9a7e52d8aab2b0752ac75d9ab4e81807e848a7ec07aeffd202"}
{"frame":2,"status":"ok","structural":null,"shard":"shard-00000","objects":3,"assurance":"agreed","label_digest":"9c1864d16731e9a6ecd96967cd4b741cef8abb7cf326690f30c7a27a9250b0b5"}
{"frame":3,"status":"structural","structural":"index_not_integral","shard":null,"objects":null,"assurance":"agreed","label_digest":"66983257530a6221109a07b03363b06ceba7e9f9c27a387e7537acf122835f29"}
```

<!-- example: report -->
```json
{
  "schema": "vision-report/1",
  "name": "objects-on-plane",
  "frames": {
    "total": 64,
    "by_status": {"ok": 64, "structural": 0, "disputed": 0, "no_result": 0},
    "by_assurance": {"agreed": 32, "resolved": 0, "one_copy": 32, "unbound": 0},
    "without_objects": 4
  },
  "categories": [
    {
      "id": 1,
      "name": "mug",
      "instances": 108,
      "frames": 60,
      "pixels": 1296,
      "area": {"median": 12, "p5": 12, "p95": 12},
      "frames_dominant": 0,
      "frames_without": 4,
      "share_without": 0.0625
    },
    {
      "id": 2,
      "name": "bowl",
      "instances": 51,
      "frames": 51,
      "pixels": 1224,
      "area": {"median": 24, "p5": 24, "p95": 24},
      "frames_dominant": 0,
      "frames_without": 13,
      "share_without": 0.203125
    }
  ],
  "structural_by_word": {
    "size_mismatch": 0,
    "index_not_integral": 0,
    "index_out_of_range": 0,
    "index_unmapped": 0,
    "image_invalid": 0,
    "labels_too_large": 0
  },
  "shards": {
    "count": 2,
    "image_bytes": {"min": 40032, "median": 40032, "max": 41032}
  },
  "options": {
    "firstFrame": 1,
    "lastFrame": 64,
    "resolutionX": 16,
    "resolutionY": 12,
    "samples": 16,
    "denoise": false,
    "samplingRate": 0.05,
    "batchSize": 32,
    "preview": false
  },
  "sampling": {"rate": 0.05, "state": "as_asked"},
  "alarms": []
}
```

The alarms a person must look at: `lies`, `disputed` (a dispute stands), `not_bound` (a run that asked
for copies and whose binding is not `bound`), `sampling_short`, `structural_over_limit` (structural
failures above 0.5 % of the frames), `category_absent`, `category_rare` (in fewer than 1 % of the
dataset's frames), `blender_versions` (more than one among the results), `count_mismatch` (the report
does not count the frames of the range). Percentiles are by nearest rank.

The integrity document of a run whose sampled chunk went to a dispute: one of its first two copies
shifted an object on eight frames; three more machines settled it, and both of the liar's answers are
counted as lies. The disagreement sent the other chunk, which rested on one answer, once more to two
machines in the recheck round (`fan_outs`, `reason: "digests_differ"`), and its three answers agree.
A dispute lists `frames_that_differ` (every frame whose digests differ between two first answers, an
honest platform's one-pixel difference included) and `frames_beyond_tolerance` (those of them beyond
the tolerance rule: where the lie is).

<!-- example: integrity -->
```json
{
  "schema": "vision-integrity/2",
  "summary": {
    "chunks": 2,
    "copies_made": 8,
    "compared": 2,
    "agreements": 1,
    "agreements_within_tolerance": 0,
    "disagreements": 1,
    "one_copy": 0,
    "disputes": 1,
    "disputes_resolved": 1,
    "disputed": 0,
    "dispute_causes": {"digests_differ": 1, "surplus": 0},
    "dispute_outcomes": {"resolved": 1, "no_majority": 0, "too_few_copies": 0, "surplus_copies": 0},
    "lies": 2,
    "chunks_with_lies": 1,
    "structural_by_word": {
      "size_mismatch": 0,
      "index_not_integral": 0,
      "index_out_of_range": 0,
      "index_unmapped": 0,
      "image_invalid": 0,
      "labels_too_large": 0
    },
    "repairs": 0,
    "repairs_by_reason": {"no_answer": 0, "node_fault": 0, "refused": 0, "copies_short": 0},
    "no_result": 0,
    "rejected_results": 0,
    "rejected": {
      "unknown_ticket": 0,
      "duplicate": 0,
      "unreadable": 0,
      "content": 0,
      "surplus": 0,
      "other_package": 0
    },
    "node_faults": 0,
    "node_faults_by_code": {
      "download_failed": 0,
      "blender_failed": 0,
      "index_missing": 0,
      "exr_unreadable": 0,
      "archive_too_large": 0,
      "annotations_too_large": 0,
      "upload_failed": 0
    },
    "sampling_rate": 0.05,
    "sampling": "as_asked",
    "binding": "bound",
    "results_bound": 8,
    "results_unbound": 0
  },
  "fan_outs": [
    {
      "round": "main",
      "chunks": 2,
      "copies": 2,
      "selected": 1,
      "complete": 1,
      "unanswered": 0,
      "reason": null
    },
    {
      "round": "repair",
      "chunks": 0,
      "copies": 2,
      "selected": 0,
      "complete": 0,
      "unanswered": 0,
      "reason": null
    },
    {
      "round": "recheck",
      "chunks": 1,
      "copies": 2,
      "selected": 1,
      "complete": 1,
      "unanswered": 0,
      "reason": "digests_differ"
    },
    {
      "round": "dispute",
      "chunks": 1,
      "copies": 3,
      "selected": 1,
      "complete": 1,
      "unanswered": 0,
      "reason": null
    }
  ],
  "disputes": [
    {
      "chunk": 0,
      "first_frame": 1,
      "last_frame": 32,
      "cause": "digests_differ",
      "frames_that_differ": [1, 5, 9, 13, 17, 21, 25, 29],
      "frames_beyond_tolerance": [1, 5, 9, 13, 17, 21, 25, 29],
      "first_copies": 2,
      "copies": 3,
      "agreeing": 2,
      "outcome": "resolved"
    }
  ]
}
```

<!-- example: provenance -->
```json
{
  "schema": "vision-provenance/2",
  "versions": {
    "vision": "1.0.3",
    "vision_model": "1.0.3",
    "render": "1.24.0",
    "render_model": "1.9.0",
    "grid": "1.4.0"
  },
  "blender": {
    "versions": ["Blender 5.1.0"],
    "asset_release": "render-v1.15.3"
  },
  "readers": ["TinyEXR.NET 1.3.0"],
  "template_sha256": "096885fd99cbf72a3008f3bf0c906b3d98905f8d81fb5c9a39155ac20d7e6ac9",
  "manifest_sha256": "d158e26e2e02e86e4a5d8eea7a737400309794501e3c61eb9a8de1f60c341151",
  "frames": {"first": 1, "last": 64},
  "options": {
    "firstFrame": 1,
    "lastFrame": 64,
    "resolutionX": 16,
    "resolutionY": 12,
    "samples": 16,
    "denoise": false,
    "samplingRate": 0.05,
    "batchSize": 32,
    "preview": false
  },
  "render_options": {
    "engine": "Cycles",
    "format": "EXRMultiLayer",
    "colorDepth": "Sixteen",
    "resolutionX": 16,
    "resolutionY": 12,
    "samples": 16,
    "denoise": false,
    "batchSize": 32,
    "passObjectIndex": true
  },
  "schemas": ["vision-dataset/1", "vision-samples/1", "vision-report/1", "vision-integrity/2", "vision-provenance/2", "vision-capabilities/2"]
}
```

<!-- example: capabilities -->
```json
{
  "schema": "vision-capabilities/2",
  "controller_version": "1.0.3",
  "engines": ["cycles"],
  "reader": "TinyEXR.NET 1.3.0",
  "ceilings": {
    "frames": 100000,
    "pixels": 1048576,
    "samples": 4096,
    "batch_size": {"min": 32, "max": 64},
    "sampling_rate": {"min": 0.02, "max": 1},
    "categories": 1000,
    "pass_index": 32767,
    "objects_per_frame": 4096,
    "row_bytes": 1048576,
    "annotations_bytes": 67108864,
    "archive_bytes": 268435456,
    "manifest_bytes": 1048576
  },
  "defaults": {
    "samplingRate": 0.05,
    "batchSize": 32,
    "batchSizeLarge": 64,
    "largeFromFrames": 6400,
    "previewFrames": 32,
    "previewBatchSize": 8
  },
  "tolerance": {"min_pixels": 4, "boundary_pixels_per_pixel": 1000, "max_count_delta": 2, "max_box_delta": 1},
  "words": {
    "statuses": ["ok", "structural", "disputed", "no_result"],
    "structural": ["size_mismatch", "index_not_integral", "index_out_of_range", "index_unmapped", "image_invalid", "labels_too_large"],
    "assurances": ["agreed", "resolved", "one_copy", "unbound"],
    "samplings": ["none", "as_asked", "short"],
    "bindings": ["bound", "unbound", "mixed", "none"],
    "dispute_causes": ["digests_differ", "surplus"],
    "dispute_outcomes": ["resolved", "no_majority", "too_few_copies", "surplus_copies"],
    "rejected": ["unknown_ticket", "duplicate", "unreadable", "content", "surplus", "other_package"],
    "repair_reasons": ["no_answer", "node_fault", "refused", "copies_short"],
    "rounds": ["main", "repair", "recheck", "dispute"],
    "recheck_reasons": ["digests_differ", "surplus"],
    "alarms": ["lies", "disputed", "not_bound", "sampling_short", "structural_over_limit", "category_absent", "category_rare", "blender_versions", "count_mismatch"],
    "preflight_refusals": ["engine_not_cycles", "view_layers", "scripted_driver", "manifest_invalid", "index_unmapped", "category_unused", "frames", "resolution", "samples", "sampling_rate", "batch_size"],
    "preflight_warnings": ["index_shared", "frames_outside_scene"],
    "manifest": ["too_large", "not_json", "keys", "schema", "name", "categories", "category_id", "category_name", "instances", "pass_index", "category_unknown", "parameters", "licence", "description"],
    "annotations_blob": ["blob_too_large", "line_feed", "frames", "package_digest"],
    "annotations_row": ["row_too_large", "not_json", "keys", "schema", "number", "status", "index", "objects", "image", "status_fields", "rle", "pixels", "box", "coverage", "digest"],
    "archive": ["archive_too_large", "not_a_zip", "central_entry", "local_entry", "layout", "entry_name", "entries", "entry_crc", "image_digest", "png_signature", "png_structure", "png_chunk", "png_format", "png_size"],
    "comparison": ["digest", "tolerance", "differ"],
    "row_statuses": ["ok", "size_mismatch", "index_not_integral", "index_out_of_range", "image_invalid", "labels_too_large"],
    "node_faults": ["download_failed", "blender_failed", "index_missing", "exr_unreadable", "archive_too_large", "annotations_too_large", "upload_failed"]
  },
  "schemas": ["vision-dataset/1", "vision-samples/1", "vision-report/1", "vision-integrity/2", "vision-provenance/2", "vision-capabilities/2"]
}
```

The golden documents of six fixture runs (clean, a dispute resolved, a dispute with no majority, refusals
and a node's fault, structural failures, a Grid that does not bind) are held byte for byte by the tests,
and every golden document is searched for anything of a machine.

### The validator

`VisionDocumentsValidator.Check` holds the five documents of a run to what a JSON Schema cannot say: that they
agree with each other, as the writers write them from one ledger. A document of another name than this package
writes is said to be one (`schema`), and nothing else is held. `samples.jsonl` is every frame of the range
once, each `ok` in a shard or left out with its word; the report, `dataset.json`, the integrity document and the
provenance count what it lists; the shards are positional, in the frames' order, within 256 MiB, and hold the
frames that name them; the alarms follow from the counts; the disputes are the ones the counts name, a dispute's
frames beyond the tolerance are frames that differ, and the recheck round says why it ran; the provenance names
the range and the options, and the template's and the manifest's SHA-256 when the caller knows them. A member
that is missing or of another kind breaks the rule that reads it, never with an exception. Each violation
(`VisionViolationData`) names its rule by one of the fixed words of `VisionDocumentsValidator.RULES`. What needs
the files of a run's folder (each shard's COCO file and archive) is the caller's: `vision-live check` adds it.

### The job documents

The options and the preflight are published into the platform's job document vocabulary:
`vision.options@1`, `vision.preflight@1`, and `vision.refusal@1` and `vision.inventoryEntry@1`, which the
preflight is made of. A build writes the vocabulary's schema and its Python and C++ bindings into
`Documents/` (`vision.schema.json`, `vision_documents.py`, `vision_documents.hpp`), packed under
`documents/`; on the build server the build holds the committed files to the types instead and fails on
a file that is not what they give.

### The wire types

Every wire type is a `ModelBase` (comparison by value through `Is`, a deep `Clone`) and a MemoryPack type
whose members carry explicit orders. A test holds every wire type to a committed baseline, member by
member (order, name, type, default), with the member count of its first layout frozen. 1.0.1 appends three
members, each starting at its type's default (a reference one declared nullable):
`VisionLedgerFanOutData.Reason` (order 6), `VisionLedgerChunkData.FramesBeyondTolerance` (order 17) and
`VisionLedgerData.SceneSamples` (order 16). The ledger is written and read by
the host within one job, so no reader of the 1.0.0 layout is handed it.
