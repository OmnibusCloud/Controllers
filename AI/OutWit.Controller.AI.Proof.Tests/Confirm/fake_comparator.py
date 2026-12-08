"""A stand-in for the toolchain's lake, for the tests of a confirmation without Lean.

    fake_comparator.py comparator --config <file> --challenge-from-export <file> --solution-from-export <file> ...

It runs in the confirmation's folder and does what the file `fake_comparator.json` there tells it:
sleep "sleep" seconds when told to, write the lines of "stdout" to its standard output, the text of
"stderr" to its standard error, and end with "exit". It records the arguments it was given in
`fake_comparator_args.json`, the variables of its environment in `fake_comparator_env.json`, and
the configuration it was named in `fake_comparator_config.json` (with "--config"). A verification's
tests run it in nanoda's place too, whose one argument is its configuration.
"""
import json
import os
import sys
import time


def main() -> int:
    arguments = sys.argv[1:]
    with open("fake_comparator_args.json", "w", encoding="utf-8") as handle:
        json.dump(arguments, handle)
    with open("fake_comparator_env.json", "w", encoding="utf-8") as handle:
        json.dump(dict(os.environ), handle)
    if "--config" in arguments:
        with open(arguments[arguments.index("--config") + 1], encoding="utf-8") as source:
            configuration = json.load(source)
        with open("fake_comparator_config.json", "w", encoding="utf-8") as handle:
            json.dump(configuration, handle)
    with open("fake_comparator.json", encoding="utf-8") as handle:
        orders = json.load(handle)
    time.sleep(float(orders.get("sleep", 0)))
    for line in orders.get("stdout", []):
        sys.stdout.write(line + "\n")
    sys.stdout.flush()
    if orders.get("stderr"):
        sys.stderr.write(orders["stderr"])
        sys.stderr.flush()
    return int(orders.get("exit", 0))


if __name__ == "__main__":
    sys.exit(main())
