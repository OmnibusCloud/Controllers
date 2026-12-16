"""A stand-in for Lean's read-eval-print loop, for the tests of the pool that run without Lean.

It speaks the loop's protocol: a command is one JSON object and a blank line on standard input,
an answer is one JSON object over several lines and a blank line on standard output. The first
command (no "env") imports; every later command must name the environment the import left and
hold no import line, or the answer is an error of the loop's own. An item's answer carries the
controller's report at the place of the report command, with the nonce read from the file the
variable WIT_PROOF_NONCE_FILE names. So does the answer to the question the pool asks after the
import: a constant of the controller's module is a definition there. Words in an item's text
("fake:<word> [number]", in a comment) make it end otherwise: crash, hang, garbage, refuse,
noreport, stale, twice, reject, grow <MiB>, hold <MiB>, sleep <ms>.

An import of a module named FakeFails gives an error in the loop's answer, which the loop itself
never does. An import of one named FakeEmpty fails as the loop's imports do: the answer names an
environment and says nothing, the environment is empty, and every command there gives the errors
Lean gives. FakeEmptyOnce is such a module for the first process of the pool's folder alone. An
import of one named FakeSlow takes eight seconds, and is whole.

An argument "--imports=ok,mute" says how the imports of the processes of one folder go, whatever they
import: the first ends, the second never does, and every one after it goes as the last word says.
"""
from __future__ import annotations

import json
import os
import re
import sys
import time

REPORT = "#wit_proof_report "
OWN = "WitProof."
IMPORTS = "--imports="
WORD = re.compile(r"fake:([a-z]+)(?: (\d+))?")


def read_command(stdin) -> dict | None:
    lines = []
    while True:
        raw = stdin.readline()
        if not raw:
            return None
        line = raw.decode("utf-8")
        if line.strip() == "":
            if lines:
                return json.loads("".join(lines))
            continue
        lines.append(line)


def write(stdout, value: dict) -> None:
    stdout.write((json.dumps(value, indent=1, ensure_ascii=False) + "\n\n").encode("utf-8"))
    stdout.flush()


def message(severity: str, line: int, column: int, data: str) -> dict:
    return {"severity": severity, "pos": {"line": line, "column": column},
            "endPos": {"line": line, "column": column + 4}, "data": data}


def is_empty(command: str) -> bool:
    if "import FakeEmptyOnce" not in command:
        return "import FakeEmpty" in command
    # The process runs in a folder of its own, inside the pool's.
    try:
        os.mkdir(os.path.join("..", "fake-empty-once"))
        return True
    except FileExistsError:
        return False


def turn() -> str:
    given = next((argument for argument in sys.argv[1:] if argument.startswith(IMPORTS)), IMPORTS + "ok")
    words = given[len(IMPORTS):].split(",")
    for index, word in enumerate(words):
        try:
            os.mkdir(os.path.join("..", f"fake-import-{index}"))
            return word
        except FileExistsError:
            continue
    return words[-1]


def report(nonce: str, name: str) -> str:
    return json.dumps({
        "format": "witproof-report/1", "nonce": nonce, "lean": "fake", "name": name,
        "kind": "definition" if name.startswith(OWN) else "theorem",
        "challenge_kind": "theorem", "same_type": True, "axioms": ["propext"], "native_axioms": [],
        "type_hash": 1, "value_hash": 2, "challenge_type_hash": 1,
        "challenge": {"heartbeats": 10, "nanos": 20}, "solution": {"heartbeats": 30, "nanos": 40}},
        separators=(",", ":"))


def filled(mebibytes: int) -> bytes:
    # Every page written, so that the memory is the process's own.
    return b"\x01" * (mebibytes << 20)


def main() -> int:
    stdin, stdout = sys.stdin.buffer, sys.stdout.buffer
    nonce_file = os.environ.get("WIT_PROOF_NONCE_FILE", "")
    environments = 0
    imported = None
    empty = False
    last_nonce = ""
    held = []
    while True:
        request = read_command(stdin)
        if request is None:
            return 0
        command = request.get("cmd", "")
        if "env" not in request:
            if "import FakeFails" in command:
                write(stdout, {"env": environments, "messages": [message("error", 1, 0, "unknown module prefix 'FakeFails'")]})
            else:
                if turn() == "mute":
                    time.sleep(3600)
                if "import FakeSlow" in command:
                    time.sleep(8)
                imported = environments
                empty = is_empty(command)
                write(stdout, {"env": imported})
            environments += 1
            continue

        lines = command.split("\n")
        if request["env"] != imported or any(line.startswith("import ") for line in lines):
            write(stdout, {"message": "fake: not the command the pool sends"})
            continue

        if empty:
            environments += 1
            errors = [message("error", index + 1, 0, "expected token") for index, line in enumerate(lines) if line.startswith("#")]
            write(stdout, {"env": environments, "messages": errors})
            continue

        words = {match.group(1): int(match.group(2) or 0) for match in WORD.finditer(command)}
        place = next(index + 1 for index, line in enumerate(lines) if line.startswith(REPORT))
        name = lines[place - 1][len(REPORT):].split(" ")[0]
        with open(nonce_file, encoding="utf-8") as handle:
            nonce = handle.read()

        if "crash" in words:
            os._exit(3)
        if "hang" in words:
            time.sleep(3600)
        if "sleep" in words:
            time.sleep(words["sleep"] / 1000.0)
        if "grow" in words:
            held.append(filled(words["grow"]))
        if "hold" in words:
            held.append(filled(words["hold"]))
            time.sleep(60)

        environments += 1
        if "garbage" in words:
            stdout.write(b"this is no answer\n\n")
            stdout.flush()
        elif "refuse" in words:
            write(stdout, {"message": "Lean error: fake"})
        elif "noreport" in words:
            write(stdout, {"env": environments})
        else:
            said = [message("info", place, 0, report(last_nonce if "stale" in words else nonce, name))]
            if "twice" in words:
                said.append(message("info", place, 0, report(nonce, name)))
            if "reject" in words:
                said.insert(0, message("error", place - 1, 2, "unsolved goals"))
            write(stdout, {"env": environments, "messages": said})
        last_nonce = nonce


if __name__ == "__main__":
    sys.exit(main())
