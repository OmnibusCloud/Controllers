"""A stand-in for the toolchain's exporter, for the tests of the export without Lean.

    fake_export.py <module> -- <constant>...

It runs in the module's folder and does what the file `fake_export.json` there tells it: write
the bytes of the file named by "payload" to its standard output (as many times as "times" says),
write "stderr" to its standard error, and end with "exit". It records the arguments it was given
in `fake_export_args.json` and the variables of its environment in `fake_export_env.json`.
"""
import json
import os
import sys


def main() -> int:
    with open("fake_export_args.json", "w", encoding="utf-8") as handle:
        json.dump(sys.argv[1:], handle)
    with open("fake_export_env.json", "w", encoding="utf-8") as handle:
        json.dump(dict(os.environ), handle)
    with open("fake_export.json", encoding="utf-8") as handle:
        orders = json.load(handle)
    payload = orders.get("payload", "")
    if payload:
        with open(payload, "rb") as handle:
            data = handle.read()
        for _ in range(int(orders.get("times", 1))):
            sys.stdout.buffer.write(data)
        sys.stdout.buffer.flush()
    if orders.get("stderr"):
        sys.stderr.write(orders["stderr"])
        sys.stderr.flush()
    return int(orders.get("exit", 0))


if __name__ == "__main__":
    sys.exit(main())
