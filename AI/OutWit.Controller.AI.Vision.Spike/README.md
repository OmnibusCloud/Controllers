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
