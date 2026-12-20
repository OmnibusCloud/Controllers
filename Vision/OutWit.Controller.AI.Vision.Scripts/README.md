# OutWit.Controller.AI.Vision.Scripts

Content-only NuGet package that ships the bundled `.wit` job scripts of the
`OutWit.Controller.AI.Vision` controller. There is no managed assembly in this package: the script
texts and a consumer-side MSBuild `.targets` file that stages them into `$(OutputPath)@Scripts/`,
the layout the runtime reads at start-up. The scripts run on the controller's activities and on
Render's, so a project that takes this package references the controller's package
`OutWit.Controller.AI.Vision` too (its targets stage the module into
`$(OutputPath)@Controllers/vision.module/`), and a host has Render 1.24.0 or later and Grid 1.4.0 or
later.

**Status: 1.0.2, for the controller from 1.0.3 on.** 1.0.0 and 1.0.1 are on GitHub Packages only. 1.0.2 gives the
template's inventory and the scene to `Vision.RenderOptions` in `VisionDataset`, so that a run whose template is refused
ends before anything is rendered; the other two do not change. 1.0.1 adds the
recheck round to `VisionDataset` (`Vision.Rechecks`, a controller 1.0.1 activity), which also asks
`Render.ValidateBlend` for the template's inventory first, so that the documents state the samples the scene sets;
`VisionPreview` and `VisionPreflight` do not change.

## Contents

| Script | Job signature | Gives |
|---|---|---|
| `VisionDataset.wit` | `VisionDataset(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` | `dataset`: a blob collection; `samples`, `report`, `integrity`, `provenance`: a blob each; and the run's `ledger` |
| `VisionPreview.wit` | `VisionPreview(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` | the same, for the run's first 32 frames, without copies |
| `VisionPreflight.wit` | `VisionPreflight(RenderSceneRef:scene, Blob:manifest, VisionOptions:opts)` | `result`: a `VisionPreflight` |

## What VisionDataset does

1. **Plan.** `Render.BuildBlendFromRefs` makes the template's packed scene; `Render.ValidateBlend`, on
   one machine, gives its inventory (the template's rules, and the samples the scene sets, which
   `Vision.Settle` writes into the documents where the options leave them to the scene);
   `Vision.RenderOptions` holds the manifest, the options, the template and the server's room, ends the
   job when one of them is refused, and makes the Render options (Cycles, a multilayer EXR with the
   object index pass); `Render.SplitBatched` cuts the frames into chunks. A chunk is a shard.
2. **Render, sampled.** `Vision.SamplingRate` gives the share of chunks rendered twice;
   `Grid.Replicas(2, rate)` and `Grid.ForEach` send every chunk once, a share of them twice, to
   different machines, and `Render.FrameBatch.Annotated` renders and labels each one on a node. The
   answers come back in a `VisionAnswerCollection`, which Grid tells which chunk each answer was
   returned for.
3. **Repair.** `Vision.Repairs` sends once more, to two machines, the chunks without an answer the
   host takes and the sampled ones that came back with fewer than two.
4. **Recheck.** When the answers so far send a chunk to a dispute (a lie the dispute round counts),
   `Vision.Rechecks` sends once more, to two machines, every chunk that rests on one machine's answer,
   so that a caught liar leaves no unchecked chunk. Otherwise it sends nothing.
5. **Dispute.** `Vision.Disputes` sends to three more machines the chunks whose copies disagree, those
   of the recheck round included.
6. **Settle.** `Vision.Settle` reads every answer, refuses what does not hold, settles every chunk by
   its copies and writes the ledger.
7. **Documents.** `Vision.Assemble` gives the dataset (`dataset.json`, then for every shard its
   images archive and its COCO file); `Vision.Samples`, `Vision.Report`, `Vision.Integrity` and
   `Vision.Provenance` write the other documents.
8. **Forget.** `Vision.Forget` empties what the fan-outs returned, once the documents are written.

The work is split once and sent once; the repair round, the recheck round and the dispute round are
the only second sends, each sent once, and send nothing in a run without faults or disagreements.
**VisionPreview** is the same script, without the recheck round, on the options `Vision.Preview` makes
of the run's: its first 32 frames in chunks of 8, with a
sampling rate of 0, flagged as a preview's (`preview`), which every later activity goes by. **VisionPreflight** asks `Render.ValidateBlend` (on one machine) for the
template's inventory and holds it, the manifest and the options to the rules of `Vision.Preflight`.
What the documents say is the controller's README and its model's.

## Compatibility

The package's reference to the controller, its compatibility marker, waits as a comment in the
project file until the controller's first publication: a reference to a package no feed has breaks
every restore. It will be `OutWit.Controller.AI.Vision` `[1.0.3, 2.0.0)`: `VisionDataset` gives
`Vision.RenderOptions` the template, which the controller takes from 1.0.3 on.
