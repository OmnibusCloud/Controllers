"""Runs the Blender side of VR-0 on one runner and writes <out>/results.json.

    python run_vr0.py --blender <path to blender> --out <dir> --runner <name> [--reference]

1. The rig (blender/make_rig.py) and V0's scene (passes/make_scene.py).
2. The PNG question: the rig at 1024x1024, frames 1-4, through the controller's persistent-batch command
   line (-F OPEN_EXR_MULTILAYER, -s/-e/-a), with the EXR as R-1/R-2 would write it (half, ZIP, object
   index, denoiser off, stamps off) and a second output, an 8-bit PNG, made each way Blender offers.
3. Frames for the RLE comparison: the rig at 256x256 (frames 1-48), V0's scene at 64x64 (frames 1-8).
   Frames 1-4 of the rig again at 1 and at 16 samples: is the index the same whatever the samples?
4. The GPU job's template (blender/make_gpu_template.py), rendered as an unmodified Render.FrameBatch
   would render it (-F OPEN_EXR, depth 32); with --reference also its frames 1-128 at 512x512, the CPU
   reference the test fleet's frames are held to.
5. A 64x64 frame: the seed of the hostile EXR files.
"""

import argparse
import glob
import json
import os
import platform
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.join(HERE, "blender")
PASSES = os.path.join(os.path.dirname(HERE), "passes")

Q1_FRAMES = (1, 4)
Q1_SIZE = 1024
Q1_SAMPLES = 16
RLE_FRAMES = (1, 96)
X512_FRAMES = (1, 24)
X1024_FRAMES = (1, 24)
RLE_SIZE = 256
RLE_SAMPLES = 4
GPU_JOB_FRAMES = (1, 128)
GPU_JOB_SIZE = 512
GPU_JOB_SAMPLES = 4


def tail(text, lines=40):
    return "\n".join(text.splitlines()[-lines:])


def run_blender(blender, args, log_path, timeout=900):
    command = [blender] + args
    started = time.perf_counter()
    try:
        completed = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=timeout, check=False)
        code = completed.returncode
        output = completed.stdout.decode("utf-8", "replace")
    except subprocess.TimeoutExpired as expired:
        code = "timeout"
        output = (expired.stdout or b"").decode("utf-8", "replace")
    seconds = time.perf_counter() - started
    with open(log_path, "w", encoding="utf-8") as handle:
        handle.write(" ".join(command) + "\n\n" + output)
    return code, seconds, output


def files(folder, pattern):
    found = sorted(glob.glob(os.path.join(folder, "**", pattern), recursive=True))
    return [{"file": os.path.relpath(path, folder).replace(os.sep, "/"), "bytes": os.path.getsize(path)} for path in found]


def render(blender, logs, root, name, blend, fmt, frames, opts, stamps=True, after=False, timeout=900, threads=None):
    folder = os.path.join(root, name)
    if os.path.isdir(folder):
        shutil.rmtree(folder)
    exr = os.path.join(folder, "exr")
    png = os.path.join(folder, "png")
    os.makedirs(exr)
    os.makedirs(png)
    report = os.path.join(folder, "configure.json")
    args = ["-b", blend, "--python-exit-code", "1", "-E", "CYCLES", "-o", os.path.join(exr, "f_"), "-F", fmt]
    if threads:
        args += ["-t", str(threads)]
    if stamps:
        args += ["--python", os.path.join(SCRIPTS, "stamps_off.py")]
    args += ["--python", os.path.join(SCRIPTS, "configure_vr0.py"), "-s", str(frames[0]), "-e", str(frames[1]), "-a"]
    if after:
        args += ["--python", os.path.join(SCRIPTS, "png_after.py")]
    args += ["--"] + ["%s=%s" % item for item in sorted(opts.items())] + [
        "pngdir=" + png, "exrdir=" + exr, "report=" + report, "first=%d" % frames[0], "last=%d" % frames[1]]
    code, seconds, output = run_blender(blender, args, os.path.join(logs, name + ".log"), timeout)
    configured = None
    if os.path.exists(report):
        with open(report, encoding="utf-8") as handle:
            configured = json.load(handle)
    written = files(exr, "f_*")
    pngs = files(png, "*.png")
    count = frames[1] - frames[0] + 1
    return {
        "name": name,
        "format": fmt,
        "frames": list(frames),
        "options": opts,
        "stamps_off": stamps,
        "exit": code,
        "wall_seconds": seconds,
        "outputs": written,
        "pngs": pngs,
        "ok": code == 0 and len(written) == count,
        "png_ok": len(pngs) == count,
        "configure": configured,
        "log_tail": None if code == 0 else tail(output),
    }


def build_scenes(blender, scenes, logs, results):
    """The rig, V0's scene and the GPU job's template, built once: every runner renders the same files.
    (A runner that builds its own rig gets its own camera rotation: mathutils' track-to and Euler
    conversion are not the same bits on every platform.)"""
    os.makedirs(scenes, exist_ok=True)
    rig = os.path.join(scenes, "rig.blend")
    steps = (
        ("rig", ["-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(SCRIPTS, "make_rig.py"),
                 "--", rig, os.path.join(scenes, "rig.json")]),
        ("v0", ["-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(PASSES, "make_scene.py"),
                "--", os.path.join(scenes, "v0.blend"), os.path.join(scenes, "v0.json")]),
        ("gpu_template", ["-b", rig, "--python-exit-code", "1", "--python", os.path.join(SCRIPTS, "make_gpu_template.py"),
                          "--", os.path.join(scenes, "vision-vr0-gpu-template.blend"), os.path.join(scenes, "template.json")]),
    )
    for name, arguments in steps:
        code, _, output = run_blender(blender, arguments, os.path.join(logs, "make_%s.log" % name))
        results[name + "_exit"] = code
        if code != 0:
            results[name + "_log_tail"] = tail(output)
            return 1
    return 0


def write(out, results):
    with open(os.path.join(out, "results.json"), "w", encoding="utf-8") as handle:
        json.dump(results, handle, indent=2)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--blender", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--runner", required=True)
    parser.add_argument("--reference", action="store_true")
    parser.add_argument("--scenes", help="a folder with the scenes another runner built (rig, V0's scene, the GPU template)")
    parser.add_argument("--scenes-only", action="store_true", help="build the scenes into <out>/scenes and stop")
    args = parser.parse_args()

    out = os.path.abspath(args.out)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    results = {"runner": args.runner, "platform": platform.platform(), "machine": platform.machine(),
               "cpu_count": os.cpu_count(), "runs": {}}
    try:
        import cpuinfo  # noqa: PLC0415

        info = cpuinfo.get_cpu_info()
        flags = set(info.get("flags", []))
        results["cpu"] = {"brand": info.get("brand_raw"), "arch": info.get("arch"),
                          "simd": sorted(f for f in flags if f.startswith(("avx", "sse4", "fma", "neon", "asimd")))}
    except Exception as error:  # noqa: BLE001
        results["cpu"] = {"error": str(error)}

    _, _, output = run_blender(args.blender, ["-b", "--version"], os.path.join(logs, "version.log"), timeout=300)
    results["blender_version"] = [line for line in output.splitlines() if line.strip()][:2]

    scenes = args.scenes or os.path.join(out, "scenes")
    if not args.scenes:
        if build_scenes(args.blender, scenes, logs, results) != 0:
            write(out, results)
            return 1
    results["scenes"] = "built here" if not args.scenes else "given"
    if args.scenes_only:
        write(out, results)
        return 0
    for name in ("rig.json", "v0.json", "template.json"):
        if os.path.exists(os.path.join(scenes, name)):
            with open(os.path.join(scenes, name), encoding="utf-8") as handle:
                results[name[:-5]] = json.load(handle)
    rig = os.path.join(scenes, "rig.blend")
    v0 = os.path.join(scenes, "v0.blend")
    template = os.path.join(scenes, "vision-vr0-gpu-template.blend")
    results["v0_exit"] = 0 if os.path.exists(v0) else "missing"

    runs = results["runs"]
    exr_ml = "OPEN_EXR_MULTILAYER"
    base = {"samples": str(Q1_SAMPLES), "size": str(Q1_SIZE), "depth": "16", "codec": "ZIP", "denoise": "0"}
    q1 = os.path.join(out, "q1")

    def q1_run(name, extra, **kwargs):
        opts = dict(base)
        opts.update(extra)
        runs[name] = render(args.blender, logs, q1, name, rig, exr_ml, Q1_FRAMES, opts, **kwargs)
        write(out, results)
        return runs[name]

    # 2. The PNG question. First what each way gives with the scene as it is (its view transform,
    # Blender's default dither); then the variants with the way that worked.
    q1_run("exr", {"png": "none", "transforms": "1"})
    q1_run("fo", {"png": "fo"})
    q1_run("fogo", {"png": "fogo"})
    q1_run("handler", {"png": "handler"}, timeout=600)
    q1_run("after", {"png": "after"}, after=True)
    best = "fo" if runs["fo"]["png_ok"] else ("fogo" if runs["fogo"]["png_ok"] else "fo")
    results["q1_method"] = best
    q1_run("png_d0", {"png": best, "dither": "0"})
    q1_run("png_f32_d0", {"png": best, "dither": "0", "depth": "32"})
    q1_run("png_std_d0", {"png": best, "view": "Standard", "dither": "0"})
    q1_run("png_std", {"png": best, "view": "Standard"})
    q1_run("png_std_f32_d0", {"png": best, "view": "Standard", "dither": "0", "depth": "32"})
    q1_run("png_stamps_scene", {"png": best}, stamps=False)
    q1_run("after_d0", {"png": "after", "dither": "0"}, after=True)
    q1_run("after_std_d0", {"png": "after", "view": "Standard", "dither": "0"}, after=True)
    q1_run("exr_again", {"png": "none"})
    q1_run("png_again", {"png": best})

    # 3. Frames for the RLE comparison.
    rle = os.path.join(out, "rle")
    rle_opts = {"samples": str(RLE_SAMPLES), "size": str(RLE_SIZE), "depth": "16", "codec": "ZIP",
                "denoise": "0", "png": "none"}
    runs["rle256"] = render(args.blender, logs, rle, "rle256", rig, exr_ml, RLE_FRAMES, dict(rle_opts, transforms="1"))
    write(out, results)
    runs["x512"] = render(args.blender, logs, rle, "x512", rig, exr_ml, X512_FRAMES, dict(rle_opts, size="512", transforms="1"))
    write(out, results)
    # The index does not depend on the samples (rle256_s1/s16): one sample is enough at the largest size.
    runs["x1024"] = render(args.blender, logs, rle, "x1024", rig, exr_ml, X1024_FRAMES,
                           dict(rle_opts, size="1024", samples="1", transforms="1"))
    write(out, results)
    for samples in ("1", "16"):
        opts = dict(rle_opts, samples=samples)
        runs["rle256_s" + samples] = render(args.blender, logs, rle, "rle256_s" + samples, rig, exr_ml, (1, 4), opts)
    # The same frames with one and with three render threads: does the thread count alone move a pixel?
    for threads in (1, 3):
        runs["rle256_t%d" % threads] = render(args.blender, logs, rle, "rle256_t%d" % threads, rig, exr_ml, (1, 48),
                                              rle_opts, threads=threads)
    if results["v0_exit"] == 0:
        opts = dict(rle_opts, samples="16", size="0")
        runs["v0"] = render(args.blender, logs, rle, "v0", v0, exr_ml, (1, 8), opts)
    write(out, results)

    # 4. The GPU job's template, rendered the way an unmodified Render.FrameBatch renders an EXR job.
    gpu = os.path.join(out, "gpu")
    os.makedirs(gpu, exist_ok=True)
    if os.path.exists(template):
        check_opts = {"samples": str(RLE_SAMPLES), "size": str(RLE_SIZE), "depth": "32", "codec": "scene",
                      "denoise": "scene", "png": "none", "index": "0"}
        runs["gpu_check"] = render(args.blender, logs, gpu, "gpu_check", template, "OPEN_EXR", (1, 4), check_opts)
        if args.reference:
            reference_opts = dict(check_opts, samples=str(GPU_JOB_SAMPLES), size=str(GPU_JOB_SIZE))
            runs["gpu_reference"] = render(args.blender, logs, gpu, "gpu_reference", template, "OPEN_EXR",
                                           GPU_JOB_FRAMES, reference_opts, timeout=3600)
    write(out, results)

    # 5. The seed of the hostile files: one small frame as R-4 would read it.
    seed_opts = dict(rle_opts, size="64")
    runs["seed"] = render(args.blender, logs, os.path.join(out, "hostile-seed"), "seed", rig, exr_ml, (1, 1), seed_opts)
    write(out, results)
    return 0


if __name__ == "__main__":
    sys.exit(main())
