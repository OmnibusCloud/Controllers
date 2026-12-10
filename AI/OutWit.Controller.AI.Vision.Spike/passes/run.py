"""Runs the passes experiment on one runner and writes <out>/results.json.

    python run.py --blender <path to blender> --out <dir> --runner <name> [--mesa <dir>]

1. The Blender version, and the scene (make_scene.py).
2. A probe of the controller's command line: one Cycles frame with -F OPEN_EXR_MULTILAYER and
   nothing else asking for a multilayer file: what does -F alone give?
3. Per engine (Cycles on the CPU, Eevee), frames 1..FRAMES rendered twice ("a" and "b"), each in
   its own Blender process, with the controller's command line and configure.py. Eevee is tried
   as it is first; when that fails it is tried again with a display (Linux: Xvfb) or with a
   software OpenGL beside blender.exe (Windows: Mesa llvmpipe, when --mesa is given).
4. Eevee once more with the Cryptomatte object pass, the pass Eevee has for object masks.
5. variants.py: one frame in every codec and depth, and the 1024x1024 frames.
6. Every file analysed (exrfile.analyse); reference values written for the readers.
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

import exrfile

HERE = os.path.dirname(os.path.abspath(__file__))
FRAMES = 4
SAMPLES = 16

# What BlenderRenderArgsBuilder.GetBlenderEngineArgument passes as -E.
ENGINE_IDS = {"cycles": "CYCLES", "eevee": "BLENDER_EEVEE_NEXT"}


def tail(text, lines=40):
    return "\n".join(text.splitlines()[-lines:])


def run_blender(blender, args, log_path, env=None, wrapper=None, timeout=900):
    command = list(wrapper or []) + [blender] + args
    started = time.perf_counter()
    try:
        completed = subprocess.run(
            command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env=env, timeout=timeout, check=False)
        code = completed.returncode
        output = completed.stdout.decode("utf-8", "replace")
    except subprocess.TimeoutExpired as expired:
        code = "timeout"
        output = (expired.stdout or b"").decode("utf-8", "replace")
    except OSError as error:
        code = "oserror"
        output = str(error)
    seconds = time.perf_counter() - started
    with open(log_path, "w", encoding="utf-8") as handle:
        handle.write(" ".join(command) + "\n\n" + output)
    return code, seconds, output


def outputs(folder):
    return sorted(path for path in glob.glob(os.path.join(folder, "f_*")) if not path.endswith(".json"))


def render(blender, scene, folder, engine, first, last, logs, name, mode, extra=(), env=None, wrapper=None, timeout=900):
    if os.path.isdir(folder):
        shutil.rmtree(folder)
    os.makedirs(folder)
    report = os.path.join(folder, "configure.json")
    args = [
        "-b", scene, "--python-exit-code", "1",
        "-E", ENGINE_IDS[engine],
        "-o", os.path.join(folder, "f_"),
        "-F", "OPEN_EXR_MULTILAYER",
        "--python", os.path.join(HERE, "configure.py"),
        "-s", str(first), "-e", str(last), "-a",
        "--", "engine=" + engine, "samples=%d" % SAMPLES, "report=" + report, "first=%d" % first, "last=%d" % last,
    ] + list(extra)
    code, seconds, output = run_blender(blender, args, os.path.join(logs, name + ".log"), env, wrapper, timeout)
    files = outputs(folder)
    configured = None
    if os.path.exists(report):
        with open(report, encoding="utf-8") as handle:
            configured = json.load(handle)
    return {
        "name": name,
        "mode": mode,
        "exit": code,
        "wall_seconds": seconds,
        "files": [os.path.relpath(path, os.path.dirname(folder)).replace(os.sep, "/") for path in files],
        "ok": code == 0 and len(files) == last - first + 1 and all(path.endswith(".exr") for path in files),
        "configure": configured,
        "log_tail": None if code == 0 else tail(output),
    }


def eevee_modes(runner, mesa):
    modes = [("plain", None, None)]
    if runner.startswith("linux") and shutil.which("xvfb-run"):
        modes.append(("xvfb", None, ["xvfb-run", "-a", "-s", "-screen 0 1280x1024x24"]))
    if runner.startswith("windows") and mesa:
        env = dict(os.environ)
        env["GALLIUM_DRIVER"] = "llvmpipe"
        modes.append(("mesa-llvmpipe", env, None))
    return modes


def install_mesa(blender, mesa):
    """Mesa's software OpenGL (llvmpipe) beside blender.exe: Windows loads opengl32.dll from there first."""
    target = os.path.dirname(blender)
    copied = []
    for path in glob.glob(os.path.join(mesa, "x64", "*.dll")):
        shutil.copy2(path, target)
        copied.append(os.path.basename(path))
    return copied


def analyse_folder(folder, references):
    analysed = []
    for path in sorted(glob.glob(os.path.join(folder, "*.exr"))):
        info = exrfile.analyse(path)
        if references and "pixels_error" not in info and info.get("header", {}).get("is_exr"):
            try:
                exrfile.write_reference(path)
                info["reference"] = True
            except Exception as error:  # noqa: BLE001
                info["reference_error"] = type(error).__name__ + ": " + str(error)
        analysed.append(info)
    return analysed


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--blender", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--runner", required=True)
    parser.add_argument("--mesa")
    args = parser.parse_args()

    out = os.path.abspath(args.out)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    results = {"runner": args.runner, "platform": platform.platform(), "machine": platform.machine(),
               "cpu_count": os.cpu_count(), "frames": FRAMES, "samples": SAMPLES}

    code, _, output = run_blender(args.blender, ["-b", "--version"], os.path.join(logs, "version.log"), timeout=300)
    results["blender_version"] = [line for line in output.splitlines() if line.strip()][:4]

    scene = os.path.join(out, "scene.blend")
    scene_report = os.path.join(out, "scene.json")
    code, _, output = run_blender(
        args.blender,
        ["-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(HERE, "make_scene.py"), "--", scene, scene_report],
        os.path.join(logs, "make_scene.log"))
    results["scene_exit"] = code
    if os.path.exists(scene_report):
        with open(scene_report, encoding="utf-8") as handle:
            results["scene"] = json.load(handle)
    if code != 0:
        results["scene_log_tail"] = tail(output)
        write(out, results)
        return 1

    # 2. What -F OPEN_EXR_MULTILAYER alone gives (format=cli: nothing else asks for multilayer).
    probe = render(args.blender, scene, os.path.join(out, "probe"), "cycles", 1, 1, logs, "probe-cli", "plain", ["format=cli"])
    probe["analysis"] = analyse_folder(os.path.join(out, "probe"), references=False)
    for path in probe["files"]:
        probe.setdefault("extensions", []).append(os.path.splitext(path)[1])
    results["probe_cli_format"] = probe

    # 3. The two engines, two runs each. format=python makes the output multilayer whatever -F did.
    results["engines"] = {}
    mesa_installed = None
    for engine in ("cycles", "eevee"):
        modes = [("plain", None, None)] if engine == "cycles" else eevee_modes(args.runner, args.mesa)
        entry = {"attempts": [], "runs": {}}
        chosen = None
        for mode, env, wrapper in modes:
            if mode == "mesa-llvmpipe" and mesa_installed is None:
                mesa_installed = install_mesa(args.blender, args.mesa)
                entry["mesa_dlls"] = mesa_installed
            attempt = render(args.blender, scene, os.path.join(out, engine, "a"), engine, 1, FRAMES, logs,
                             "%s-a-%s" % (engine, mode), mode, ["format=python"], env, wrapper,
                             timeout=900)
            entry["attempts"].append(attempt)
            if attempt["ok"]:
                chosen = (mode, env, wrapper)
                entry["runs"]["a"] = attempt
                break
        if chosen is not None:
            mode, env, wrapper = chosen
            entry["runs"]["b"] = render(args.blender, scene, os.path.join(out, engine, "b"), engine, 1, FRAMES, logs,
                                        "%s-b-%s" % (engine, mode), mode, ["format=python"], env, wrapper)
            entry["mode"] = mode
            for run in ("a", "b"):
                entry["runs"][run]["analysis"] = analyse_folder(
                    os.path.join(out, engine, run), references=(run == "a"))
        results["engines"][engine] = entry
        write(out, results)

    # 4. Eevee's own pass for object masks.
    eevee = results["engines"]["eevee"]
    if "mode" in eevee:
        mode, env, wrapper = next(item for item in eevee_modes(args.runner, args.mesa) if item[0] == eevee["mode"])
        crypto = render(args.blender, scene, os.path.join(out, "eevee-crypto"), "eevee", 1, 1, logs,
                        "eevee-crypto-" + mode, mode, ["format=python", "crypto=1"], env, wrapper, timeout=900)
        crypto["analysis"] = analyse_folder(os.path.join(out, "eevee-crypto"), references=False)
        results["eevee_cryptomatte"] = crypto

    # 5. Codecs, depths and the large frames.
    variants = os.path.join(out, "variants")
    os.makedirs(variants, exist_ok=True)
    variants_report = os.path.join(out, "variants.json")
    code, seconds, output = run_blender(
        args.blender,
        ["-b", scene, "--python-exit-code", "1", "--python", os.path.join(HERE, "variants.py"), "--",
         "out=" + variants, "report=" + variants_report],
        os.path.join(logs, "variants.log"))
    results["variants_exit"] = code
    results["variants_wall_seconds"] = seconds
    if os.path.exists(variants_report):
        with open(variants_report, encoding="utf-8") as handle:
            results["variants"] = json.load(handle)
    if code != 0:
        results["variants_log_tail"] = tail(output)
    results["variants_analysis"] = analyse_folder(variants, references=True)

    write(out, results)
    return 0


def write(out, results):
    with open(os.path.join(out, "results.json"), "w", encoding="utf-8") as handle:
        json.dump(results, handle, indent=2)


if __name__ == "__main__":
    sys.exit(main())
