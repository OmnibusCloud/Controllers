# OutWit.Controller.AI.Vision

Labelled synthetic image datasets (COCO: boxes, instance masks, classes) from a Blender template
whose randomisation is driven by the frame number: sample *i* is frame *i*. **Render** renders and
labels: on a node, `Render.FrameBatch.Annotated` (Render 1.24.0 and later) renders a chunk of frames
in Cycles, reads each frame's object index from its own multilayer EXR, and returns a PNG archive and
an annotations blob; the EXR never leaves the node. **Vision runs on the host only**: the preflight,
the Render options, the repair, recheck and dispute rounds, the settlement of copies, the assembly of
the dataset into shards, and the run's documents. No document names a machine.

The data side (the manifest, the options, the preflight, the ledger, the documents and their closed
schemas, the COCO writer, and the code that reads what Render returns) is the model package,
[`OutWit.Controller.AI.Vision.Model`](../OutWit.Controller.AI.Vision.Model/README.md). The scripts are
the package [`OutWit.Controller.AI.Vision.Scripts`](../OutWit.Controller.AI.Vision.Scripts/README.md).

**Status: 1.0.2, off by default.** The manifest says `"installByDefault": false`: Vision runs on the host, so no
node needs it, and a node that declined Render could not load it. 1.0.0 and 1.0.1 are on GitHub Packages only.

1.0.2: a run has at most 100,000 frames (200,000 before). A server sends a machine its whole share of a fan-out in one
message and refuses a message above 16 MiB, which about 150,000 frames fill: on a fleet with one machine much faster than
the rest, a longer run could end with that refusal. Render a longer dataset as several runs over ranges of frames.

1.0.1:

- **A caught liar leaves no unchecked chunk.** When the first answers send a chunk to a dispute, every chunk that
  rests on one machine's answer goes out once more, to two machines, in the recheck round (`Vision.Rechecks`), and a
  disagreement goes to the dispute round as any other. Before, the dataset of a run with lies took the liar's
  unsampled chunks as they came.
- **`frames_beyond_tolerance`** beside `frames_that_differ` in each dispute: the frames a lie is in, without the
  honest one-pixel differences of two platforms.
- **The resolution and the samples a run used** are in its documents when the options leave them to the scene: the
  report's and the provenance's options and the provenance's `render_options` say the frames' width and height (as the
  settled rows have them) and the samples the scene sets (as the template's inventory says them), no longer 0.
  `VisionDataset` asks `Render.ValidateBlend` for the inventory first: one node call a run.
- **Three documents have their next names:** `vision-integrity/2`, `vision-provenance/2` and
  `vision-capabilities/2` (1.0.0 wrote `/1`). The integrity document has the recheck round, a fan-out's `reason` and a
  dispute's `frames_beyond_tolerance`; the capabilities have the round's words; the provenance and the capabilities
  list the documents' names. `vision-dataset/1`, `vision-samples/1`, `vision-report/1` and `vision-manifest/1` did not
  change. The table is in the
  [model's README](../OutWit.Controller.AI.Vision.Model/README.md#the-documents-names).
- A script of `Vision.Scripts` 1.0.0 still runs: `Vision.Disputes` and `Vision.Settle` take its calls without the
  recheck round, as a run in which that round sent nothing.

## What a host needs

| Module | Version | Why |
|---|---|---|
| Variables | 1.0.0 | blobs, numbers, texts of the scripts |
| Render | 1.24.0 | `Render.BuildBlendFromRefs`, `Render.SplitBatched`, `Render.ValidateBlend`, and on the nodes `Render.FrameBatch.Annotated`; its `Render.Model` is the one Vision's model reads |
| Grid | 1.4.0 | `Grid.ForEach` and `Grid.Replicas`; 1.4.0 is the first that tells a return collection which chunk each answer was returned for |

The module declares Variables and Render as plugin dependencies; Grid, host-only, is in its manifest.

## The activities

| Activity | In | Out | What |
|---|---|---|---|
| `Vision.Preflight` | the inventory (`String`, as `Render.ValidateBlend` returns it), the manifest (`Blob`), the options | `VisionPreflight` (`vision.preflight@1`) | the template rules, the manifest's and the options' ranges, each refusal with its word; the scene's resolution and samples where the options leave them to it, and a warning when the frames leave the scene's range (from Render 1.24.0's inventory); the frames, chunks, copies and the bound of the images' bytes |
| `Vision.Preview` | the options | `VisionOptions` | a preview's options: the first 32 frames in chunks of 8, with a sampling rate of 0, and the flag `preview` set; every later activity tells a preview by that flag, never by its shape |
| `Vision.RenderOptions` | the manifest, the options | `RenderOptions` | Cycles, a multilayer EXR of half floats with the object index pass, the resolution, samples, denoiser and chunk size; a refused manifest or option fails the run here, before anything is sent |
| `Vision.FirstFrame`, `Vision.LastFrame` | the options | `Int` | the frames `Render.SplitBatched` takes |
| `Vision.SamplingRate` | the options | `Double` | the share of chunks rendered twice, as `Grid.Replicas` takes it |
| `Vision.Repairs` | the chunks, the main fan-out's answers, the rate | `RenderTaskBatchCollection` | the chunks that go out once more, to two machines |
| `Vision.Rechecks` | the chunks, the main fan-out's answers, the repair round's chunks and answers | `RenderTaskBatchCollection` | when those answers send a chunk to a dispute, the chunks that rest on one answer, to go out once more to two machines; otherwise none |
| `Vision.Disputes` | the chunks, the main fan-out's answers, the repair round's and the recheck round's chunks and answers | `RenderTaskBatchCollection` | the chunks that go to three more machines |
| `Vision.Settle` | the template, the manifest, the options, the four fan-outs' chunks and answers, the rate, the template's inventory | `Blob` (the ledger) | every answer read and held, refused or taken, every chunk settled, its archive chosen; the samples the scene sets, where the options leave them to it |
| `Vision.Assemble` | the ledger | `BlobCollection` | `dataset.json` first, then for every shard its images archive (by id: the node's, never repacked) and its COCO file |
| `Vision.Samples`, `Vision.Report`, `Vision.Integrity`, `Vision.Provenance` | the ledger | `Blob` | `samples.jsonl`, `report.json`, `integrity.json`, `provenance.json` |
| `Vision.Forget` | a `VisionAnswerCollection` | the same, emptied | the fan-outs' answers, once the documents are written |
| `Vision.Capabilities` | nothing | `Blob` | `vision-capabilities/2` |

The scripts name Vision's own return collection, `VisionAnswerCollection`, for every
`Grid.ForEach`. Its items are Render's results (`RenderAnnotatedBatchData`); the collection is
Vision's, so that Grid tells Vision which chunk each answer was returned for (its `OnGridAnswer`).
The host remembers the pair for the result object, never in the collection, and nothing of it
travels.

Every documented word of a document, its schema and an example of it are in the model's README.

## The scripts

| Script | Job signature |
|---|---|
| `VisionDataset.wit` | `VisionDataset(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` |
| `VisionPreview.wit` | `VisionPreview(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` |
| `VisionPreflight.wit` | `VisionPreflight(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` |

`VisionDataset` first asks `Render.ValidateBlend`, on one machine, for the template's inventory: the samples
the scene sets, which the documents state where the options leave them to the scene. Then it makes the plan
once and sends it once: every chunk to one machine, a sampled share
(`Grid.Replicas(2, rate)`) to two. The repair round (two machines), the recheck round (two) and the
dispute round (three) are the only second sends, each sent once, and send nothing in a run without
faults or disagreements. `VisionPreview` is the same script on the options `Vision.Preview` makes,
without the recheck round: no copies, and its documents say `sampling: none`. `VisionPreflight` asks
`Render.ValidateBlend`, on one machine, for the template's inventory.

## What the host refuses

An answer is refused, never compared, with Smt's words:

| Word | When |
|---|---|
| `unknown_ticket` | it names no chunk the fan-out sent (its scene, its first task's index and its frames are what it names) |
| `other_package` | the platform returned it for the task of another chunk, or told it for two |
| `duplicate` | its blobs are another answer's (in any round) |
| `unreadable` | a blob is not there, or its bytes are not the SHA-256 the answer names |
| `content` | its rows are not exactly the chunk's frames, a row does not hold (masks disjoint, coverage, boxes and counts held to the masks, the digest), the package digest it claims is not its rows', a row is not of the resolution the task asked for, the archive breaks what Render writes, or its words are not Render's (a fault word, a Blender or reader version) |
| `surplus` | the dispute round gave a chunk more than its three answers: every one of them |

A refused answer fails that answer, not the run: its chunk goes out once more as a chunk without an
answer. A node's fault (one of Render's words, with no blob) is no answer either, never a lie.

`Vision.Repairs`, `Vision.Rechecks`, `Vision.Disputes` and `Vision.Settle` each read the fan-outs they
are given (an activity keeps no state): every annotations blob whole, and every archive in one pass, the checker
reading it while the file's SHA-256 is computed from the same bytes. Each logs what it read: the
archives, their bytes and the bytes read from them, and the reads of annotations blobs and their
bytes.

## The settlement

Copies are compared per chunk, since copies are per chunk.

- **Agreement.** Two answers agree when their package label digests are equal, or when every frame
  of one is within the tolerance of the other's: the same objects, at most max(4, boundary pixels /
  1,000) differing pixels, each on an object boundary in both copies, every pixel count within ±2 and
  every box coordinate within ±1. An answer within the tolerance is never a lie.
- **First answers.** The main fan-out's, with the repair round's and the recheck round's when those
  answered. When every two of them agree, the chunk settles: `one_copy` for a single answer; `agreed` when two of them came
  back bound within one fan-out (Grid keeps the copies of an item on different machines within a call,
  not across two calls); otherwise `unbound` when one of them came back unbound (the platform did not
  tell, as a Grid before 1.4.0 does not), and `one_copy` when every one of them is bound but no two in
  one fan-out (one from the main fan-out, one from the repair round: they may be one machine's).
- **Repair.** A chunk without an answer, and a sampled chunk that came back with fewer than two,
  goes out once more, to two machines. A chunk is known to be sampled when two results came back for
  it, or when the rate asks for every chunk.
- **Recheck.** When the first answers of the main fan-out and the repair round send a chunk to a
  dispute (a lie the dispute round will count, or a surplus), every chunk whose first answers agree but
  would settle as `one_copy` goes out once more, to two machines, before the dispute round. Grid keeps
  the two copies of one item apart within a call, so at least one of them is not the machine of the
  answer the chunk had; no machine is named, avoided or told apart. The new answers join the chunk's
  first answers: when every two agree, the chunk is `agreed`; when two disagree, the chunk goes to the
  dispute round with the others. The round is sent once: a chunk it leaves short stays as its answers
  leave it. So once a run catches a lie, none of its chunks rests on one machine's answer, and the
  liar's unsampled chunks do not enter the dataset unchecked. The cost falls on runs with a dispute
  only. **It also runs on a dispute that ends without a lie** (`no_majority`, or a `surplus` whose
  copies agree): a lie is counted only once a dispute settles, so a round that waited for the count
  would come after the dispute round and need a second dispute round for its own disagreements.
  Run before the one dispute round, it keeps one round of each kind and is sure to have run in every
  run that counts a lie. The integrity document counts the round in `fan_outs` (`round: "recheck"`) and says why it ran
  (`reason`: `digests_differ`, or `surplus` when no copies disagreed).
- **Dispute.** When two first answers disagree (`digests_differ`), or a fan-out gave a chunk more
  answers than it asked for (`surplus`), the chunk goes to three more machines, and their answers are
  compared pairwise. If two or three of them agree with each other, those form the majority. If no
  two agree, or the agreement is not transitive (A agrees with B and B with C, but A not with C), the
  outcome is `no_majority`; fewer than two answers are `too_few_copies`; a majority that rests on
  unbound answers which may be one machine's second answers is `surplus_copies`. A dispute that stands
  leaves every frame of the chunk `disputed`, excluded, and nobody is counted as lying.
- **The chosen answer** is, among the answers that agree with every member of the majority (with
  every first answer when there was no dispute), the first by the ascending SHA-256 of its archive.
  Its digest is the settled digest, and the dataset takes its archive and its rows: nothing of a
  machine decides it.
- **A lie** is a taken answer that does not agree with the chosen one. Lies are counted, not taken as
  proof of malice.
- **A dispute's frames.** The integrity document lists, for each dispute, `frames_that_differ` (every
  frame whose digests differ between two first answers, honest platform differences included) and
  `frames_beyond_tolerance` (those of them whose rows disagree beyond the tolerance rule: where the lie
  is). A frame where a macOS copy and a Windows copy differ by one boundary pixel is in the first list
  only.
- **Frames.** A settled frame Render did not write as `ok` keeps its word; an `ok` frame with an
  object whose `pass_index` the manifest does not map is `index_unmapped`. Both are excluded and
  counted, never lies: honest copies fail them the same way. A shard's archive is never repacked, so
  it still holds the image of a frame the host excluded; the shard's COCO file lists its own frames in
  the dataset only.

## The sampling rate, and what it catches

The share of chunks rendered twice is a parameter of the task: `samplingRate` in the options
(`vision.options@1`), 5 % by default, 0 for a preview. `Grid.Replicas(2, rate)` samples ⌈chunks × rate⌉
chunks at random, over the whole plan, and no node can tell whether its chunk is one of them.

A liar is noticed when one of its answers meets an honest copy of the same chunk. Take a liar that lies
on every chunk it is given, among three machines, and a sampled chunk whose two copies go to two of the
three machines, each of the three pairs equally likely and the chunks independent. The liar holds one of the two copies
of a sampled chunk with probability 2/3 (two of the three pairs), so it escapes that chunk with
probability 1/3, and escapes k sampled chunks with probability (1/3)^k. A 1k run in chunks of 32 has
⌈1,000 / 32⌉ = 32 chunks and samples ⌈32 × 0.05⌉ = 2 of them, so the liar goes unnoticed with
probability (1/3)² = **1/9, about 11 %**.

| Run | Chunks | Sampled (k) | Unnoticed: (1/3)^k |
|---|---|---|---|
| 1k frames, chunks of 32, rate 0.05 | 32 | 2 | 1/9 ≈ 0.11 |
| 1k frames, chunks of 64, rate 0.05 | 16 | 1 | 1/3 ≈ 0.33 |
| 1k frames, chunks of 32, rate 0.25 | 32 | 8 | 1/6,561 ≈ 0.00015 |
| 10k frames, chunks of 64, rate 0.05 | 157 | 8 | 1/6,561 ≈ 0.00015 |

On a real fleet Grid weighs its machines by their measured rates, so the chance q that the liar holds a
copy of a sampled chunk is not 2/3; the probability is (1 − q)^k. A liar noticed once is a liar whose
other answers are rechecked: the recheck round renders every chunk left on one copy again.

## When a run is alarming

The report lists, as words, what a person must look at:

| Alarm | When |
|---|---|
| `lies` | an answer was a lie |
| `disputed` | a dispute stands |
| `not_bound` | a run that asked for copies, whose binding is not `bound` (a Grid before 1.4.0 binds nothing) |
| `sampling_short` | a run that asked for copies, with fewer sampled chunks known than asked for, or a sampled chunk left with one answer |
| `structural_over_limit` | structural failures above 0.5 % of the frames |
| `category_absent`, `category_rare` | a class of the manifest never in the dataset, or in fewer than 1 % of its frames |
| `blender_versions` | more than one Blender version among the answers |
| `count_mismatch` | the report does not count the frames of the range |

## What is not claimed

- That an unsampled chunk was rendered honestly: it carries the structural checks only (`one_copy`).
  Once a run catches a lie, no chunk stays on one copy unless the recheck round came back short for it.
- That the images are identical between machines: they differ by platform, and their bytes may show
  which platform made them. No document links a shard to a machine, but the images cannot be made
  platform-blind. A wrong image with correct labels is not caught.
- That two machines belong to different owners: Grid keeps one chunk's copies apart, nothing more.
- That a mask is a coverage mask: a pixel's label is the object the first Cycles sample hit, with no
  antialiasing; edges are aliased.
- That a lie of a pixel or two on an object boundary is caught: it is within the tolerance the
  platforms' own builds need, and is no lie.
- That the rig does what its author meant: the manifest and the template are the author's.
- That labels rendered on a GPU equal those rendered on a CPU bit for bit: Render takes the node's GPU
  when it has one (1.25.0; 1.24 forced the CPU). Against CPU renders, the labels of an NVIDIA and of an
  Apple GPU differed by a pixel or two in about one frame of eight, within the tolerance for copies; an
  AMD GPU has not been measured.

## Tests

The tests hold the settlement's rules on answers alone, and run the scripts through the engine with
in-process nodes: the real Vision, Render, Grid and Variables modules on the host, and nodes whose
`Render.FrameBatch.Annotated` is a stand-in that writes its blobs from fixture rows and PNGs, so that
no Blender is needed. Honest nodes, three platforms whose copies agree within the tolerance and settle
a dispute among them, a liar, the test fleet's empty-labels drill (one machine of three answers rows
without an object, a quarter of the chunks sampled: once the copies catch it, every frame of the
dataset is `agreed` or `resolved` and none is the liar's), refused answers, a surplus, a Grid that binds nothing, a node's fault
and a lost answer, and a frame the manifest does not map each end green; every document is written by
the real activities and held to its schema and to naming nothing of a machine, and every job's
variables to what a server keeps.
