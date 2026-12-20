"""Runs the spike's scenes through Blender's command line and writes what it printed, when, and the CPU it used meanwhile.

    python measure.py --blender <exe> --cases <folder of build_cases.py> --out <folder> [--eevee] [--metal]
"""

import argparse
import json
import os
import struct
import subprocess
import sys
import threading
import time

import psutil

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "OutWit.Controller.Render.Tests", "ObjectIndex"))
from check_object_index import read_channel, read_exr  # noqa: E402


def run(command, limit, env=None):
    start = time.monotonic()
    process = subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, stdin=subprocess.DEVNULL, env=env)
    lines, samples, ended = [], [], threading.Event()

    def read(stream, name):
        for raw in iter(stream.readline, b""):
            lines.append((round(time.monotonic() - start, 2), name, raw.decode("utf-8", "replace").rstrip()[:200]))

    def watch():
        me = psutil.Process(process.pid)
        while not ended.is_set():
            try:
                times = me.cpu_times()
                samples.append((time.monotonic() - start, times.user + times.system, me.memory_info().rss))
            except psutil.Error:
                return
            ended.wait(0.5)

    threads = [threading.Thread(target=read, args=(process.stdout, "out")), threading.Thread(target=read, args=(process.stderr, "err")), threading.Thread(target=watch)]
    for thread in threads:
        thread.start()
    try:
        code = process.wait(timeout=limit)
    except subprocess.TimeoutExpired:
        code = "stopped after %d s" % limit
        process.kill()
        process.wait()
    ended.set()
    for thread in threads:
        thread.join(timeout=20)
    return code, time.monotonic() - start, sorted(lines), samples


def cpu_between(samples, first, last):
    inside = [cpu for moment, cpu, _ in samples if first <= moment <= last]
    return inside[-1] - inside[0] if len(inside) > 1 else None


def gaps(lines, samples, took, count=4):
    marks = [(0.0, "start")] + [(moment, text) for moment, _, text in lines] + [(took, "end")]
    found = sorted(((b[0] - a[0], a, b) for a, b in zip(marks, marks[1:])), key=lambda gap: -gap[0])[:count]
    result = []
    for length, a, b in found:
        cpu = cpu_between(samples, a[0], b[0])
        # The quietest ten seconds inside the gap: what a watch that looks at the CPU would see at its worst.
        quiet = None
        edge = a[0]
        while edge + 10 <= b[0]:
            part = cpu_between(samples, edge, edge + 10)
            quiet = part if quiet is None or (part is not None and part < quiet) else quiet
            edge += 5
        result.append({"seconds": round(length, 1), "after": a[1][:110], "before": b[1][:110],
                       "cores": round(cpu / length, 2) if cpu is not None and length > 0 else None,
                       "quietest_10s_cpu_seconds": None if quiet is None else round(quiet, 2)})
    return result


def labels(path):
    exr = read_exr(path)
    for number, part in enumerate(exr["parts"]):
        for channel in part["channels"]:
            if "Object Index" in channel["name"] or "Object Index" in part["name"]:
                raw = read_channel(exr, number, channel["name"])
                width, height = part["width"], part["height"]
                values = struct.unpack("<%df" % (width * height), raw)
                found = {}
                for p, value in enumerate(values):
                    if value:
                        found.setdefault(value, set()).add((p % width, p // width))
                return {"%g" % value: describe(pixels) for value, pixels in sorted(found.items())}
    return "no object index"


def describe(pixels):
    xs, ys = [p[0] for p in pixels], [p[1] for p in pixels]
    around = lambda x, y: ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))  # noqa: E731
    lone = sum(1 for x, y in pixels if sum(q in pixels for q in around(x, y)) <= 1)
    left, pieces = set(pixels), 0
    while left:
        pieces += 1
        stack = [left.pop()]
        while stack:
            for q in around(*stack.pop()):
                if q in left:
                    left.remove(q)
                    stack.append(q)
    return {"pixels": len(pixels), "box": [min(xs), min(ys), max(xs) - min(xs) + 1, max(ys) - min(ys) + 1], "pieces": pieces, "lone": lone}


def main():
    parser = argparse.ArgumentParser()
    for name in ("--blender", "--cases", "--out"):
        parser.add_argument(name, required=True)
    parser.add_argument("--eevee", action="store_true")
    parser.add_argument("--metal", action="store_true")
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)
    built = json.load(open(os.path.join(args.cases, "notes.json"), encoding="utf-8"))
    report = {"blender": built["blender"], "failed_to_build": built["failed"], "labels": {}, "time": {}}

    def render(case, limit, frame=1, more=()):
        base = os.path.join(args.out, case + "-")
        command = [args.blender, "-b", os.path.join(args.cases, case + ".blend"), *more, "-o", base, "-s", str(frame), "-e", str(frame), "-a"]
        code, took, lines, samples = run(command, limit)
        with open(base + "log.txt", "w", encoding="utf-8") as handle:
            handle.writelines("%9.2f %s %s\n" % line for line in lines)
        with open(base + "cpu.json", "w", encoding="utf-8") as handle:
            json.dump([[round(t, 1), round(c, 2), m] for t, c, m in samples], handle)
        return code, took, lines, samples, base + "%04d.exr" % frame

    for case in sorted(name[:-6] for name in os.listdir(args.cases) if name.startswith("label-") and name.endswith(".blend")):
        for frame in ((2, 3) if "blur" in case else (1,)):
            try:
                code, took, lines, _, path = render(case, 180, frame)
                last = [text for _, _, text in lines if "Sample " in text][-1:]
                report["labels"]["%s@%d" % (case, frame)] = {"exit": code, "index": labels(path) if os.path.exists(path) else "no file", "last_sample_line": last,
                                                              "scene": built["cases"].get(case)}
            except Exception as error:  # noqa: BLE001
                report["labels"]["%s@%d" % (case, frame)] = {"error": repr(error)}

    timed = [("time-samples", 200, ()), ("time-one-sample", 240, ()), ("time-tiles", 150, ()), ("time-scene", 240, ()), ("time-denoise", 180, ())]
    if args.eevee:
        timed.append(("time-eevee", 180, ()))
    if args.metal:
        timed.append(("time-samples", 300, ("--python", os.path.join(HERE, "metal.py"))))
    for case, limit, more in timed:
        name = case + ("-metal" if more else "")
        try:
            code, took, lines, samples, _ = render(case, limit, 1, more)
            report["time"][name] = {"exit": code, "seconds": round(took, 1), "lines": len(lines), "peak_mb": round(max((m for _, _, m in samples), default=0) / 1048576),
                                    "gaps": gaps(lines, samples, took), "last_lines": [text for _, _, text in lines[-4:]]}
        except Exception as error:  # noqa: BLE001
            report["time"][name] = {"error": repr(error)}

    # The text by which Cycles says that a device failed, in the binary of this platform.
    marker = b"Refer to the Cycles GPU rendering documentation for possible solutions"
    with open(args.blender, "rb") as handle:
        report["gpu_error_marker_in_binary"] = marker in handle.read()

    with open(os.path.join(args.out, "report.json"), "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=1)
    print("SPIKE_REPORT_BEGIN")
    print(json.dumps(report, indent=1))
    print("SPIKE_REPORT_END")


main()
