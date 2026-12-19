#!/usr/bin/env python3
"""A small project of core Lean alone, on the check profile's revision, built and packed as kits.py
packs a project; and two copies of it whose proofs Lean's kernel rejects. Linux only; meant for the
build server. Run with python3 -I.

    probe.py <dest> [<project>]

The project, Probe, has four modules:

  Probe                 the root module, which the others' names begin with (a node replays it under
                        a name of its own); it states Probe.rootFact : 2 = 2
  Probe.Basic           Probe.basicFact : 4 = 4, from Probe.Basic.Leaf
  Probe.Basic.Leaf      a leaf; it states Probe.leafFact : 4 = 4
  Probe.Main            the solution module: Probe.main, from Probe.basicFact and Probe.rootFact

and a challenge module apart (Challenge: Probe.main by sorry), which is never sent. The copies add one
lemma without the kernel (debug.skipKernelTC), a wrong proof of a true statement, in place of the
honest one: rejected-root in the root module, rejected-leaf in the leaf. Each elaborates, and the
exporter and the statement check take it (they run no kernel); only Lean's kernel, replaying the
module, rejects it. Into <dest>/probe/ go honest/, rejected-root/, rejected-leaf/ (each with
compiled.zip, manifest.json, what.txt), challenge.ndjson.zst and facts.json, as kits.py writes them.

With the name of another project of pins.env (carleson), it is built on that project's revision instead,
into <dest>/probe-<project>/: a small project whose replay needs that revision's replay profile.
"""

import hashlib
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import kits  # noqa: E402

LAKEFILE = """name = "probe"
defaultTargets = ["Probe", "Challenge"]

[[lean_lib]]
name = "Probe"
roots = ["Probe", "Probe.Main"]

[[lean_lib]]
name = "Challenge"
"""

STATEMENT = "And ((4 : Nat) = 4) ((2 : Nat) = 2)"


def unchecked(name, statement, wrong):
    """A theorem added without Lean's kernel: the statement `statement = statement`, proved by `rfl` at `wrong`."""
    return f"""open Lean in
set_option debug.skipKernelTC true in
run_meta addDecl (.thmDecl {{
  name := `{name}
  levelParams := []
  type := mkApp3 (mkConst ``Eq [Level.one]) (mkConst ``Nat) (mkNatLit {statement}) (mkNatLit {statement})
  value := mkApp2 (mkConst ``Eq.refl [Level.one]) (mkConst ``Nat) (mkNatLit {wrong})
  all := [`{name}]
}})
"""


def sources(variant, revision="PFR"):
    """The files of the project, as the variant has them, for the revision of a project of pins.env."""
    leaf = unchecked("Probe.leafFact", 4, 5) if variant == "rejected-leaf" else "theorem Probe.leafFact : (4 : Nat) = 4 := rfl\n"
    root = unchecked("Probe.rootFact", 2, 3) if variant == "rejected-root" else "theorem Probe.rootFact : (2 : Nat) = 2 := rfl\n"
    return {
        "lakefile.toml": LAKEFILE,
        "lean-toolchain": f"leanprover/lean4:v{kits.pin(revision + '_LEAN')}\n",
        "Probe/Basic/Leaf.lean": "import Lean\n\n" + leaf,
        "Probe/Basic.lean": "import Probe.Basic.Leaf\n\ntheorem Probe.basicFact : (4 : Nat) = 4 := Probe.leafFact\n",
        "Probe.lean": "import Probe.Basic\n\n" + root,
        "Probe/Main.lean": f"import Probe\n\ntheorem Probe.main : {STATEMENT} := And.intro Probe.basicFact Probe.rootFact\n",
        "Challenge.lean": f"theorem Probe.main : {STATEMENT} := sorry\n",
    }


VARIANTS = {
    "rejected-root": "Probe.rootFact, in the root module Probe, added without the kernel: `2 = 2` proved by `Eq.refl 3`",
    "rejected-leaf": "Probe.leafFact, in the leaf module Probe.Basic.Leaf, added without the kernel: `4 = 4` proved by `Eq.refl 5`",
}


def fingerprint(revision="PFR"):
    """What the project is made of: every variant's files, as one digest in the form of a commit."""
    text = json.dumps({variant: sources(variant, revision) for variant in ["honest", *VARIANTS]}, sort_keys=True)
    return hashlib.sha1(text.encode("utf-8")).hexdigest()


def pins(revision):
    """The project's pins, as pins.env gives those of another: its revision is that of the project named."""
    return {
        "PROBE_REPO": "https://github.com/OmnibusCloud/Controllers",
        "PROBE_COMMIT": fingerprint(revision),
        "PROBE_FOLDER": ".",
        "PROBE_LEAN": kits.pin(revision + "_LEAN"),
        "PROBE_LEAN_GITHASH": kits.pin(revision + "_LEAN_GITHASH"),
        "PROBE_MATHLIB": kits.pin(revision + "_MATHLIB"),
        "PROBE_BUILD": "Probe Challenge",
        "PROBE_SOLUTION": "Probe.Main",
        "PROBE_CHALLENGE": "Challenge",
        "PROBE_THEOREMS": "Probe.main",
        "PROBE_VARIANTS": ",".join(VARIANTS),
    }


kits.P.update(pins("PFR"))


class Probe(kits.Kit):
    def __init__(self, dest, project=""):
        self.revision = project.upper() or "PFR"
        kits.P.update(pins(self.revision))
        super().__init__("probe", dest)
        if project:
            self.dest = os.path.join(dest, "probe-" + project)

    def write(self, variant):
        for name, text in sources(variant, self.revision).items():
            path = os.path.join(self.project, name)
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with open(path, "w", encoding="utf-8", newline="\n") as handle:
                handle.write(text)

    def fetch(self):
        shutil.rmtree(self.work, ignore_errors=True)
        os.makedirs(self.repo)
        self.write("honest")

    def build(self):
        self.facts["build"] = self.lake(["build"] + self.build_targets)

    def trusted(self):
        return set()

    def submitted(self):
        return [self.project]

    def compiled(self):
        # The challenge module is the trusted side's, and is never sent.
        return {module: files for module, files in super().compiled().items() if module != kits.pin("PROBE_CHALLENGE")}

    def variants(self):
        for variant, what in VARIANTS.items():
            self.write(variant)
            print(f"--- probe {variant}: {what}", flush=True)
            facts = {"what": what, "build": self.lake(["build"] + self.build_targets)}
            facts.update(self.pack(variant))
            with open(os.path.join(self.dest, variant, "what.txt"), "w", encoding="utf-8", newline="\n") as handle:
                handle.write(what + "\n")
            self.facts[variant] = facts
        self.write("honest")


def main():
    if len(sys.argv) not in (2, 3):
        print(__doc__, file=sys.stderr)
        return 64

    kit = Probe(os.path.abspath(sys.argv[1]), *sys.argv[2:])
    if kit.kept():
        print(f"{os.path.basename(kit.dest)}: there whole for its pins", flush=True)
        return 0

    shutil.rmtree(kit.dest, ignore_errors=True)
    os.makedirs(kit.dest)
    kit.fetch()
    kit.build()
    kit.facts["honest"] = kit.pack("honest")
    kit.facts["challenge"] = kit.challenge()
    kit.variants()
    kit.save()
    print(json.dumps({key: value for key, value in kit.facts.items() if key != "pins"}, indent=1), flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
