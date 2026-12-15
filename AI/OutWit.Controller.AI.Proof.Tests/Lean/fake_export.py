"""A stand-in for the toolchain's exporter, for the tests of the export without Lean.

    fake_export.py [--orders=<file>] <module> -- <constant>...

It runs in the module's folder and does what the file `fake_export.json` there tells it (or the file
`--orders` names, for a folder the run empties first): write the bytes of the file named by
"payload" to its standard output (as many times as "times" says), write "stderr" to its standard
error, and end with "exit". Orders under "first" take the place of the others on its first run in
the folder only: an exporter that ended at once on a machine short of memory, and that works when it
is run again. It records the arguments it was given (without `--orders`) in `fake_export_args.json`,
the variables of its environment in `fake_export_env.json`, and how many times it ran in the folder
in `fake_export_runs.txt`.
"""
import json
import os
import sys

ORDERS = "--orders="
RUNS = "fake_export_runs.txt"


def main() -> int:
    arguments = sys.argv[1:]
    orders_file = "fake_export.json"
    if arguments and arguments[0].startswith(ORDERS):
        orders_file = arguments[0][len(ORDERS):]
        arguments = arguments[1:]
    runs = 0
    if os.path.exists(RUNS):
        with open(RUNS, encoding="utf-8") as handle:
            runs = int(handle.read().strip() or "0")
    with open(RUNS, "w", encoding="utf-8") as handle:
        handle.write(str(runs + 1))
    with open("fake_export_args.json", "w", encoding="utf-8") as handle:
        json.dump(arguments, handle)
    with open("fake_export_env.json", "w", encoding="utf-8") as handle:
        json.dump(dict(os.environ), handle)
    with open(orders_file, encoding="utf-8") as handle:
        orders = json.load(handle)
    if runs == 0 and "first" in orders:
        orders = orders["first"]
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
