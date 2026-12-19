"""A stand-in of lean for the tests of one item's or one challenge's fresh process without Lean, run by the machine's Python.

    fake_item.py [--imports=mute] --json -DElab.async=false [-DmaxErrors=<n>] [-o <item.olean>] <item.lean>

Like lean it says nothing while it imports, elaborates the text's commands in their order, and writes a message as
JSON on a line of its own when the command it is about has ended: the string printed behind the last import line, then
the report at the end, with the nonce of its environment. Like lean it leaves a message to the buffer before its pipe and
flushes nothing until it ends. Words in the item's text ("fake:<word> [number]", in a comment) make it end otherwise:

    import <ms>    the import takes this long
    mute           the import never ends
    broken         the import fails: an error on the first line, and nothing after it
    work <ms>      the proof takes this long
    hang           the proof never ends
    reject         the proof is wrong
    errors <n>     the proof has that many errors; like lean it stops at the first one past its limit (100, or the
                   option's; weak.maxErrors changes nothing), says so as one more error, and runs nothing after it:
                   there is no report

With --imports=mute no import ends, whatever the text says. A challenge's text has no report. It writes the compiled module where it was asked to, when it gave no error, and counts its runs in `fake_item_runs.txt`
in its folder.
"""
from __future__ import annotations

import json
import os
import re
import sys
import time

REPORT = "#wit_proof_report "
PRINT = ' #print "'
WORD = re.compile(r"fake:([a-z]+)(?: (\d+))?")
RUNS = "fake_item_runs.txt"


def say(severity: str, line: int, column: int, data: str) -> None:
    message = {"severity": severity, "pos": {"line": line, "column": column}, "endPos": {"line": line, "column": column + 4},
               "fileName": sys.argv[-1], "data": data}
    sys.stdout.buffer.write((json.dumps(message, ensure_ascii=False) + "\n").encode("utf-8"))


def report(name: str) -> str:
    return json.dumps({
        "format": "witproof-report/1", "nonce": os.environ.get("WIT_PROOF_NONCE", ""), "lean": "4.36.0", "name": name, "kind": "theorem",
        "challenge_kind": "theorem", "same_type": True, "axioms": [], "native_axioms": [],
        "type_hash": 1, "value_hash": 2, "challenge_type_hash": 1,
        "challenge": {"heartbeats": 10, "nanos": 20}, "solution": {"heartbeats": 30, "nanos": 40}},
        separators=(",", ":"))


def main() -> int:
    arguments = sys.argv[1:]
    with open(arguments[-1], encoding="utf-8") as handle:
        text = handle.read()
    runs = 0
    if os.path.exists(RUNS):
        with open(RUNS, encoding="utf-8") as handle:
            runs = int(handle.read())
    with open(RUNS, "w", encoding="utf-8") as handle:
        handle.write(str(runs + 1))

    lines = text.split("\n")
    words = {match.group(1): int(match.group(2) or 0) for match in WORD.finditer(text)}
    imports = sum(1 for line in lines if line.startswith("import "))
    time.sleep(3600 if "mute" in words or "--imports=mute" in arguments else words.get("import", 0) / 1000.0)
    if "broken" in words:
        say("error", 1, 0, "failed to read file '/profile/Mathlib/Order/Basic.olean'")
        return 1

    last = lines[imports - 1]
    sign = last.find(PRINT)
    if sign >= 0:
        say("information", imports, sign + 1, last[sign + len(PRINT):].rstrip('"'))

    time.sleep(3600 if "hang" in words else words.get("work", 0) / 1000.0)
    place = next((index + 1 for index, line in enumerate(lines) if line.startswith(REPORT)), 0)
    if "reject" in words:
        say("error", place - 1, 2, "unsolved goals")
    limit = next((int(entry.rsplit("=", 1)[1]) for entry in arguments if entry.startswith("-DmaxErrors=")), 100)
    for count in range(1, words.get("errors", 0) + 1):
        if limit and count > limit:
            say("error", place - 1, 2, f"maximum number of errors ({limit}; from option `maxErrors`) reached, exiting")
            return 1
        say("error", place - 1, 2, "unsolved goals")
    if place > 0:
        say("information", place, 0, report(lines[place - 1][len(REPORT):].split(" ")[0]))
    if "reject" in words or "errors" in words:
        return 1
    if "-o" in arguments:
        with open(arguments[arguments.index("-o") + 1], "w", encoding="utf-8") as handle:
            handle.write("module")
    return 0


if __name__ == "__main__":
    sys.exit(main())
