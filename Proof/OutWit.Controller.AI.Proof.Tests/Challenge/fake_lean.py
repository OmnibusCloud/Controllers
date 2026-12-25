"""A stand-in of lean for the tests of a replay challenge's export without Lean, run by the machine's Python.

    fake_lean.py --json [-D name=value]... [--tstack=KB] -o <A/B.olean> <A/B.lean>

It runs in the module's own folder. Like lean it reads the file's header: a file that starts with `module` (after
blanks and comments) is a module of the module system and gets the module system's parts beside its .olean, any
other file the .olean alone. Every import of the header must be found on LEAN_PATH as a compiled module, as lean
looks for it, or the file does not elaborate. A line `-- fake: <order>` in the text changes what it does:

    error      one error of Lean's, and exit 1
    plain      a module of the module system written as a plain file: its .olean alone
    nothing    no compiled module, and exit 0
    short      a machine short of memory: the library's file cannot be read, an error on the import's line
    shortonce  the same, and on its second run in the challenge's folder it works
    quotes     an error behind the header, in the words of a library's file that cannot be read

It records its arguments, its folder and its search path in `fake_lean.json` in its folder.
"""

import json
import os
import re
import sys

HEADER = re.compile(r"(?:\s+|--[^\n]*|/-.*?-/)*", re.S)


def header(text):
    """Whether the text starts with `module`, and the modules its header imports."""
    at = HEADER.match(text).end()
    is_module = re.match(r"module\s", text[at:] + "\n") is not None
    if is_module:
        at += len("module")
    imports = []
    while True:
        at = HEADER.match(text, at).end()
        found = re.match(r"(?:public\s+)?import\s+(\S+)", text[at:])
        if not found:
            return is_module, imports
        imports.append(found.group(1))
        at += found.end()


def found(module, roots):
    relative = module.replace(".", os.sep) + ".olean"
    return any(root and os.path.isfile(os.path.join(root, relative)) for root in roots)


def error(text, line=1):
    print(json.dumps({"severity": "error", "pos": {"line": line, "column": 0}, "endPos": None, "data": text, "fileName": sys.argv[-1]}))
    sys.stdout.flush()
    return 1


def main():
    arguments = sys.argv[1:]
    output = arguments[arguments.index("-o") + 1]
    source = arguments[-1]
    roots = os.environ.get("LEAN_PATH", "").split(os.pathsep)
    with open("fake_lean.json", "w", encoding="utf-8") as handle:
        json.dump({"arguments": arguments, "folder": os.getcwd(), "path": roots}, handle)

    with open(source, encoding="utf-8") as handle:
        text = handle.read()
    orders = re.findall(r"-- fake: (\w+)", text)
    if "error" in orders:
        return error("unknown identifier 'nothing'")
    if "nothing" in orders:
        return 0

    unread = "failed to read file '" + os.path.join(roots[0], "Mathlib.olean.private") + "'"
    if "quotes" in orders:
        return error(unread, text.count("\n"))
    mark = os.path.join("..", "ran_before")
    if "short" in orders or ("shortonce" in orders and not os.path.exists(mark)):
        with open(mark, "a", encoding="utf-8") as handle:
            handle.write("x")
        return error(unread)

    is_module, imports = header(text)
    for module in imports:
        if not found(module, roots):
            return error("unknown module prefix '" + module.split(".")[0] + "'")

    parts = [output]
    if is_module and "plain" not in orders:
        parts += [output + ".server", output + ".private"]
    for part in parts:
        with open(part, "w", encoding="utf-8") as handle:
            handle.write(source + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
