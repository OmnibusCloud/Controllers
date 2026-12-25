# vision-live

The live client of the Vision controller: a small console that drives the controller's bundled scripts on a real
server through the public SDK (`OutWit.Cloud.SDK`), the way a lab's application does, fetches everything a run
makes by blob, and holds it to everything it can be held to without the server. A developer tool: it is never
packed or published. The folder also holds the template kit `objects-on-plane` (`kit/`) and the project that
renders it for real on the build server (`KitTests/`).

| Verb | Script | What it does |
|---|---|---|
| `preflight` | `VisionPreflight` | uploads a template and a manifest; prints whether a run would start, every refusal and warning with its word, what `Render.ValidateBlend` says of the template (what keeps it from rendering as it is, and its warnings), the template's objects by `pass_index`, the options as resolved and the plan; with `--out`, saves `preflight.json` |
| `preview` | `VisionPreview` | uploads a kit, runs the preview (the first 32 frames, no copies), follows its progress, fetches its products, holds them |
| `dataset` | `VisionDataset` | the same for a run of a frame range with its options |
| `fetch` | (either) | the products of a preview or a dataset submitted earlier, by its job's id |
| `check` | none | a folder `preview`, `dataset` or `fetch` wrote: each document to its schema, the documents to each other, the COCO files and the archives, with a Python the COCO files in pycocotools, and with a kit's `EXPECTED.json` its expectations |
| `leaks` | none | a folder's documents, COCO files and archives, held to the rule that nothing of a machine is named, with the names of a file |

## Build

```
dotnet build -c Release
bin/Release/net10.0/vision-live --help
```

The schemas of the controller's documents (`../OutWit.Controller.AI.Vision.Model/docs/vision-*.schema.json`) are
copied beside the tool, into `docs/`, by the build, and the Python step into `python/coco_check.py`.

## Environment

| Variable | |
|---|---|
| `WITAI_VISION_LIVE_SERVER` | the server's URL |
| `WITAI_VISION_LIVE_IDENTITY` | the identity server's URL |
| `WITAI_VERIFY_LIVE_KEY` | a `wit_sk_` application key: the variable the other live tools read too |

None has a default; the tool names the ones that are not set. The key goes to the SDK and nowhere else: it is never
printed or written, and it goes only to an `https://` address, or to `http://` on this machine for a local test.

## What no line, document or archive may hold

No machine's or user's name, no node's id, no path of a machine and no time of a machine. The names come from the file
`--names` names (the fleet's machine names, user names and node ids, one a line; `#` starts a comment), never from the
tool, and this machine's own name is always looked for; each is found as a whole word in any case. A node's id is a
GUID, and no document holds one. A path is an absolute path of any platform's shape. A time is a time of day, or a
date anywhere but a COCO file's `info.date_created` (the day the dataset was assembled, from the server). A mask's RLE is text
of its own alphabet, held by the format to the mask, and is not looked at.

- In a document: every string and member name, `samples.jsonl` line by line.
- In an archive: its comment; each entry's name, time (Render writes every entry at the same fixed time), extra fields,
  attributes and comment, in the central directory and in its local header; each PNG's chunks (Render keeps IHDR,
  IDAT, IEND, sRGB, gAMA, cHRM and pHYs only, none of which can carry a text: a text, a time, an Exif or a named
  profile is a finding), and the bytes of any chunk Render does not keep.
- In a line the tool was to print: the line is not printed, and a loud line says what kind of thing it held.

A finding is printed with its file and place, never the value. Any of them makes the run alarming (exit 3).

## preview, dataset, fetch

```
vision-live preview <template.blend> <manifest.json> [--first N] [--last N] [--resolution WxH] [--samples N] [--denoise] [fetch options]
vision-live dataset <template.blend> <manifest.json> --first N --last N [--resolution WxH] [--samples N] [--denoise] [--rate R] [--batch N] [fetch options]
vision-live fetch   <job id> [fetch options]
```

| Option | Document name | |
|---|---|---|
| `--first N`, `--last N` | `firstFrame`, `lastFrame` | a preview takes the first 32 frames from `--first` (1 when absent) |
| `--resolution WxH` | `resolutionX`, `resolutionY` | absent: the scene's |
| `--samples N` | `samples` | absent: the scene's |
| `--denoise` | `denoise` | a flag |
| `--rate R` | `samplingRate` | 0.02..1, absent 0.05 |
| `--batch N` | `batchSize` | 32..64, absent 64 from 6,400 frames, else 32 |
| `--out <folder>` | | where the products go (`vision-preview-`, `vision-dataset-` and the time, or `vision-fetch-` and the head of the job's id, when absent); a folder that holds another run's documents is refused |
| `--images all\|sample\|none` | | which archives are downloaded (absent: all) |
| `--sample N` | | how many shards' images are checked whole (absent: 16, the first, the last and shards evenly between) |
| `--python <python>` | | a Python with pycocotools: the COCO files are loaded in it |
| `--names <file>` | | the names no line, document or archive may hold |

Options out of the controller's ranges, a manifest its reader refuses, and a folder that cannot take the products
are refused before anything is sent. The template and the manifest are uploaded as blobs, the script is submitted
(its job's id is printed), the job's progress is printed while it runs, and once it has ended everything it made is
fetched by blob before anything else is done:

- the dataset's collection: `dataset.json` first, then every shard's COCO file and, as `--images` asks, its images
  archive, each saved under the name `dataset.json` gives it (a name that is not a plain file name is refused);
- `samples.jsonl`, `report.json`, `integrity.json`, `provenance.json`;
- `run.json`: the tool's own record of the script, the job, the options, the inputs' names, sizes and SHA-256, and
  what was fetched.

The SDK downloads each blob to its file in chunks, resumed after a break; nothing a run makes is taken as a job's
value, and nothing is held in memory but a document being read. Then the folder is held as `check` holds it.

What a run downloads, for the kit `objects-on-plane` (320 x 240, 32 samples), as measured on the build server's
render of its first 64 frames (the same within a few bytes on Linux, Windows and macOS): a PNG is 28 to 57 KB, 44 KB
on the median, and an archive about 44 KB a frame; a COCO file about 1.1 KB a frame; `samples.jsonl` about 180 bytes
a frame; the other documents a few KB.

| Run | Archives (`--images all`) | COCO files | Documents | In all |
|---|---|---|---|---|
| 1,000 frames | 42 MiB | 1.1 MiB | 0.2 MiB | about 43 MiB |
| 10,000 frames | 421 MiB | 10.8 MiB | 1.8 MiB | about 433 MiB |

With `--images sample` a 10,000-frame run fetches 16 shards' archives (43 MiB) and every COCO file and document, about
56 MiB; with `--images none`, about 13 MiB.

When the tool cannot finish its part after the submit (Ctrl+C, a status unread for ten minutes, a download that
failed), the job goes on on the server, and the tool says so with the line that fetches it:
`vision-live fetch <job id> --out <folder>`.

## check

```
vision-live check <folder> [--expected EXPECTED.json --run <name>] [--manifest <manifest.json>] [--template <template.blend>] [--python <python>] [--sample N] [--names <file>]
```

1. Each of the five documents and every shard's COCO file is held to its schema as the model package publishes it
   (`samples.jsonl` row by row). The tool reads the names Vision 1.0.1 writes (`vision-integrity/2`,
   `vision-provenance/2`, the others `/1`): a `/1` integrity document or provenance is said to be one of Vision 1.0.0's,
   the folder does not hold (exit 1), and neither is held to anything but the rule that nothing of a machine is named.
   Check such a run with the `vision-live` of its version.
2. The documents are held to each other, as the controller's writers keep them from one ledger, by the model's
   `VisionDocumentsValidator` (the shared rules, each with its word) and then by what needs the folder: `samples.jsonl` is
   one line a frame of the range, each `ok` in a shard or left out with its word; the report, `dataset.json`, the
   integrity document and the provenance count what it lists (frames by status and by assurance, frames without
   objects, structural failures by word, images and frames left out, the shards, the disputes and their outcomes,
   the frames of the disputes that stand, each dispute's frames beyond the tolerance among its frames that differ,
   the recheck round's reason); the shards are positional, follow the frames, hold the frames that name
   them and are within 256 MiB; every COCO file is the one `dataset.json` names by SHA-256; the alarms follow from
   the counts; the provenance names the range, the options, and, given `--template`, `--manifest` or the folder's
   `run.json`, the inputs' SHA-256; the report's classes are the COCO files' sums (instances, frames, pixels, area
   percentiles, frames dominated, frames without).
3. Every COCO file, with the model's own RLE decoder: its images are exactly its shard's frames `ok`, named by their
   archive entries, of the run's resolution; every annotation's id is frame x 65,536 + `pass_index`, its mask
   decodes, its area and box are its mask's, it is no crowd; every image has as many annotations as its sample has
   objects; the classes are the same in every file and, given `--manifest`, the manifest's, each instance of the
   class its `pass_index` maps to.
4. Every archive in the folder: its size and SHA-256 are the ones `dataset.json` names; its headers (stored entries
   named by frame in frame order, at Render's fixed time, no extra field or comment; every PNG's signature and IHDR:
   8-bit RGB, not interlaced, of the run's resolution) hold, and it holds every image its COCO file lists. The
   archives of a sample of shards (`--sample`) are checked whole by the model's archive checker: every entry's
   CRC-32, every PNG's chunks, the layout from the first byte to the central directory. A shard's archive may hold
   more images than its COCO file: the frames the host left out keep their image.
5. With `--python`, every COCO file is loaded in pycocotools (`python/coco_check.py`): every mask decoded, its area
   and box the mask's, its RLE the one pycocotools writes for it, no two masks of an image overlapping.
6. Nothing of a machine, as above.
7. With `--expected` and `--run`, the run of the kit's `EXPECTED.json` (`vision-live-expected/1`) is compared, and
   every difference is printed with its place.

The summary: the frames by status and assurance, the classes, the shards, the copies, disputes, lies, repairs,
refusals and faults, the binding and the sampling, the versions, the alarms; then what the run shows of the
controller's acceptance: every frame `ok` or listed with its word, every shard within 256 MiB, the COCO files in
pycocotools, nothing of a machine in a document or an archive, and lies caught and settled by disputes.

`EXPECTED.json`: runs by name; every member may be left out, and is then not compared; a member the form does not
know is refused. A number is exact or `{"min": a, "max": b}`.

| Member | What must hold |
|---|---|
| `script` | the script of the folder's `run.json` |
| `options` | members of the report's options, each exactly |
| `images`, `shards` | `dataset.json`'s images, the shards |
| `by_status`, `by_assurance` | the report's frames by word |
| `without_objects`, `structural` | the report's frames without objects, its structural failures in all |
| `categories` | by class name, its `instances` and `frames` |
| `integrity` | members of the integrity document's summary: a number, or a word (`binding`, `sampling`) |
| `alarms` | the report's alarms, exactly |
| `alarms_include`, `alarms_exclude` | alarms that must, or must not, be raised |
| `frames_that_differ` | `{"modulus": m, "remainder": r}`: every frame a dispute lists beyond the tolerance (`frames_beyond_tolerance`) is r modulo m, and a dispute lists one; an honest platform's one-pixel difference is not held to it |

Exit 4 on any difference; else 1 when the documents, the COCO files or the archives do not hold; else 3 when
something names a machine, or the run raises an alarm the kit does not state; else 0.

## leaks

```
vision-live leaks <folder> --names <file>
```

The rule above, alone, on a folder: the documents, every COCO file and every archive in it. Exit 3 on any finding.

## Exit codes

| Code | |
|---|---|
| 0 | done, and everything held |
| 1 | the work was done and did not hold: a job did not complete; a document did not come, does not hold to its schema or to the others; a COCO file or an archive does not hold; a preflight says a run would not start |
| 2 | the command line, an input, the folder or the environment is wrong; nothing was sent |
| 3 | a run completed and its products hold, and it reports something alarming, or a document, an archive or a line names a machine, a node, a path or a time |
| 4 | the folder differs from the kit (`check --expected`) |
| 5 | stopped by Ctrl+C; the tool said what it stopped and, for a job, that it goes on on the server and how to fetch it |
| 6 | the tool could not finish: the connection, the server or this machine failed; what is left on the server is said |

## Tests

```
dotnet test Tests/OutWit.Controller.AI.Vision.Live.Tests.csproj
```

They need no server: the command line and the environment; the rule of what no line, document or archive may hold,
and the guard of every printed line; the check of a folder on the golden runs the Vision controller's tests hold
byte for byte, on archives written as Render writes them, and on copies broken one rule at a time; the expectations
of a kit, and the kit's own files; and the verbs driven through a server in memory. The workflow "AI Vision" runs
them on Windows, Linux and macOS, with the Python step on the golden runs; the workflow "Render Blender check"
renders the kit with the real Render and holds its products with this tool.
