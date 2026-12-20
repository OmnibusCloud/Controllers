"""A stand-in of leanchecker for the tests of a replay, run by the machine's Python.

Arguments: the folder it logs to, then the module it is asked for. Like leanchecker, it replays
every module of its search path (LEAN_PATH, then the toolchain's own library under LEAN_SYSROOT)
whose name is the module's or begins with the module's name and a dot. Replaying a module here is
reading its .olean, which holds the name of the module it was made for, and writing that name
into a file of its own in the log's folder (processes that run at once never share a file); an
.olean that holds "reject:" before the name is rejected as the kernel rejects a declaration, and
one that holds "unreadable" cannot be loaded. A file "short" in the log's folder stands for a machine
short of memory: while it holds a number above 0 the checker takes one off it, says that it could not
read a file of the library and ends with 1, whatever it was asked for.
"""

import os
import sys
import uuid


def modules(roots):
    found = {}
    for root in roots:
        if not root or not os.path.isdir(root):
            continue
        for folder, _, names in os.walk(root):
            for name in names:
                if not name.endswith(".olean"):
                    continue
                relative = os.path.relpath(os.path.join(folder, name), root)[: -len(".olean")]
                module = relative.replace(os.sep, ".").replace("/", ".")
                found.setdefault(module, os.path.join(folder, name))
    return found


def main():
    log, target = sys.argv[1], sys.argv[2]
    roots = os.environ.get("LEAN_PATH", "").split(os.pathsep)
    short = os.path.join(log, "short")
    if os.path.isfile(short):
        with open(short, "r", encoding="utf-8") as handle:
            left = int(handle.read())
        if left > 0:
            with open(short, "w", encoding="utf-8") as handle:
                handle.write(str(left - 1))
            sys.stderr.write("uncaught exception: failed to read file '" + os.path.join(roots[0], "Lib", "Algebra.olean.private") + "'\n")
            return 1

    roots.append(os.path.join(os.environ.get("LEAN_SYSROOT", ""), "lib", "lean"))
    found = modules(roots)
    chosen = sorted(module for module in found if module == target or module.startswith(target + "."))
    if not chosen:
        sys.stderr.write("uncaught exception: unknown module prefix '" + target.split(".")[0] + "'\n")
        return 1

    for module in chosen:
        with open(found[module], "r", encoding="utf-8") as olean:
            content = olean.read().strip()
        if content == "unreadable":
            sys.stderr.write("leanchecker found a problem in " + target + "\n")
            sys.stderr.write("uncaught exception: failed to read file '" + found[module] + "', invalid header\n")
            return 1
        rejected = content.startswith("reject:")
        name = content[len("reject:"):] if rejected else content
        os.makedirs(log, exist_ok=True)
        with open(os.path.join(log, uuid.uuid4().hex), "w", encoding="utf-8") as written:
            written.write(name)
        if rejected:
            sys.stderr.write("leanchecker found a problem in " + module + "\n")
            sys.stderr.write("uncaught exception: while replaying declaration '" + module + ".foo':\n")
            sys.stderr.write("(kernel) declaration type mismatch, '" + module + ".foo' has type\n  True\nbut it is expected to have type\n  False\n")
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
