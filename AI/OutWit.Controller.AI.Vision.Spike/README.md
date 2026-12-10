# Vision spike: Blender passes and multilayer EXR readers

Two experiments that come before the Vision controller is built. Nothing here is a
product: the folder lives on a spike branch, is not part of the solution and is never
packed or published. Both experiments run only on GitHub's hosted runners, in the
workflow `.github/workflows/vision-v0-spike.yml`.

## passes/

What Blender writes when the Render controller is asked for a multilayer EXR with the
object index pass on.

- The Blender runtime is the one the Render controller pins: the `blender-<rid>.zip`
  data asset of `Render/OutWit.Controller.Render/OutWit.Controller.Render.csproj`,
  fetched from its release and held to the SHA-256 the project file gives.
- `make_scene.py` builds a 64x64 scene: a ground plane (pass index 0), a cube (pass
  index 1) and a sphere (pass index 2). The cube is moved along X by a driver that reads
  the frame number and a seed (a custom property of the scene), the way a dataset rig
  makes sample N from frame N.
- `configure.py` is what the controller's generated Python does for a render (engine,
  device, samples), plus the object index pass on every view layer. The command line is
  the controller's persistent-batch one: `-E <engine> -o <base> -F OPEN_EXR_MULTILAYER
  ... -s <start> -e <end> -a`.
- `variants.py` saves one rendered frame in every EXR codec and in half and full float,
  and renders a 1024x1024 frame for the reader timings.
- `run.py` runs it all on one runner: Cycles (CPU) and Eevee, each twice in two separate
  processes, and writes `results.json` beside the frames.
- `compare.py` compares the object index channel between the two runs of one runner and
  between runners, bit for bit, and the boxes each object gets from it.

Workbench is left out: the controller's `RenderEngine` has no member for it.

## readers/

Reading the channels of those files in .NET, on Linux, Windows and macOS.

- `ExrRead/` is a console program with three readers: Magick.NET, TinyEXR.NET (managed)
  and tinyexr through P/Invoke.
- `native/` is the P/Invoke shim over tinyexr 1.0.13 (BSD-3-Clause, with miniz),
  built on each runner with CMake from sources held to their SHA-256.
- Each reader is held to the values the reference OpenEXR library reads from the same
  file (Combined RGBA and the object index), and timed on the 1024x1024 frames.

## vr0/

The gate before the Render extensions Vision needs: the answers the specification still lacked,
with numbers, from GitHub's hosted runners (workflow `.github/workflows/vision-vr0-spike.yml`).

- `blender/make_rig.py`: a rig of 22 labelled objects (pass indexes 1..22) moved frame by frame by
  simple-expression drivers of the frame and a seed: objects that leave the frame, tori seen from
  above (holes), a fence of posts (one object in several pieces), a pole in front of the others, a
  bright emitter. The view transform is the factory scene's.
- `blender/configure_vr0.py`: what R-1/R-2 would set (multilayer EXR, half, ZIP, object index,
  the denoiser set explicitly), stamps off first (`blender/stamps_off.py`), and a second output, an
  8-bit RGB PNG, in the same Blender process: a compositor File Output node, a render-write handler,
  or (`blender/png_after.py`) each written EXR loaded and saved after the frame range.
- `run_vr0.py` runs it all through the controller's persistent-batch command line; `png_compare.py`
  holds the PNGs to the EXR's Combined under the view transform (OpenColorIO with Blender's config)
  and to the .NET fallback.
- `VisionProbe/`: the .NET side. `png`: an EXR's Combined to an 8-bit sRGB PNG (the fallback);
  `rle`: COCO's compressed RLE from an object index image, held to pycocotools by `rle_masks.py`
  and `rle_compare.py`; `hostile`: TinyEXR.NET on the files `hostile_make.py` writes, each read in a
  child process under a heap ceiling and a timeout, with the reader's default limits, with limits set
  from the task, and behind the checks R-4 would make first (`Hostile/ExrPreflight.cs`).
- `blender/make_gpu_template.py` and `gpu_check.py`: a template whose rendered frame is the object
  index itself (the pass sent to the output by the compositor), so that an unmodified Render job can
  bring the index back from GPU machines; checked here on the CPU, with CPU reference frames.
