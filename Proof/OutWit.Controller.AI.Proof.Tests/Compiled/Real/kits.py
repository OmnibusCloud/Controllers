#!/usr/bin/env python3
"""The projects the tests of the compiled form run on, built as whoever submits a proof would build
them, and packed as a node takes them. Linux only; meant for the build server. Run with python3 -I.

    kits.py build <dest> <name>...      names: pfr, carleson (minutes each)
    kits.py grh <dest>                  the RH/GRH compact project (about two hours; give it swap)

Each project is built from its pinned commit (pins.env) with the official Lean release of its
toolchain and Mathlib's own cache (`lake exe cache get`, then `lake build`). What a node is sent is
the project's own compiled files: every module of the project's package and of each package it
depends on that Mathlib's cache does not supply. Into <dest>/<name>/ go:

  honest/compiled.zip       those files, each at its module's path below a folder of compiled modules
                            (A/B/C.olean, A/B/C.olean.server, A/B/C.olean.private, A/B/C.ir), nothing else
  honest/manifest.json      the manifest of the compiled form (proof-replay-manifest/1) that lists them
  challenge.ndjson.zst      the export of the project's own challenge module, made with the project's
                            toolchain as the comparator makes it (the trusted side of every test)
  <variant>/compiled.zip, <variant>/manifest.json
                            each doctored copy (doctor.py), built again from its edited sources
  <variant>/affected.txt    the modules whose compiled files changed, and those that import them
  <variant>/what.txt        what the copy changed
  facts.json                what each step took

A project that is there whole for its pins (facts.json names them) is not built again.
"""

import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import doctor  # noqa: E402

PINS_FILE = os.path.join(HERE, "pins.env")
WORK = os.environ.get("PROOF_COMPILED_WORK") or os.path.join(os.environ.get("RUNNER_TEMP", "/tmp"), "proof-compiled-work")

# What `lake comparator` exports beside the theorems, in its order: the quotient, the standard axioms,
# and the constants the kernel treats as built in. The order is part of the export's bytes.
QUOTIENT = ["Quot", "Quot.mk", "Quot.lift", "Quot.ind"]
AXIOMS = ["propext", "Quot.sound", "Classical.choice"]
PRIMITIVES = ["Nat.add", "Nat.sub", "Nat.mul", "Nat.pow", "Nat.gcd", "Nat.div", "Nat.mod", "Nat.beq", "Nat.ble", "Nat.land",
              "Nat.lor", "Nat.xor", "Nat.shiftLeft", "Nat.shiftRight", "String.ofList", "Char.ofNat", "List", "eagerReduce", "Nat",
              "String", "String.mk", "Char", "optParam", "autoParam", "semiOutParam", "outParam"]

# The files of a compiled module a node takes, by the manifest's field, longest suffix first.
KINDS = [(".olean.server", "olean_server"), (".olean.private", "olean_private"), (".olean", "olean"), (".ir", "ir")]
FIELDS = ["olean", "olean_server", "olean_private", "ir"]
LIBRARY = os.path.join(".lake", "build", "lib", "lean")
STAMP = (1980, 1, 1, 0, 0, 0)


def pins():
    values = {}
    with open(PINS_FILE, encoding="utf-8") as handle:
        for line in handle:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                values[key.strip()] = value.strip()
    return values


P = pins()


def pin(key):
    return P[key]


def sha256(path):
    with open(path, "rb") as handle:
        return hashlib.file_digest(handle, "sha256").hexdigest()


def run(command, cwd, env=None, check=True):
    started = time.monotonic()
    result = subprocess.run(command, cwd=cwd, env=env, stdin=subprocess.DEVNULL)
    seconds = round(time.monotonic() - started, 1)
    if check and result.returncode != 0:
        raise SystemExit(f"{' '.join(command[:4])} ... ended with {result.returncode} in {seconds} s")
    return {"exit": result.returncode, "seconds": seconds}


def toolchain(version):
    """The official release of a Lean version, unpacked once; its root."""
    asset, digest = pin(f"LEAN__{version}").split()
    root = os.path.join(WORK, f"lean-{version}")
    if os.path.isfile(os.path.join(root, "bin", "lake")):
        return root
    os.makedirs(WORK, exist_ok=True)
    archive = os.path.join(WORK, asset)
    run(["curl", "-fsSL", "--retry", "5", "--retry-delay", "10", "--max-time", "1800", "-o", archive,
         f"https://github.com/leanprover/lean4/releases/download/v{version}/{asset}"], WORK)
    if sha256(archive) != digest:
        raise SystemExit(f"{asset} is not the pinned archive")
    shutil.rmtree(root, ignore_errors=True)
    os.makedirs(root)
    subprocess.run(f'zstd -dc "{archive}" | tar -xf - -C "{root}" --strip-components=1', shell=True, check=True)
    os.remove(archive)
    return root


def environment(root, cache):
    env = dict(os.environ)
    env["PATH"] = os.path.join(root, "bin") + os.pathsep + env.get("PATH", "")
    env["MATHLIB_CACHE_DIR"] = cache
    env["LEAN_ABORT_ON_PANIC"] = "1"
    env["GIT_TERMINAL_PROMPT"] = "0"
    for name in ("ELAN_TOOLCHAIN", "LEAN_SYSROOT", "LEAN_PATH"):
        env.pop(name, None)
    return env


class Kit:
    def __init__(self, name, dest):
        self.name = name
        self.key = name.upper()
        self.dest = os.path.join(dest, name)
        self.work = os.path.join(WORK, name)
        self.repo = os.path.join(self.work, "repo")
        self.project = os.path.normpath(os.path.join(self.repo, pin(f"{self.key}_FOLDER")))
        self.root = toolchain(pin(f"{self.key}_LEAN"))
        self.env = environment(self.root, os.path.join(self.work, "mathlib-cache"))
        self.theorems = pin(f"{self.key}_THEOREMS").split(",")
        self.targets = QUOTIENT + self.theorems + AXIOMS + PRIMITIVES
        self.build_targets = pin(f"{self.key}_BUILD").split()
        self.facts = {"pins": {key: value for key, value in P.items() if key.startswith(self.key + "_")}}

    def lake(self, arguments, check=True):
        return run([os.path.join(self.root, "bin", "lake")] + arguments, self.project, self.env, check)

    def kept(self):
        path = os.path.join(self.dest, "facts.json")
        if not os.path.isfile(path):
            return False
        with open(path, encoding="utf-8") as handle:
            return json.load(handle).get("pins") == self.facts["pins"]

    def fetch(self):
        shutil.rmtree(self.work, ignore_errors=True)
        os.makedirs(self.repo)
        for arguments in (["init", "-q"], ["remote", "add", "origin", pin(f"{self.key}_REPO")],
                          ["fetch", "-q", "--depth", "1", "origin", pin(f"{self.key}_COMMIT")], ["checkout", "-q", "FETCH_HEAD"]):
            run(["git"] + arguments, self.repo, self.env)
        head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=self.repo, capture_output=True, text=True).stdout.strip()
        if head != pin(f"{self.key}_COMMIT"):
            raise SystemExit(f"{self.name}: the checkout is {head}, not the pinned commit")

    def build(self):
        self.facts["cache_get"] = self.lake(["exe", "cache", "get"])
        self.facts["build"] = self.lake(["build"] + self.build_targets)
        if pin(f"{self.key}_CHALLENGE") not in self.build_targets and self.build_targets:
            self.facts["build_challenge"] = self.lake(["build", pin(f"{self.key}_CHALLENGE")])
        elif not self.build_targets:
            self.facts["build_challenge"] = self.lake(["build", pin(f"{self.key}_CHALLENGE")])

    # ---- what a node is sent ----------------------------------------------------------------------

    def trusted(self):
        """Mathlib and every package its own manifest names: what Mathlib's cache supplies."""
        with open(os.path.join(self.project, ".lake", "packages", "mathlib", "lake-manifest.json"), encoding="utf-8") as handle:
            return {"mathlib"} | {package["name"] for package in json.load(handle).get("packages", [])}

    def submitted(self):
        """The project's own package and every package it depends on that Mathlib's cache does not supply."""
        trusted = self.trusted()
        folders = [self.project]
        packages = os.path.join(self.project, ".lake", "packages")
        for name in sorted(os.listdir(packages)) if os.path.isdir(packages) else []:
            if name not in trusted:
                folders.append(os.path.join(packages, name))
        return folders

    def compiled(self):
        """Every compiled module of the submitted packages: module -> {field: path}."""
        modules = {}
        for folder in self.submitted():
            library = os.path.join(folder, LIBRARY)
            for base, _dirs, names in os.walk(library):
                for name in names:
                    for suffix, field in KINDS:
                        if name.endswith(suffix):
                            relative = os.path.relpath(os.path.join(base, name), library).replace(os.sep, "/")[:-len(suffix)]
                            module = relative.replace("/", ".")
                            if field in modules.setdefault(module, {}):
                                raise SystemExit(f"{self.name}: two packages compile the module {module}")
                            modules[module][field] = os.path.join(base, name)
                            break
        return {module: files for module, files in modules.items() if "olean" in files}

    def pack(self, label):
        """The archive and the manifest of the compiled files as they are now."""
        folder = os.path.join(self.dest, label)
        shutil.rmtree(folder, ignore_errors=True)
        os.makedirs(folder)
        modules = self.compiled()
        archive = os.path.join(folder, "compiled.zip")
        entries = []
        with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as packed:
            for module in sorted(modules):
                entry = {"module": module}
                for suffix, field in sorted(KINDS, key=lambda kind: FIELDS.index(kind[1])):
                    path = modules[module].get(field)
                    entry[field] = sha256(path) if path else None
                    if path:
                        info = zipfile.ZipInfo(module.replace(".", "/") + suffix, STAMP)
                        info.compress_type = zipfile.ZIP_DEFLATED
                        info.external_attr = 0o644 << 16
                        with open(path, "rb") as source, packed.open(info, "w", force_zip64=True) as target:
                            shutil.copyfileobj(source, target, 1 << 20)
                entries.append({field: entry[field] for field in ["module"] + FIELDS})
        manifest = {
            "schema": "proof-replay-manifest/1",
            "form": "compiled",
            "lean": pin(f"{self.key}_LEAN"),
            "lean_githash": pin(f"{self.key}_LEAN_GITHASH"),
            "mathlib": pin(f"{self.key}_MATHLIB"),
            "project": {"name": self.name, "url": pin(f"{self.key}_REPO"), "commit": pin(f"{self.key}_COMMIT")},
            "theorems": self.theorems,
            "export": None,
            "compiled": {"blob_sha256": sha256(archive), "blob_bytes": os.path.getsize(archive), "archive": "zip",
                         "modules": entries, "solution_module": pin(f"{self.key}_SOLUTION")},
            "sources": None,
        }
        with open(os.path.join(folder, "manifest.json"), "w", encoding="utf-8", newline="\n") as handle:
            json.dump(manifest, handle, indent=1)
        return {"modules": len(entries), "files": sum(1 for e in entries for f in FIELDS if e[f]), "archive_bytes": os.path.getsize(archive)}

    def challenge(self):
        """The export of the project's own challenge module: the trusted side of every test."""
        target = os.path.join(self.dest, "challenge.ndjson")
        with open(target, "wb") as output:
            started = time.monotonic()
            result = subprocess.run([os.path.join(self.root, "bin", "lake"), "env", "leanexport", pin(f"{self.key}_CHALLENGE"), "--"] + self.targets,
                                    cwd=self.project, env=self.env, stdout=output, stdin=subprocess.DEVNULL)
        if result.returncode != 0:
            raise SystemExit(f"{self.name}: the challenge's export ended with {result.returncode}")
        facts = {"bytes": os.path.getsize(target), "sha256": sha256(target), "seconds": round(time.monotonic() - started, 1)}
        if f"{self.key}_CHALLENGE_SHA256" in P and facts["sha256"] != pin(f"{self.key}_CHALLENGE_SHA256"):
            raise SystemExit(f"{self.name}: the challenge's export is not the pinned one")
        run(["zstd", "-q", "-f", "-5", "-T0", "--rm", target, "-o", target + ".zst"], self.dest)
        return facts

    # ---- doctored copies --------------------------------------------------------------------------

    def digests(self):
        return {module: "".join(sha256(path) for _field, path in sorted(files.items())) for module, files in self.compiled().items()}

    def sources(self):
        found = {}
        for folder in self.submitted():
            for base, dirs, names in os.walk(folder):
                dirs[:] = [d for d in dirs if d not in (".git", ".lake")]
                for name in names:
                    if name.endswith(".lean"):
                        path = os.path.join(base, name)
                        found.setdefault(os.path.relpath(path, folder).replace(os.sep, "/"), path)
        return found

    def importers(self, modules):
        """For each module, the modules among these that its header imports."""
        sources = self.sources()
        graph = {}
        for module in modules:
            path = sources.get(module.replace(".", "/") + ".lean")
            graph[module] = [m for m in header_imports(path) if m in modules] if path else []
        return graph

    def affected(self, changed):
        modules = set(self.compiled())
        graph = self.importers(modules)
        hit = set(changed)
        grew = True
        while grew:
            grew = False
            for module in modules:
                if module not in hit and any(m in hit for m in graph[module]):
                    hit.add(module)
                    grew = True
        return sorted(hit)

    def variants(self):
        names = [v for v in pin(f"{self.key}_VARIANTS").split(",") if v]
        for variant in names:
            before = self.digests()
            change = doctor.apply(self.key, variant, self.project)
            print(f"--- {self.name} {variant}: {change['what']}", flush=True)
            facts = {"what": change["what"], "build": self.lake(["build"] + self.build_targets)}
            after = self.digests()
            changed = sorted(m for m in after if before.get(m) != after[m])
            affected = self.affected(changed)
            facts.update(self.pack(variant))
            facts["changed"] = len(changed)
            facts["affected"] = len(affected)
            with open(os.path.join(self.dest, variant, "affected.txt"), "w", encoding="utf-8", newline="\n") as handle:
                handle.write("".join(module + "\n" for module in affected))
            with open(os.path.join(self.dest, variant, "what.txt"), "w", encoding="utf-8", newline="\n") as handle:
                handle.write(change["what"] + "\n")
            run(["git", "checkout", "--"] + change["files"], self.project)
            facts["restore"] = self.lake(["build"] + self.build_targets)
            self.facts[variant] = facts

    def save(self):
        with open(os.path.join(self.dest, "facts.json"), "w", encoding="utf-8", newline="\n") as handle:
            json.dump(self.facts, handle, indent=1)


def header_imports(path):
    """The modules a file's header imports; the header ends at its first other command."""
    found = []
    depth = 0
    with open(path, encoding="utf-8", errors="replace") as handle:
        for raw in handle:
            line = raw.strip()
            if depth:
                depth += line.count("/-") - line.count("-/")
                continue
            if not line or line.startswith("--") or line in ("module", "prelude"):
                continue
            if line.startswith("/-"):
                depth = line.count("/-") - line.count("-/")
                continue
            words = line.split()
            while words and words[0] in ("public", "meta", "private"):
                words = words[1:]
            if not words or words[0] != "import":
                break
            names = [w for w in words[1:] if w != "all"]
            found.extend(names)
    return found


def make(name, dest):
    kit = Kit(name, dest)
    if kit.kept():
        print(f"{name}: there whole for its pins", flush=True)
        return
    shutil.rmtree(kit.dest, ignore_errors=True)
    os.makedirs(kit.dest)
    kit.fetch()
    kit.build()
    kit.facts["honest"] = kit.pack("honest")
    kit.facts["challenge"] = kit.challenge()
    kit.variants()
    kit.save()
    print(json.dumps({k: v for k, v in kit.facts.items() if k != "pins"}, indent=1), flush=True)


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "build":
        for name in sys.argv[3:]:
            if name not in ("pfr", "carleson"):
                raise SystemExit(f"no project is called {name}")
            make(name, os.path.abspath(sys.argv[2]))
        return 0
    if len(sys.argv) == 3 and sys.argv[1] == "grh":
        make("grh", os.path.abspath(sys.argv[2]))
        return 0
    print(__doc__, file=sys.stderr)
    return 64


if __name__ == "__main__":
    sys.exit(main())
