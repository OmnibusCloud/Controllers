# OutWit.Controller.Render

Distributed rendering controller for OmnibusCloud. Current scope is a frame-based `.blend` rendering flow using Blender CLI across multiple compute nodes, with first-release engine-family support for `Cycles`, `Eevee` / `Eevee Next`, and `Grease Pencil`.

**Status: 1.25.3 (Render.Model 1.9.0), not on nuget.org yet.** 1.25.3 only adds a warning: `Render.ValidateBlend` names the custom properties that are set by a driver and read by another driver of the same object ([below](#drivers-that-read-what-a-driver-sets)).

1.25.2 makes a failing node cost less, and says what labels do not follow; no name, wire layout or benchmark changed:

- **A Blender that has stopped working is ended** ([below](#a-blender-that-has-stopped-working)), in every render of the controller, and its frames go to the next device. It held its node, and the job, for as long as nobody cancelled.
- **Cycles' own report of a failed GPU counts**, also when Blender ends with 0: the attempt is a failed one, for every Cycles render. Its frames could be black, or hold no object where there are some. And a GPU that fails three renders in a row is left alone for 30 minutes, then tried again, so that a node does not pay for a failed attempt with every chunk.
- **Whatever goes wrong in a chunk of `Render.FrameBatch.Annotated` ends that chunk as a fault**, its kind in the node's log: a full disk, a file another program holds, a transfer that ran out of time. Such an exception failed the machine's whole share. A cancel still ends the activity, and a node without Blender still fails, so that its share goes to others.
- **A PNG that is cut short is the fault `blender_failed`**, like an EXR that is, and no longer the row status `image_invalid`: the chunk is rendered again.
- **`Render.FrameBatch.Annotated` pins three more settings of the scene**: no sample subset (with an offset, the sample that writes the object index never runs, and every frame was empty), no time limit, and the task's samples over a view layer's own.
- **`Render.ValidateBlend` warns of what object index labels do not follow** ([below](#what-labels-do-not-follow)), and lists a labelled object that renders only as a copy.

1.25.1 is 1.25.0 but for `Render.Collect`, `Render.Split`, `Render.SplitBatched`, `Render.SplitTiles` and `Render.SplitTilesBatched`, which fail when the variable they return into does not take the value, as the other activities do; they said nothing, and the script went on with a collection that was empty or held what it had before. A call that is assigned to nothing fails as well. (An engine before 2.0.1 reports a refused value as taken, so with it only the second changes.) 1.25.0 renders `Render.FrameBatch.Annotated` on the node's GPU when it has one (1.24 forced the CPU), with the device selection and the fallback of the other Cycles batches, and gives the activity a benchmark of its own ([below](#the-device-and-the-benchmark)). It also passes over the paravirtual GPU macOS gives a virtual machine, for every Cycles render: Cycles lists it as a Metal device, and a render on it does not end. 1.24.1 is 1.24.0 with the device probe fixed: the probe `Render.RuntimeDiagnostics` and the preflights read a node's render backends with now binds the scene its script configures. Before, it ended with `NameError: name 'scene' is not defined` on every node, and their diagnostics named no backend.

The upstream neutral DCC scene import/build boundary now lives in the separate host-only `OutWit.Controller.Render.Dcc` controller so this controller can remain focused on prepared `.blend` validation, preflight, rendering, collection, and encoding.

## Benchmark assets

Canonical benchmark assets for node-side render benchmarks live under `@Prerequisites/benchmark/render/` so the exact same `.blend` files can be versioned and packaged for every machine.

Maintainer regeneration scripts live under `Controllers/Render/OutWit.Controller.Render/benchmarks/`:

- `create_benchmark_still.py`
- `create_benchmark_video.py`

Those scripts are only for regenerating the canonical committed assets. Runtime and client benchmark execution must use the bundled canonical benchmark files, not locally generated ad-hoc files.

## Features

### Activities

| Activity | Side | Description |
|----------|------|-------------|
| `Render.Split` | Host | Generates `RenderTaskCollection` for a frame range. |
| `Render.SplitTiles` | Host | Generates tile-oriented `RenderTaskCollection` for a still frame. |
| `Render.Frame` | Node | Renders one `RenderTask`. Downloads `.blend` from blob storage, materializes any scene attachments next to a working copy, runs Blender CLI, uploads result. |
| `Render.FrameBatch.Annotated` | Node | Renders a chunk of frames in Cycles in one Blender process, on the node's GPU when it has one (≥ 1.25.0; 1.24 forced the CPU), and labels it from the object index of its own multilayer EXR: returns the archive of the beauty PNGs and the `render-annotations/1` rows (each object's box, pixel count and COCO RLE mask) as two blobs, with the chunk's label digest. The EXR never leaves the node (see [Render.FrameBatch.Annotated](#renderframebatchannotated-labels-from-the-object-index)). ≥ 1.24.0 |
| `Render.Collect` | Host | Sorts `RenderResultCollection` and returns ordered frame blobs. For `EXRMultiLayer` it first reads the first bytes of the first result and refuses it when it is not a multipart OpenEXR (see [Multilayer EXR and the object index pass](#multilayer-exr-and-the-object-index-pass)). |
| `Render.CollectStill` | Host | Validates a single still-frame result and returns one final image blob for the public still script surface. Holds an `EXRMultiLayer` result to its first bytes as `Render.Collect` does. |
| `Render.CollectTiles` | Host | Validates complete rectangular tile coverage and tile dimensions, then stitches tile render results into one final still image using ffmpeg. |
| `Render.BuildBlend` | Host | Bootstrap typed-scene activity that uploads an inline prepared `.blend` payload and returns its blob id. |
| `Render.BuildBlendFromRefs` | Host | Bootstrap typed-scene activity that validates and returns an existing `.blend` blob reference. |
| `Render.EncodeVideo` | Host | Encodes an ordered frame blob sequence into an MP4 video using ffmpeg. |
| `Render.BlenderVersion` | Node | Returns the Blender version string available in the packaged runtime. |
| `Render.PreflightStillTiled` | Node | Validates whether the current packaged runtime can execute a tiled still request and returns blocking issues without starting a render. |
| `Render.RuntimeDiagnostics` | Node | Returns packaged Blender/ffmpeg/ffprobe availability, versions, and tiled-stitch capability diagnostics for the current runtime. |
| `Render.ValidateBlend` | Node | Validates a prepared `.blend` blob and returns serialized `RenderValidateBlendData` diagnostics JSON: blocking issues, warnings, and the scene's inventory (see [What Render.ValidateBlend reports](#what-rendervalidateblend-reports)). |
| `Render.BakeSimulation` | Node | Delegated simulation bake: runs the unbaked simulation (fluid gas/liquid, point-cache sims — cloth/particles/soft body/dynamic paint/rigid body — and Geometry-Nodes simulation zones) on one capable node via `Grid.Delegate`, and returns a self-contained baked `.blend` blob the standard distributed pipeline then renders. Reports live per-frame bake progress into the job (≥ 1.23.21), and fails fast with an actionable message when the rigid body world uses a disk point cache (those files cannot travel; switch the world cache to memory). |

### Variable Types

| Type | Description |
|------|-------------|
| `RenderOptions` | Render parameters: format (PNG/EXR/JPEG/TIFF/WEBP, and `EXRMultiLayer` ≥ 1.24.0), engine family (`Cycles`, `Eevee` / `Eevee Next`, `Grease Pencil`), samples, resolution, denoise, colour mode/depth, film transparency, `PassObjectIndex` (≥ 1.24.0, Cycles' object index pass) |
| `TileOptions` | Tile-specific parameters for tiled still workflows: `OverlapPx` plus stitch mode (`CenterPriorityCrop` or `AlphaBlend`) |
| `VideoOptions` | Video encoding parameters for the first production path: MP4/H.264 frame rate + CRF |
| `RenderScene` | Bootstrap typed-scene payload that currently carries an inline prepared `.blend` file |
| `RenderSceneRef` | Bootstrap blob-backed typed-scene reference that currently points at an existing `.blend` blob |
| `RenderTask` | Self-contained render task: scene blob ID, frame, tile region, task index, options |
| `RenderTaskCollection` | Collection of render tasks |
| `RenderResult` | Result of one rendered frame: index + blob ID of the rendered image |
| `RenderResultCollection` | Collection of render results |
| `RenderAnnotatedBatch` | Result of one `Render.FrameBatch.Annotated` (≥ 1.24.0): the two blobs by id and SHA-256, the label digest, or a fault word |
| `RenderAnnotatedBatchCollection` | Collection of `RenderAnnotatedBatch`: the return of a `Grid.ForEach`; tells which chunk each result answers (`OnGridAnswer`, Grid ≥ 1.4.0) |
| `RenderPreflightFrames` | Preflight result for still/frame-range requests: runtime target, renderability flag, and blocking issues |
| `RenderPreflightStillTiled` | Preflight result for tiled still requests: runtime target, requested blend mode, renderability flag, and blocking issues |
| `RenderPreflightVideo` | Preflight result for video requests: runtime target, renderability flag, and blocking issues |
| `RenderPreflight` | Unified preflight result containing runtime diagnostics plus still, frames, tiled-still, and video readiness summaries |
| `RenderRuntimeDiagnostics` | Packaged runtime diagnostics: runtime target, Blender/ffmpeg/ffprobe availability + versions, and tiled stitch mode support |

### Public Script API

Bundled scripts are the primary public API surface of the render controller. The final v1 contract is:

#### Output conventions

| Render mode | Final output contract |
|------------|-----------------------|
| Still | `Blob` |
| Frame sequence | `BlobCollection` |
| Tiled still | `Blob` |
| Video | `Blob` |

#### Blob-backed prepared-scene render scripts

| Script | Inputs | Output |
|--------|--------|--------|
| `RenderStill` | `RenderSceneRef:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderStillCycles` | `RenderSceneRef:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderStillEevee` | `RenderSceneRef:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderStillGreasePencil` | `RenderSceneRef:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderFrames` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderFramesCycles` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderFramesEevee` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderFramesGreasePencil` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderStillTiled` | `RenderSceneRef:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderStillTiledCycles` | `RenderSceneRef:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderStillTiledEevee` | `RenderSceneRef:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderStillTiledGreasePencil` | `RenderSceneRef:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderVideo` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |
| `RenderVideoCycles` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |
| `RenderVideoEevee` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |
| `RenderVideoGreasePencil` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |

#### Typed-scene render scripts

| Script | Inputs | Output |
|--------|--------|--------|
| `RenderSceneStill` | `RenderScene:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderDccSceneFrames` | `DccScene:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderDccSceneStill` | `DccScene:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderDccSceneStillTiled` | `DccScene:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderDccSceneVideo` | `DccScene:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |
| `RenderDccSceneExportBlend` | `DccScene:scene` | `Blob:result` (the built self-contained `.blend`, all images packed) |
| `RenderDccSceneStillPacked` / `FramesPacked` / `StillTiledPacked` / `VideoPacked` / `ExportBlendPacked` | as above, but the scene arrives as `ByteCollection:packedScene` — gzip-packed MemoryPack (compresses 6–10×; expanded host-side by `Render.UnzipDccScene`, capped at 1 GB). **The DCC initiators (3ds Max plugin) submit through these.** | as the unpacked variant |
| `RenderSceneStillLarge` | `RenderSceneRef:scene`, `Int:frame`, `RenderOptions:options` | `Blob:result` |
| `RenderSceneFrames` | `RenderScene:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderSceneFramesLarge` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `BlobCollection:result` |
| `RenderSceneStillTiled` | `RenderScene:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderSceneStillTiledLarge` | `RenderSceneRef:scene`, `Int:frame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `Blob:result` |
| `RenderSceneVideo` | `RenderScene:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |
| `RenderSceneVideoLarge` | `RenderSceneRef:scene`, `Int:startFrame`, `Int:endFrame`, `RenderOptions:options`, `VideoOptions:video` | `Blob:result` |

#### Delegated-bake render scripts

`BakeAndRender{Still,Frames,Video,StillTiled}{Cycles,Eevee,GreasePencil}` (12 scripts, Render ≥ 1.23.8): for a `.blend` whose simulation is **not yet baked**, the job first runs `Render.BakeSimulation` on one capable node (delegated via `Grid.Delegate`), then feeds the returned self-contained baked scene into the standard distributed `Split`/`Frame`/`Collect` pipeline. Inputs mirror the corresponding `Render*` script plus `RenderBakeOptions:bakeOptions` (bake frame range). Prebaked simulations skip this family entirely: point-cache/embedded bakes travel inside the `.blend`; disk-based fluid caches travel as per-frame `Frame`-tagged attachments that `Render.Split*` slices so each node downloads only the cache frames it renders. Proven live for gas + liquid fluid, cloth/particles/soft body/dynamic paint/rigid body, and Geometry-Nodes simulation zones.

Implementation notes (Render ≥ 1.23.16): the fluid bake computes its cache with `cache_type='REPLAY'` **stepping the timeline frame-by-frame** — the modal `bpy.ops.fluid.bake_all()` silently no-ops in headless Blender (it flips the baked flag but writes zero cache files). Because a REPLAY cache leaves `has_cache_baked_data` false, `Render.ValidateBlend` treats a fluid domain as baked when its cache directory holds **data files through the configured end frame** (single scrubbed frames and config files don't count). Never assign `use_disk_cache` on the scene-level rigid body world point cache from a script — the RNA setter segfaults Blender; the bake instead detects a disk-cached world up front and fails loudly.

#### Diagnostics and preflight scripts

| Script | Inputs | Output |
|--------|--------|--------|
| `RenderBlenderVersion` | none | `String:result` |
| `RenderValidateBlend` | `RenderSceneRef:scene` | `String:result` (`RenderValidateBlendData` JSON) |
| `RenderRuntimeDiagnostics` | none | `RenderRuntimeDiagnostics:result` |
| `RenderPreflightStill` | `Int:frame`, `RenderOptions:options` | `RenderPreflightFrames:result` |
| `RenderPreflightFrames` | `Int:startFrame`, `Int:endFrame`, `RenderOptions:options` | `RenderPreflightFrames:result` |
| `RenderPreflightStillTiled` | `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions` | `RenderPreflightStillTiled:result` |
| `RenderPreflightVideo` | `RenderOptions:options`, `VideoOptions:video` | `RenderPreflightVideo:result` |
| `RenderPreflight` | `Int:frame`, `Int:startFrame`, `Int:endFrame`, `Int:tilesX`, `Int:tilesY`, `RenderOptions:options`, `TileOptions:tileOptions`, `VideoOptions:video` | `RenderPreflight:result` |

### Scripts

**RenderFrames** — Distributes animation frames across nodes from a blob-backed prepared scene reference:
```
Job:RenderFrames(RenderSceneRef:scene, Int:startFrame, Int:endFrame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:result = Render.Collect(rendered, options);
}
```

**RenderStill** — Renders one frame from a blob-backed prepared scene reference and returns one final still image blob:
```
Job:RenderStill(RenderSceneRef:scene, Int:frame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, frame, frame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectStill(rendered, options);
}
```

**RenderSceneStillTiled** — Bootstrap typed-scene tiled still flow with inline prepared `.blend` bytes:
```
Job:RenderSceneStillTiled(RenderScene:scene, Int:frame, Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions)
{
    Blob:blend = Render.BuildBlend(scene);
    RenderTaskCollection:tasks = Render.SplitTiles(blend, frame, tilesX, tilesY, options, tileOptions);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectTiles(rendered, options, tileOptions);
}
```

**RenderDccSceneStillTiled** — Bootstrap tiled still flow directly from typed neutral `DccSceneData`:
```
Job:RenderDccSceneStillTiled(DccScene:scene, Int:frame, Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions)
{
    Blob:blend = Render.BuildBlendFromDccScene(scene);
    Render.ClearScene(scene);
    RenderTaskCollection:tasks = Render.SplitTiles(blend, frame, tilesX, tilesY, options, tileOptions);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectTiles(rendered, options, tileOptions);
}
```

**RenderDccSceneFrames** — Bootstrap frame-range rendering directly from typed neutral `DccSceneData`:
```
Job:RenderDccSceneFrames(DccScene:scene, Int:startFrame, Int:endFrame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlendFromDccScene(scene);
    Render.ClearScene(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:result = Render.Collect(rendered, options);
}
```

**RenderDccSceneVideo** — Bootstrap video rendering directly from typed neutral `DccSceneData`:
```
Job:RenderDccSceneVideo(DccScene:scene, Int:startFrame, Int:endFrame, RenderOptions:options, VideoOptions:video)
{
    Blob:blend = Render.BuildBlendFromDccScene(scene);
    Render.ClearScene(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:frames = Render.Collect(rendered, options);
    Blob:result = Render.EncodeVideo(frames, video);
}
```

**RenderRuntimeDiagnostics** — Returns packaged runtime/tool diagnostics for the current node:
```
Job:RenderRuntimeDiagnostics()
{
    RenderRuntimeDiagnostics:result = Render.RuntimeDiagnostics();
}
```

**RenderBlenderVersion** — Returns the packaged Blender version string:
```
Job:RenderBlenderVersion()
{
    String:result = Render.BlenderVersion();
}
```

**RenderValidateBlend** — Validates that a blob-backed prepared scene reference can be materialized and opened by the packaged Blender runtime:
```
Job:RenderValidateBlend(RenderSceneRef:scene)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    String:result = Render.ValidateBlend(blend);
}
```

**RenderPreflightStillTiled** — Validates whether a tiled still request can run on the current packaged runtime and reports blocking issues:
```
Job:RenderPreflightStillTiled(Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions)
{
    RenderPreflightStillTiled:result = Render.PreflightStillTiled(tilesX, tilesY, options, tileOptions);
}
```

**RenderPreflightVideo** — Validates whether a video render request can run on the current packaged runtime and reports blocking issues:
```
Job:RenderPreflightVideo(RenderOptions:options, VideoOptions:video)
{
    RenderPreflightVideo:result = Render.PreflightVideo(options, video);
}
```

**RenderPreflightFrames** — Validates whether a frame-range render request can run on the current packaged runtime and reports blocking issues:
```
Job:RenderPreflightFrames(Int:startFrame, Int:endFrame, RenderOptions:options)
{
    RenderPreflightFrames:result = Render.PreflightFrames(startFrame, endFrame, options);
}
```

**RenderPreflightStill** — Convenience single-frame preflight built on top of `Render.PreflightFrames`:
```
Job:RenderPreflightStill(Int:frame, RenderOptions:options)
{
    RenderPreflightFrames:result = Render.PreflightFrames(frame, frame, options);
}
```

**RenderPreflight** — Unified preflight contract that evaluates still, frame-range, tiled-still, and video readiness in one call:
```
Job:RenderPreflight(Int:frame, Int:startFrame, Int:endFrame, Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions, VideoOptions:video)
{
    RenderPreflight:result = Render.Preflight(frame, startFrame, endFrame, tilesX, tilesY, options, tileOptions, video);
}
```

**RenderSceneStillTiledLarge** — Bootstrap typed-scene tiled still flow with blob-backed prepared `.blend` references:
```
Job:RenderSceneStillTiledLarge(RenderSceneRef:scene, Int:frame, Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.SplitTiles(blend, frame, tilesX, tilesY, options, tileOptions);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectTiles(rendered, options, tileOptions);
}
```

**RenderStillTiled** — Splits one still frame from a blob-backed prepared scene reference into tiles and stitches the rendered tiles back into one image:
```
Job:RenderStillTiled(RenderSceneRef:scene, Int:frame, Int:tilesX, Int:tilesY, RenderOptions:options, TileOptions:tileOptions)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.SplitTiles(blend, frame, tilesX, tilesY, options, tileOptions);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectTiles(rendered, options, tileOptions);
}
```

**RenderSceneStill** — Bootstrap typed-scene still flow with inline prepared `.blend` bytes:
```
Job:RenderSceneStill(RenderScene:scene, Int:frame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlend(scene);
    RenderTaskCollection:tasks = Render.Split(blend, frame, frame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectStill(rendered, options);
}
```

**RenderSceneStillLarge** — Bootstrap typed-scene still flow with blob-backed prepared `.blend` references:
```
Job:RenderSceneStillLarge(RenderSceneRef:scene, Int:frame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, frame, frame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    Blob:result = Render.CollectStill(rendered, options);
}
```

**RenderSceneFrames** — Bootstrap typed-scene animation flow with inline prepared `.blend` bytes:
```
Job:RenderSceneFrames(RenderScene:scene, Int:startFrame, Int:endFrame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlend(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:result = Render.Collect(rendered, options);
}
```

**RenderSceneFramesLarge** — Bootstrap typed-scene animation flow with blob-backed prepared `.blend` references:
```
Job:RenderSceneFramesLarge(RenderSceneRef:scene, Int:startFrame, Int:endFrame, RenderOptions:options)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:result = Render.Collect(rendered, options);
}
```

**RenderVideo** — Renders an animation from a blob-backed prepared scene reference and encodes the ordered frame sequence into MP4:
```
Job:RenderVideo(RenderSceneRef:scene, Int:startFrame, Int:endFrame, RenderOptions:options, VideoOptions:video)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:frames = Render.Collect(rendered, options);
    Blob:result = Render.EncodeVideo(frames, video);
}
```

**RenderSceneVideo** — Bootstrap typed-scene video flow with inline prepared `.blend` bytes:
```
Job:RenderSceneVideo(RenderScene:scene, Int:startFrame, Int:endFrame, RenderOptions:options, VideoOptions:video)
{
    Blob:blend = Render.BuildBlend(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:frames = Render.Collect(rendered, options);
    Blob:result = Render.EncodeVideo(frames, video);
}
```

**RenderSceneVideoLarge** — Bootstrap typed-scene video flow with blob-backed prepared `.blend` references:
```
Job:RenderSceneVideoLarge(RenderSceneRef:scene, Int:startFrame, Int:endFrame, RenderOptions:options, VideoOptions:video)
{
    Blob:blend = Render.BuildBlendFromRefs(scene);
    RenderTaskCollection:tasks = Render.Split(blend, startFrame, endFrame, options);
    RenderResultCollection:rendered = Grid.ForEach(task in tasks)
        => Render.Frame(task);
    BlobCollection:frames = Render.Collect(rendered, options);
    Blob:result = Render.EncodeVideo(frames, video);
}
```

## Multilayer EXR and the object index pass

Render ≥ 1.24.0 (Render.Model ≥ 1.9.0).

**`RenderFormat.EXRMultiLayer`** writes Blender's multilayer OpenEXR: every pass of every rendered view layer in one file. With the pinned Blender 5.1 the file is **multipart**, one part per pass, named `<view layer>.<pass>` (`ViewLayer.Combined`, `ViewLayer.Object Index`, ...), each channel named in full (`ViewLayer.Combined.R`). The controller asks for it on the command line (`-F OPEN_EXR_MULTILAYER`) and again from Python, where Blender 5 needs the media type first (`media_type = 'MULTI_LAYER_IMAGE'`, then `file_format = 'OPEN_EXR_MULTILAYER'`), and pins the codec to **ZIP** (lossless, read by every EXR reader). The depth is **half float** unless `ColorDepth` is `ThirtyTwo`; `Default` and `Sixteen` write half. The colour mode and film transparency stay as `RenderOptions` and the scene say. The file's extension is `.exr`.

**`RenderOptions.PassObjectIndex`** switches on Cycles' object index pass (`use_pass_object_index`) on every view layer of the scene, so on every layer that renders. In the file it is the part `<view layer>.Object Index` with the one channel `<view layer>.Object Index.X`, **float32 whatever the depth**: each pixel holds the `pass_index` of the object it shows (0 for none, and for every object whose `pass_index` is 0). The index is exact (no antialiasing: a pixel's value is the object the first sample hit) and the same bits on every run of one machine; on object boundaries it can differ between platforms' Blender builds by a pixel or two. The pass changes nothing else: the denoiser stays as `RenderOptions.Denoise` and the scene have it.

Limits:

- **Cycles only.** Eevee and Grease Pencil write no object index pass: the render leaves it off for them, and preflight refuses the option.
- **Frames and stills only.** Tiled stills and video keep PNG/JPEG (their preflights refuse `EXRMultiLayer`; `Render.CollectTiles` refuses it too).
- **Nodes need Render ≥ 1.24.0.** An older node does not know the format value and renders a PNG without failing. The controller fence keeps a job on nodes that run the server's Render version; behind it, `Render.Collect` and `Render.CollectStill` read the first bytes of the **first result only** (the lowest task index) of an `EXRMultiLayer` job and fail the job, naming the task, when it is not a multipart OpenEXR. One result tells whether the job's nodes know the format, since an old node writes a PNG for every frame it renders; reading every result would cost a server-side copy of every frame (the host's blob service materialises a blob to read it). Other formats are not read.

Preflight (`Render.Preflight*`) refuses these with a **word** first, then a sentence: the issue reads `word: sentence`, and a host matches the word.

| Word | When |
|---|---|
| `object_index_needs_multilayer` | `PassObjectIndex` with a `Format` other than `EXRMultiLayer` |
| `object_index_needs_cycles` | `PassObjectIndex` with `Eevee` or `GreasePencil` |
| `multilayer_depth_eight` | `EXRMultiLayer` with `ColorDepth.Eight` (an EXR has no 8-bit depth; a render that skips preflight writes half) |

## What Render.ValidateBlend reports

`Render.ValidateBlend` opens the scene with the pinned Blender on a node and returns `RenderValidateBlendData` as JSON (System.Text.Json's default names):

```json
{"IsValid": false,
 "Issues": ["Image dependency 'MissingRelative' is missing at '//textures/missing_relative.png'.",
            "Image dependency 'MissingAbsolute' is missing at 'missing_absolute.png'."],
 "Warnings": [],
 "Objects": [{"Name": "Camera", "Type": "CAMERA", "PassIndex": 0, "HideRender": false},
             {"Name": "Cube", "Type": "MESH", "PassIndex": 1, "HideRender": false},
             {"Name": "Hidden", "Type": "MESH", "PassIndex": 3, "HideRender": true}],
 "ScriptedDrivers": ["objects[\"Sphere\"].location[2]"],
 "RenderedViewLayers": ["ViewLayer", "Second"],
 "SceneEngine": "CYCLES",
 "FrameStart": 1, "FrameEnd": 4, "FrameStep": 1,
 "ResolutionX": 64, "ResolutionY": 64, "ResolutionPercentage": 100,
 "CyclesSamples": 16}
```

- `Issues` block the remote render; `Warnings` do not.
- **No path of the node.** A file a message names is written relative to the scene (`//textures/wood.png`) when it lies in the scene's folder, and by its file name alone otherwise; Blender's own error output, when it cannot open the scene, is held to the same rule. Before 1.24.0 the messages carried the paths Blender resolved on the node.
- The inventory (≥ 1.24.0; older readers ignore it):
  - `Objects`: every object of the scene that renders, sorted by name, with its Blender type, `pass_index` (its value in the object index pass) and whether it is hidden from renders; from 1.25.2 on also every object with a non-zero `pass_index` that renders only as a copy, from a collection that is not linked to the scene;
  - `ScriptedDrivers`: every driver whose expression is not a simple expression and so needs Python, by data path. A render node runs no Python from a scene: such a driver fails there, silently, and its property keeps the value the failed driver leaves. Simple expressions (arithmetic, `sin`, `floor`, `frame`, a scene property as a variable) are evaluated without Python and are not listed;
  - `RenderedViewLayers`: the view layers with `use` on, or all of them when none is (the render then switches them all on);
  - `SceneEngine`: the scene's engine as Blender names it (`CYCLES`, `BLENDER_EEVEE`, `BLENDER_WORKBENCH`, ...);
  - the scene's settings: `FrameStart`, `FrameEnd` and `FrameStep` (the range and step of the scene's own animation), `ResolutionX`, `ResolutionY` and `ResolutionPercentage` (a render at the scene's resolution is `ResolutionX × ResolutionPercentage / 100` by `ResolutionY × ResolutionPercentage / 100` pixels, each rounded down), and `CyclesSamples`, the scene's Cycles samples when its engine is Cycles and `null` for any other engine.
  If Blender cannot read the inventory, its fields stay empty (the scene's settings `null`) and a warning says so. A Render before 1.24.0 writes none of them: a reader takes a missing field as unknown.

The `render-blender` workflow holds all of this on a fixed rig (`Render.Tests/ObjectIndex/`): it renders four frames, a single frame and a 32-bit frame through the controller's own command lines and Python, reads every file by hand (multipart, the `Object Index` part and its float32 channel per rendered layer, ZIP, half float), holds each frame's index digest against the one held for the runner's operating system (Linux on every pull request; Windows and macOS when started by hand; never compared across operating systems), the driven values as a node evaluates them, and `Render.ValidateBlend`'s inventory and messages; and runs the render-metadata checker on the same files.

### What labels do not follow

Cycles writes the object index from the **first sample of each pixel alone**. That sample goes through the middle of the pixel, so the masks of a sharp, opaque scene are exact, with aliased edges. Four things a scene may have are not in that picture. From 1.25.2 on `Render.ValidateBlend` names each of them among its `Warnings`, when some object carries a non-zero `pass_index`; the scene renders all the same. Measured with the pinned Blender at 128x128, with the same numbers on Linux, Windows and macOS:

| In the scene | What happens to the labels | Measured |
|---|---|---|
| a camera with **depth of field** | each pixel's first sample takes a random point of the lens: the mask of whatever is out of focus is scattered pixels, its box too large | a sphere of 36x36 pixels in one piece becomes 26 pieces in a box of 41x40, 67 of its pixels without a neighbour |
| **motion blur** | each first sample takes a random moment of the shutter, which by default opens a quarter of a frame early and closes a quarter late. Where every frame is another sample, what the frame number drives may be anywhere by then | a sphere of 22x22 pixels that stands elsewhere in every frame becomes 140 pieces in a box of 89x22 |
| a **half-transparent** material (a transparent shader, or an opacity that is not 1) | whether the surface is hit or passed is drawn by chance where it is neither opaque nor fully transparent | at an opacity of 0.3 a sphere keeps 464 of its 1,004 pixels, in 102 pieces. A texture that cuts a leaf out, of 0 and 1 alone, is exact |
| **copies of one object** (an instanced collection, Geometry Nodes, particles, instancing on vertices or faces) | every copy carries the index of the object it is a copy of, not of what places it: all of them are one label, one mask and one box | in each of these ways every copy had one label; two spheres of an instanced collection: 988 pixels in two pieces, one box of 96x24 over both |

For labels, switch depth of field and motion blur off in the scene, and give every object that needs a label of its own an object of its own (`Object > Apply > Make Instances Real`). The images may be rendered with both in another job.

### Drivers that read what a driver sets

A driver that reads a **custom property of its own object which another driver sets** (`obj["place"]` follows the frame, and the location of `obj` reads `obj["place"]`) is not safe in Blender. Blender works on the drivers of a frame side by side, and now and then it evaluates the reader before the property is set. The reader then has the value of the frame before, and what it moves stands in its old place. The image and its labels agree with each other, and both are wrong. Another render of the same frame may be right, so two copies of a chunk differ although every machine is honest.

Measured with Blender 5.1.0 on 32 threads, in scenes of 400 objects stepped through 300 frames without rendering (120,000 numbers each):

| The location of an object reads | Wrong numbers |
|---|---|
| its own driven property | 4,799, in 299 of the 300 frames |
| its own property, driven by another own property | 5,401 |
| its own property, driven by a property of another object | 315 |
| a driven property of another object, or of the scene | 0 |
| the driven location of another object | 0 |

In a dataset of 64 frames of a scene built in the first way, rendered three times, 3 of the 192 frames were wrong.

**The cure: keep the number on another object**, an empty for instance, in a property of it or in its location; Blender waits for both. From 1.25.3 on `Render.ValidateBlend` names each such property among its `Warnings`, of whatever data block (an object, a light, a material, the scene; only objects were measured); the scene renders all the same.

## Render.FrameBatch.Annotated: labels from the object index

Render ≥ 1.24.0 (Render.Model ≥ 1.9.0). A node activity that renders a chunk of frames and labels it on the node: each object's box, pixel count and mask (COCO's compressed RLE), read from the object index of the multilayer EXR it just rendered. It returns two blobs, the archive of the beauty PNGs and the `render-annotations/1` rows, each named by its id and its SHA-256. **The EXR never leaves the node.** It is generic: any job that wants labelled frames can use it; the Vision controller builds its datasets on it.

```
Job:LabelledFrames(Blob:scene, Int:first, Int:last, RenderOptions:opts)
{
    RenderTaskBatchCollection:tasks = Render.SplitBatched(scene, first, last, opts);
    RenderAnnotatedBatchCollection:rendered = Grid.ForEach(task in tasks) => Render.FrameBatch.Annotated(task);
}
```

- **Input:** a `RenderTaskBatch` of `Render.SplitBatched`, as `Render.FrameBatch` takes it (full frames of one scene; a tile is refused). The task's options give the resolution (or the scene's), the samples, `Denoise` and `BatchSize`; the rest is pinned below.
- **Output:** a `RenderAnnotatedBatch` (`RenderAnnotatedBatchData`, `render.annotatedBatch@1`): the scene, the first and last frame, the first task's index, the two blobs by id and SHA-256, the chunk's label digest, the rows written, a fault word (empty when none), the Blender version (`Blender 5.1.0`) and the reader's (`TinyEXR.NET 1.3.0`).
- **Allocation:** by a benchmark of its own, a whole chunk rendered and labelled ([below](#the-device-and-the-benchmark)).

### On the node

1. The scene and its attachments are downloaded, as for `Render.FrameBatch`.
2. The chunk renders in **one** Blender process, with the persistent-batch command line of `Render.FrameBatch` (`--disable-autoexec`, every stamp off first, `-s/-e/-a`), and a configuration script that pins:
   - **Cycles, on the node's GPU when it has one, else on the CPU** ([below](#the-device-and-the-benchmark)). The labels agree across devices within the tolerance for copies;
   - a multilayer EXR, half float, ZIP, with the object index pass on;
   - Cycles' denoiser set **explicitly** to the task's `Denoise`, either way (the object index is not denoised: the labels do not depend on it);
   - the dither 0, so the PNG holds the render's own values;
   - the samples of the task, or the scene's, alone (≥ 1.25.2): no sample subset, no time limit, no samples of a view layer's own;
   - **exactly one rendered view layer**: a scene that renders more (or none) ends before anything renders, with the fault `index_missing`;
   - the beauty pass written as an **8-bit RGB PNG** by the compositor's File Output node, in the same process, from the same render, with the scene's view transform (Blender 5.1: the node's item is created first; no Group Output, which would add a part to the EXR). The scene's own compositing is not used.

   The script checks what it set and ends Blender before the render when something did not hold.
3. Each frame, in frame order:
   - the EXR is checked before any reader sees it: the file at most W·H·64 B + 1 MiB; version 2, scanline, at most 8 parts of at most 16 channels; every part's data and display window the task's resolution; the ZIP codec; the chunk count, every offset and every chunk header where they must be. Then TinyEXR.NET reads it with its own limits set from the task (never its defaults). A file refused there is the fault `exr_unreadable`; windows of another size are the row's `size_mismatch`;
   - the one channel `<layer>.Object Index.X` (float) is taken: none, more than one, or another type is the fault `index_missing`;
   - per non-zero value: the pixel count, the box and the compressed COCO RLE (column-major, byte for byte what pycocotools writes);
   - the PNG keeps the chunks IHDR, IDAT, IEND, sRGB, gAMA, cHRM and pHYs, copied byte for byte, and loses every other (text, times, named colour profiles, eXIf, oFFs). It must be a non-interlaced 8-bit RGB PNG of the task's size;
   - the row is written, the PNG of an `ok` row goes into the archive, and the EXR is deleted.
4. Both blobs are uploaded (`images.zip`, `annotations.jsonl`) and the result names them.

Nothing the activity logs of a chunk carries a path, a message of Blender or of an exception, or a time: the chunk's frames, counts, fault words, exit codes and the render backend's word (`OPTIX`, `CUDA`, `HIP`, `METAL`, `CPU`) only. The log is the node's own; nothing the node sends says what rendered a chunk.

### The device and the benchmark

Render ≥ 1.25.0. The activity picks its device as every Cycles render of the controller does:

1. The node's known-good GPU backend, or the first of OptiX, CUDA, HIP and Metal that has a device, or the CPU.
2. A GPU that fails hands the chunk to the next backend the node has, and the last rung is the CPU. A GPU out of memory goes straight to the CPU. For this activity a GPU also fails when Blender exits with 0 and a frame's EXR or PNG is missing.
   From 1.25.2 on, here and in every Cycles render, also when Cycles reported an error of the GPU and Blender exited with 0, and when Blender [stopped working](#a-blender-that-has-stopped-working), which goes straight to the CPU.
3. Each attempt renders into a folder of its own, so no file of a failed one becomes a row. Only when the CPU fails too does the chunk end in `blender_failed`. A scene the configuration refuses (`index_missing`) is not tried again: no device changes it.
4. A GPU that fails three renders in a row, or stops working in one, is left alone: the node's Cycles renders of the next 30 minutes go to the CPU (≥ 1.25.2), then the GPU is tried again. Running out of memory is the scene's need and does not count. A benchmark always tries the GPU.

Every check below runs on every frame, whatever rendered it.

**The labels agree across devices.** Measured on the object index of 128 frames of 512x512 at 4 samples, which the controller's device selection rendered twice on two machines with a GPU, an NVIDIA RTX 3080 Ti (Windows) and an Apple M5 Pro (macOS), against CPU renders of the same frames on Windows, macOS and Linux: 112 to 114 of the 128 frames are the same bit for bit, depending on the system compared with, and each of the others differs by one pixel (one frame by two, against the macOS CPU), every object's pixel count by at most one, no box at all. The two runs on those machines are the same bit for bit. That is what the CPUs of two operating systems differ by, and it is inside the [tolerance](#what-a-caller-must-check): a copy rendered on a GPU agrees with one rendered on a CPU. An AMD GPU (HIP) has not been measured. The images differ between devices, as they do between operating systems: compare labels, never images.

**The benchmark** (`benchmark-annotated-chunk@v1`) is the activity's own code on a scene of solid objects built in code: 32 frames of 320x240 at 32 samples in one Blender process, on the device the activity takes, with the same fallback. Timed, from Blender's start to the last byte of the two files: the scene's load, the render, the EXRs and PNGs written, the EXRs read and checked, the boxes and masks, the PNGs filtered, the archive and the rows. Not timed: building the scene, a one-frame chunk before it (a GPU compiles its kernels at its first render), and the transfers (the scene's download, the blobs' upload), which depend on the node's network. The rate is in pixel-samples a second, the unit of the work estimate.

1.24 took the rate of `Render.FrameBatch.Cycles`, which times the render alone at 512x512 and 128 samples. A chunk of annotated frames is small frames of few samples, and a part of its time does not depend on the samples: Blender's start, the scene's sync, the files and the labels. On the runners of the `render-blender` workflow, which render on the CPU, that part is about 1.5 to 5 s of a 32-frame chunk that takes 33 to 58 s; on a GPU that renders the chunk in a few seconds it is a large share, and no GPU makes it shorter. The render's rate alone would give a GPU node more frames than it can label in the time.

The workflow runs the benchmark and then a chunk of another scene of the same size and samples. A chunk of that lighter scene goes faster than the rate says, by much the same factor on each: over two runs the rate was 0.62 to 0.63 of the chunk's throughput on Linux, 0.59 to 0.65 on macOS and 0.66 on Windows, so the rates divide the work between the three much as their throughput does. Whether they do so between a GPU and a CPU can be measured only on such machines. One rate still stands for every chunk: frames of many more samples favour a GPU more than it says, frames of fewer samples less.

### The images archive

A zip of **stored** entries (PNG is already compressed) named `images/frame_<frame, 9 digits>.png`, one for each `ok` row, in frame order. Every entry's time is 1980-01-01 00:00; there are no extra fields, no comments, no data descriptors and no 64-bit extensions; at most 256 MiB. The same images give the same bytes. The PNGs are what the platform's Blender writes: their pixels and bytes differ between operating systems and between devices, so a reader compares labels, never images.

### render-annotations/1

JSON lines, one a frame of the chunk, in frame order, each ended by a line feed; at most 64 MiB a blob and 1 MiB a row. A row's keys come in this order, with no whitespace:

```json
{"schema":"render-annotations/1","frame":17,"width":4,"height":3,"status":"ok","layer":"ViewLayer","image":"images/frame_000000017.png","image_sha256":"…","index":{"integral":true,"values":[0,1,7],"background_pixels":7},"objects":[{"pass_index":1,"pixels":3,"box":[0,0,1,3],"rle":"039"},{"pass_index":7,"pixels":2,"box":[3,1,1,2],"rle":":2"}],"label_digest":"ebc5f94243a4444f636aa37d754c9dcade7aa6006e85cac6c3048f48ed561f90"}
```

| Field | Meaning |
|---|---|
| `schema` | `render-annotations/1` |
| `frame`, `width`, `height` | the frame and the task's resolution |
| `status` | `ok`, or the first structural check the frame fails (below) |
| `layer` | the view layer of the object index; null when the index was not read |
| `image`, `image_sha256` | the frame's entry in the archive and the SHA-256 of its bytes; null unless `ok` |
| `index.integral` | every value of the channel is a finite integer (false when it was not read) |
| `index.values` | the channel's distinct values, ascending, 0 included, when every one is an integer in 0..32,767; else empty |
| `index.background_pixels` | the pixels whose value is 0 |
| `objects` | one per non-zero value, by ascending `pass_index`: its `pixels` (COCO's area), its `box` `[x, y, w, h]` of the visible pixels (integers), its `rle`, COCO's compressed RLE of the mask (`{"size": [height, width], "counts": rle}` for pycocotools); empty unless `ok` |
| `label_digest` | the frame's label digest |

The status words, in the order the checks run; a frame that fails one keeps its row, with no objects and no image. They are deterministic: honest copies fail them the same way.

| Status | When |
|---|---|
| `ok` | — |
| `size_mismatch` | the PNG, or the EXR's windows, are not the task's resolution; the index is then not read |
| `index_not_integral` | a value of the channel is not finite or not an integer |
| `index_out_of_range` | an integer of the channel is outside 0..32,767 |
| `image_invalid` | the PNG is whole, but not a non-interlaced 8-bit RGB PNG (another depth or colour type, an unknown critical chunk) |
| `labels_too_large` | more than 4,096 objects, or a row over 1 MiB |

**The label digests.** A frame's digest is the SHA-256, lowercase hex, of the canonical UTF-8 text of its labels:

```
{"frame":17,"width":4,"height":3,"index":{"integral":true,"values":[0,1,7],"background_pixels":7},"objects":[{"pass_index":1,"pixels":3,"box":[0,0,1,3],"rle":"039"},{"pass_index":7,"pixels":2,"box":[3,1,1,2],"rle":":2"}]}
```

the keys in that order, the objects by ascending `pass_index`, no whitespace, integers in decimal, the RLE a JSON string (its alphabet, ASCII 48..111, needs one escape: a backslash is written as two). It is what Python's `json.dumps(labels, separators=(",", ":"))` writes. The chunk's digest (`LabelDigest`) is the SHA-256 of its frames' digests, each followed by a line feed, in frame order. Images, their digests, the status, the layer, times and versions are never in either.

### Faults

A fault ends the chunk with its word, no blobs and no rows: the chunk has no answer, and a caller sends it again.

| Fault | When |
|---|---|
| `download_failed` | the scene or an attachment did not download, or not in time |
| `blender_failed` | Blender exited with an error or stopped working, its configuration did not hold, a frame has no EXR or no PNG, or a PNG that is cut short or damaged; or anything else went wrong on the node (a full disk, a file that could not be read): the kind is in the node's log |
| `index_missing` | the scene renders more than one view layer, or none; or a frame has no `Object Index` channel, more than one, or one that is not float |
| `exr_unreadable` | a frame's EXR failed the checks before the reader, or the reader refused it within its limits |
| `archive_too_large` | the archive would be over 256 MiB |
| `annotations_too_large` | the annotations blob would be over 64 MiB |
| `upload_failed` | a blob did not upload |

### Limits

| Limit | Value |
|---|---|
| Engine and device | Cycles; OptiX, CUDA, HIP, Metal or the CPU |
| Rendered view layers | 1 |
| EXR read | at most W·H·64 B + 1 MiB, 8 parts, 16 channels a part, the ZIP codec, the task's windows |
| Objects a frame | 4,096 |
| A row | 1 MiB |
| The annotations blob | 64 MiB |
| The images archive | 256 MiB |
| Values of the object index | 0..32,767 (Blender's `pass_index`); 0 is the background |

### What a caller must check

The rows are the node's word. A host that takes them (Vision does) checks each result before it trusts it:

- each blob's bytes against the SHA-256 the result names;
- the rows are exactly the chunk's frames, once each, in order;
- every row's `box` and `pixels` against its own `rle` (decode it), and the background and the objects covering the frame;
- **each frame's label digest and the chunk's, recomputed from the rows**: a result whose claimed digest is not the one its rows give is refused;
- the archive as described above: its entries, their order, each PNG's bytes against the row's `image_sha256`, its chunks.

Two copies of a chunk rendered on one machine and one device give the same digests bit for bit. **Rendered on different platforms or devices, they may not:** Cycles' intersection differs between the platforms' Blender builds, and between a GPU and a CPU, by a pixel or two on object boundaries. Equal digests are agreement; otherwise copies agree when every frame has the same objects, at most max(4, boundary pixels / 1000) differing pixels, each on a boundary in both copies, pixel counts within 2 and boxes within 1.

**Which chunk a result answers.** `RenderAnnotatedBatchCollection` asks Grid (1.4.0 and later) which item each value it keeps was returned for (`OnGridAnswer`), and `RenderAnnotatedBatchBindings.ChunkOf(result)` gives it back on the host: the very `RenderTaskBatchData` the task was made of, or null for a result an older Grid told nothing of (such a result counts as unbound), or one told for two chunks. Nothing of it travels: a node cannot say it of itself.

The `render-blender` workflow runs the activity through the engine on a rig of 22 labelled objects and holds all of the above without the controller (`Render.Tests/Annotations/check_annotated.py`, pycocotools for the masks): the rows, the digests, the archives and PNGs, a chunk rendered twice (the same digests and the same archive bytes), the denoiser on and off (the same labels), Grid's bindings, the benchmark, and that nothing names the runner; when started by hand on Windows and macOS too, it compares every frame across the operating systems (`compare_annotated.py`). The hosted runners have no GPU Cycles can use: there the activity's own device selection ends on the CPU. The fallback is held without Blender (`RenderAnnotatedDeviceTests`), and what a GPU writes is proven only on machines that have one.

The module carries TinyEXR.NET 1.3.0 (MIT, with the BSD-3-Clause notice of tinyexr), its terms in `THIRD-PARTY-NOTICES.txt` beside it.

## Scene Dependencies (Attachments)

A `.blend` scene often references external files — linked `.blend` libraries, Alembic/USD caches, OpenVDB volumes, fonts, image sequences, sounds, movie clips, and (for baked physics) cache directories. These are carried as `RenderSceneRef.AttachedFiles` (`RenderSceneAttachmentRefData`: `Kind`, `BlobId`, `OriginalPath`, `RelativePath`, `PackagingStrategy`) and delivered end-to-end so non‑self‑contained scenes render across distributed nodes:

1. **Host — `Render.BuildBlendFromRefs`** materializes each attached blob next to the prepared `.blend` at its `RelativePath`, rewrites in‑scene dependency paths to **blend‑relative** (`//…`) form (so they resolve wherever the blend lands — host or node), and writes a `<blend>.attachments.json` sidecar.
2. **Host — `Render.Split*`** read that sidecar and thread the attachment refs onto every produced task / chunk (`RenderTask.Attachments` / `RenderTaskBatch.Attachments`). Best‑effort: a scene with no sidecar produces tasks with no attachments and the legacy path is unchanged.
3. **Node — `Render.Frame` / `Render.FrameBatch`** download each referenced blob and materialize it next to a working copy of the `.blend` (at `RelativePath`) before invoking Blender, so the scene's relative dependency references resolve locally on the worker.

A worker only downloads the scene blob into an isolated cache directory, so without step 3 external dependencies are missing on remote nodes (they were previously resolved host‑side only). Self‑contained scenes skip the extra work entirely.

## What a rendered file carries

A rendered file says nothing about the node that rendered it. Blender writes metadata into the files it renders, and with its defaults that metadata names the node's local path of the work copy, its date and its render time; a scene can also ask for the node's machine name, or burn the text into the pixels. So before every render the controller starts (`Render.Frame` and its tiles, `Render.FrameBatch`, on every engine, and the node benchmark), it switches off every boolean `use_stamp*` setting of the render settings on every scene of the file, enumerated from the running Blender rather than from a list (with the pinned Blender 5.1: date, time, render time, frame, frame range, memory, host name, camera, lens, scene, marker, file name, sequencer strip, note, labels, and `use_stamp`, the burnt-in text), and takes the metadata from the scene, never from sequencer strips. This overrides the scene: a stamp the scene asks for is neither written nor burnt in, and the controller has no option that asks for one. If Blender cannot switch a field off (a scene linked from a library is read-only), the render fails with a message naming the fields instead of writing a file.

What a rendered file still carries:

- **PNG**: the pixels; from Eevee and Grease Pencil nothing else, from Cycles the text chunks below.
- **EXR**: the attributes OpenEXR needs (channels, compression, windows, density, colour space), `Software` (the Blender version, e.g. `Blender 5.1.0`), and from Cycles the attributes below.
- **From Cycles, in both**: `cycles.<view layer>.samples` and the timings `cycles.<view layer>.render_time`, `synchronization_time` and `total_time`.

No file carries a path of the node, its machine name, its user's name or a date, and no text is burnt into the pixels.

**Limit:** Cycles writes its timings into every file it renders, whatever the scene's settings, and Blender gives no setting to keep them out. They tell how long the node took for the frame, so a reader who compares files of one job can tell nodes of different speed apart, though not which machines they are. Eevee and Grease Pencil files carry no timing.

The `render-metadata` workflow holds this on every change: with the pinned Blender it renders a scene whose every metadata field is on through the controller's own command lines (Cycles, Eevee and Grease Pencil; PNG, EXR and `EXRMultiLayer`; single frames, a tile and persistent batches) and reads every file byte for byte. The `render-blender` workflow runs the same checker on its multilayer files with the object index on.

## Dependencies

- `Variables` — Blob type, Int, IntCollection
- `Grid` — Grid.ForEach for distributed execution
- `TinyEXR.NET` 1.3.0 — the EXR reader of `Render.FrameBatch.Annotated`, carried in the module (MIT, with the BSD-3-Clause notice of tinyexr; `THIRD-PARTY-NOTICES.txt`)

## Blender Integration

The controller expects portable Blender runtimes inside the `blender/` subdirectory of the controller module and portable ffmpeg runtimes inside the `ffmpeg/` subdirectory. The package currently carries platform-specific subdirectories and resolves the active runtime automatically.

Every Blender the controller starts runs with `--disable-autoexec` (Render ≥ 1.24.0): the Python a scene carries (registered text scripts, Python drivers) never runs on a node or on the host, even when the machine's user has allowed scripts in their own Blender preferences; the controller's own scripts (`--python`, `--python-expr`) still run.

### A Blender that has stopped working

A render has no limit of time: it takes what it takes. But a Blender that **prints nothing and uses no processor time, both, for 20 minutes** has stopped working (Render ≥ 1.25.2): the controller ends it and the attempt has failed, as a crash has. Then Cycles goes on on the CPU, and another engine's render fails. For an engine other than Cycles it is 60 minutes, as it reports less of its work. Time the machine sleeps does not count, and a Blender whose processor time cannot be read is left alone.

Neither sign is enough by itself, measured on the build server's runners of three and four cores. While it renders, Cycles prints a line about every 30 seconds (45 at most). But the denoiser of one large frame printed nothing for almost three minutes with every core busy, which is an hour on a slow machine with a larger frame; and the first render on a Metal GPU waits idle while the system compiles its kernels, for more than three minutes between two lines on a virtual Mac. The simulation bake and the short calls (the version, the validation) have limits of time of their own.

The packaged controller manifest now records explicit archive compatibility conditions for each supported runtime target:
- `win-x64` + `windows` + `x64`
- `linux-x64` + `linux` + `x64`
- `osx-arm64` + `macos` + `arm64`

For the current tiled-still slice, tile collection is fail-fast:
- tile bounds must form a complete rectangular grid over the full `[0..1] x [0..1]` frame area
- tile image dimensions must match the expected rendered tile size after overlap expansion
- overlap stitching supports two modes:
  - `CenterPriorityCrop` — overlap regions are rendered, then cropped back to each tile's logical core area before overlay
  - `AlphaBlend` — overlap regions are feather-blended with normalized weight accumulation in managed RGBA composition before encoding the final image. Output alpha is the feather-weighted average of the source alpha, so an anti-aliased or semi-transparent render keeps its transparency.

A border render can land a pixel off the rounded boundary grid because some Blender builds truncate an interior border edge the round grid rounds up (the 2026-07-11 farm incident: 983×693 for a tile the grid sizes 983×694). `RenderFrameOutputHelper` re-anchors such a tile by computing the snap of each of the four boundaries independently and compensating that exact edge — padding an edge whose boundary snapped outward, cropping one that snapped inward — so the retained content stays on the grid at its true position and the stitch is seam-exact. Only genuine boundary-truncation sizes are accepted; any other mismatch fails loudly.

Job-sized inputs are bounded (`RenderInputLimits`) so a malformed or hostile submission cannot exhaust host memory before dispatch: a single split materialises at most 200 000 frames, a tiled split at most 4096 tiles, and the in-memory AlphaBlend compositor at most 64 megapixels (larger canvases must use `CenterPriorityCrop`).

### Supported Platforms

- Windows x64 (`blender.exe`)
- Linux x64 (`blender`)
- macOS ARM64 (`Blender.app`)

### Cross-Platform Path Resolution

The `BlenderRunner` utility uses `RenderBinaryResolver` to resolve the active runtime from the packaged `blender/<rid>/...` layout.
