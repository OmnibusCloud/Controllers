#!/usr/bin/env python3
"""A reader's re-check of a Proof certificate, alone, from an empty folder. Run with python3 -I; standard library only.

    reader.py <certificate.json> <challenge.json> <project blob> <empty folder> [--log <file>] [--hold]
    reader.py --commands <certificate.json> ...    (only the commands held to the recipe)

It uses nothing of the controller: only the certificate, the challenge document and the project's blob it names, and
the network for the official sources its recipe names (Lean's releases, Mathlib's repository and cache). Before it
runs anything it holds the certificate to itself:

  - recheck.commands are exactly the lines derived from recheck.recipe, by the rule the certificate states;
  - the challenge document is the one the certificate names (its SHA-256), its modules the certificate's, and each
    module the recipe writes is that module's text;
  - the project blob is the one the certificate names;
  - on this platform the recipe checks every toolchain archive, the blob, the solution's export, every module and the
    challenge's export against the certificate's digests, and checks every digest a step reads before the step.

Then it puts the blob into the folder under the name the recipe checks it by and runs the recipe's steps for this
platform one by one, each as its line, in sh, from the folder. A step that checks files is held to its digests here
too. A step that repeats a verification of the certificate (the comparator, nanoda) is held to that verification's
ending: the same exit code, so the same outcome. Any other step must end with 0. Each step's seconds, and at the end
the folder's bytes and what the run added to the user's cache, are written to the log.

With --hold it holds the certificate and its inputs and runs nothing.

Exit 0: the reader's run ends as the certificate says. Exit 1: it does not, or a step failed (the log says which).
"""

import hashlib
import json
import os
import platform
import re
import shutil
import subprocess
import sys
import tempfile
import time

PLAIN = set("._-/=:@+,")
NAME = re.compile(r"[A-Za-z_][A-Za-z0-9_]*")
PATTERNS = {"linux-x64": "Linux-x86_64", "osx-arm64": "Darwin-arm64", "win-x64": "MINGW*-x86_64|MSYS*-x86_64"}
CHECK_LINES = "printf '%s  %s\\n'"
BUFFER = 1 << 20


class Refused(Exception):
    """The certificate, its inputs or a step do not hold."""


def quoted(value):
    """A value as the shell reads it back: as it is when it is a plain word, else between single quotes."""
    if value and all((character.isascii() and character.isalnum()) or character in PLAIN for character in value):
        return value
    return "'" + (value or "").replace("'", "'\\''") + "'"


def line_of(step):
    """The line of a POSIX shell a step is printed as; None when it names a platform or a variable no line can name."""
    line = ""
    checks = step.get("checks") or []
    if checks:
        line += CHECK_LINES
        for check in checks:
            line += " " + quoted(check["sha256"]) + " " + quoted(check["path"])
        line += " | "
    for variable in step.get("environment") or []:
        if not NAME.fullmatch(variable["name"] or ""):
            return None
        line += variable["name"] + "=" + quoted(variable["value"]) + " "
    line += " ".join(quoted(word) for word in [step["program"]] + list(step.get("arguments") or []))
    if step.get("output") is not None:
        line += " > " + quoted(step["output"])
    command = "( cd " + quoted(step["folder"]) + " && " + line + " )" if step.get("folder") is not None else line
    platforms = step.get("platforms") or []
    if not platforms:
        return command
    if any(name not in PATTERNS for name in platforms):
        return None
    return 'case "$(uname -s)-$(uname -m)" in ' + "|".join(PATTERNS[name] for name in platforms) + ") " + command + " ;; esac"


def this_platform():
    system, machine = platform.system(), platform.machine().lower()
    if system == "Linux" and machine in ("x86_64", "amd64"):
        return "linux-x64"
    if system == "Darwin" and machine == "arm64":
        return "osx-arm64"
    if (system == "Windows" or system.startswith(("MINGW", "MSYS", "CYGWIN"))) and machine in ("x86_64", "amd64"):
        return "win-x64"
    raise Refused(f"no platform of the certificate's is this one: {system} {machine}")


def for_platform(step, name):
    platforms = step.get("platforms") or []
    return not platforms or name in platforms


def sha256_of(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        while True:
            chunk = handle.read(BUFFER)
            if not chunk:
                break
            digest.update(chunk)
    return digest.hexdigest()


def bytes_below(folder):
    total = 0
    for root, folders, files in os.walk(folder):
        for name in files:
            path = os.path.join(root, name)
            if not os.path.islink(path):
                try:
                    total += os.lstat(path).st_size
                except OSError:
                    pass
    return total


def cache_folder():
    base = os.environ.get("XDG_CACHE_HOME") or os.path.join(os.path.expanduser("~"), ".cache")
    return base


def gb(count):
    return f"{count / 1e9:.1f} GB"


class Reader:
    def __init__(self, certificate_path, challenge_path, blob_path, folder, log):
        with open(certificate_path, "rb") as handle:
            self.certificate = json.loads(handle.read().decode("utf-8"))
        with open(challenge_path, "rb") as handle:
            self.challenge_bytes = handle.read()
        self.challenge = json.loads(self.challenge_bytes.decode("utf-8"))
        self.blob_path = blob_path
        self.folder = os.path.abspath(folder)
        self.log_handle = log
        self.platform = this_platform()
        self.recipe = (self.certificate.get("recheck") or {}).get("recipe")
        self.timings = []

    def log(self, text):
        stamp = time.strftime("%H:%M:%S", time.gmtime())
        message = f"== {stamp} {text}"
        print(message, flush=True)
        if self.log_handle is not None:
            self.log_handle.write(message + "\n")
            self.log_handle.flush()

    # The certificate held to itself, before anything runs.

    def hold(self):
        certificate = self.certificate
        count = hold_commands(certificate)
        self.log(f"the {count} commands are the lines derived from the recipe")

        claim = certificate["claim"]["challenge"]
        document = hashlib.sha256(self.challenge_bytes).hexdigest()
        if document != claim["sha256"]:
            raise Refused(f"the challenge document hashes to {document}, not the certificate's {claim['sha256']}")
        modules = [(module["name"], module["text"]) for module in self.challenge.get("modules") or []]
        if [name for name, _ in modules] != [module["name"] for module in claim["modules"]]:
            raise Refused("the challenge document's modules are not the certificate's")
        texts = {}
        for (name, text), stated in zip(modules, claim["modules"]):
            digest = hashlib.sha256(text.encode("utf-8")).hexdigest()
            if digest != stated["sha256"] or text != stated["text"]:
                raise Refused(f"the challenge's module {name} is not the certificate's")
            texts["challenge/" + name.replace(".", "/") + ".lean"] = text
        for step in self.recipe:
            if step.get("output") in texts and (step.get("arguments") or [None, None])[1:] != [texts[step["output"]]]:
                raise Refused(f"the recipe writes {step['output']} with another text than the challenge document's")
        missing = set(texts) - {step.get("output") for step in self.recipe}
        if missing:
            raise Refused(f"the recipe writes no file of the module(s) {sorted(missing)}")
        self.log(f"the challenge document is the certificate's ({document[:8]}), {len(modules)} module(s)")

        inputs = certificate["inputs"]
        blob = inputs["compiled"]["blob_sha256"] if inputs["form"] == "compiled" else inputs["export"]["blob_sha256"]
        given = sha256_of(self.blob_path)
        if given != blob:
            raise Refused(f"the project blob hashes to {given}, not the certificate's {blob}")
        self.blob_digest = blob

        checks = {}
        for step in self.recipe:
            if for_platform(step, self.platform):
                for check in step.get("checks") or []:
                    checks.setdefault(check["sha256"], set()).add(check["path"])
        required = {"the project blob": blob, "the solution's export": inputs["export"]["sha256"] if inputs.get("export") else None,
                    "the challenge's export": claim.get("export_sha256")}
        for module in claim["modules"]:
            required[f"the module {module['name']}"] = module["sha256"]
        for toolchain in certificate["recheck"]["toolchains"]:
            if toolchain["platform"] == self.platform:
                required[f"the toolchain {toolchain['lean']}"] = toolchain["sha256"]
        for what, digest in required.items():
            if digest is None or digest not in checks:
                raise Refused(f"on {self.platform} the recipe does not check {what} against the certificate's digest")

        checked = set()
        for index, step in enumerate(self.recipe):
            if not for_platform(step, self.platform):
                continue
            for digest in step.get("inputs") or []:
                if digest not in checked:
                    raise Refused(f"on {self.platform} recipe[{index}] reads {digest[:8]} before a step checked it")
            checked.update(check["sha256"] for check in step.get("checks") or [])

        named = sorted(checks[blob])
        if len(named) != 1 or "/" in named[0]:
            raise Refused("the recipe checks the project blob under more than one name, or in a folder")
        self.blob_name = named[0]
        self.log(f"the project blob is the certificate's ({blob[:8]}), checked as {self.blob_name}; every digest a step reads is checked before it")

    # The recipe, run.

    def run(self):
        if os.path.isdir(self.folder) and os.listdir(self.folder):
            raise Refused(f"the folder is not empty: {self.folder}")
        os.makedirs(self.folder, exist_ok=True)
        cache = cache_folder()
        cache_before = bytes_below(cache) if os.path.isdir(cache) else 0
        shutil.copyfile(self.blob_path, os.path.join(self.folder, self.blob_name))

        verifications = {item["verification"]: item for item in (self.certificate["stages"]["full"].get("verifications") or [])}
        started = time.monotonic()
        scripts = tempfile.mkdtemp(prefix="proof-reader-")
        ends = {}
        try:
            for index, step in enumerate(self.recipe):
                if not for_platform(step, self.platform):
                    continue
                line = line_of(step)
                shown = line if len(line) <= 200 else line[:200] + " ..."
                self.log(f"step {index} [{phase(step)}]: {shown}")
                script = os.path.join(scripts, f"step-{index}.sh")
                with open(script, "w", encoding="utf-8", newline="\n") as handle:
                    handle.write(line + "\n")
                clock = time.monotonic()
                code = subprocess.call(["sh", script], cwd=self.folder, stdin=subprocess.DEVNULL)
                seconds = time.monotonic() - clock
                self.timings.append((index, phase(step), seconds))
                self.log(f"step {index} ended with {code} in {seconds:.1f} s")

                word = step.get("verification")
                if word is not None:
                    ends[word] = code
                    continue
                if code != 0:
                    raise Refused(f"step {index} ({step['program']}) ended with {code}")
                for check in step.get("checks") or []:
                    path = os.path.join(self.folder, step.get("folder") or "", check["path"])
                    got = sha256_of(path)
                    if got != check["sha256"]:
                        raise Refused(f"{check['path']} hashes to {got}, not {check['sha256']}")
        finally:
            shutil.rmtree(scripts, ignore_errors=True)

        total = time.monotonic() - started
        disk = bytes_below(self.folder)
        cache_after = bytes_below(cache) if os.path.isdir(cache) else 0
        by_phase = {}
        for _, name, seconds in self.timings:
            by_phase[name] = by_phase.get(name, 0.0) + seconds
        self.log("seconds by phase: " + ", ".join(f"{name} {seconds:.0f} s" for name, seconds in by_phase.items()))
        self.log(f"total {total:.0f} s ({total / 60:.1f} min); the folder {gb(disk)}; the user's cache grew by {gb(max(0, cache_after - cache_before))}")

        failed = False
        for word, code in ends.items():
            stated = verifications.get(word)
            ending = stated.get("ending") if stated else None
            if ending is None or ending.get("exit_code") is None:
                self.log(f"{word}: the reader's run ended with {code}; the certificate states no ending of it")
                continue
            outcome = stated.get("outcome")
            agrees = code == ending["exit_code"] and ((code == 0) == (outcome == "accepted"))
            self.log(f"{word}: the reader's run ended with {code}; the certificate's ended with {ending['exit_code']} ({outcome}): {'the same' if agrees else 'NOT the same'}")
            failed = failed or not agrees
        if "compare" not in ends:
            raise Refused("no step of this platform repeats compare")
        if failed:
            raise Refused("the reader's run does not end as the certificate says")
        self.log(f"the reader's run ends as the certificate says: {self.certificate['outcome']}")


def hold_commands(certificate):
    """Holds a certificate's commands to the lines derived from its recipe; returns their count."""
    if certificate.get("schema") != "proof-certificate/1":
        raise Refused("the certificate is no proof-certificate/1")
    recipe = (certificate.get("recheck") or {}).get("recipe")
    if recipe is None:
        raise Refused("the certificate has no recipe: a fast-only certificate, or one whose compare did not complete")
    commands = certificate["recheck"].get("commands") or []
    derived = [line_of(step) for step in recipe]
    if len(commands) != len(derived):
        raise Refused(f"recheck.commands has {len(commands)} lines and the recipe {len(derived)} steps")
    for index, (command, line) in enumerate(zip(commands, derived)):
        if line is None:
            raise Refused(f"recipe[{index}] names a platform or a variable no line can name")
        if command != line:
            raise Refused(f"recheck.commands[{index}] is not the line derived from recipe[{index}]")
    return len(commands)


def phase(step):
    """What part of the re-check a step is, for the log."""
    arguments = step.get("arguments") or []
    paths = [check["path"] for check in step.get("checks") or []]
    if step.get("verification") == "compare":
        return "comparator"
    if step.get("verification") == "kernel":
        return "nanoda"
    if step.get("output") in ("comparator.json", "nanoda_config.json"):
        return "configurations"
    if step["program"] == "git" or arguments[:3] == ["exe", "cache", "get"]:
        return "mathlib"
    if step.get("folder") == "challenge" or str(step.get("output") or "").startswith(("challenge", "../challenge")) or "challenge" in arguments \
            or any(path.startswith("challenge") for path in paths):
        return "challenge"
    if step["program"] in ("curl", "tar") or any(argument.startswith("lean-") for argument in arguments) or any(path.startswith("lean-") for path in paths):
        return "toolchains"
    return "export"


def main(arguments):
    if arguments[:1] == ["--commands"]:
        # Only the certificates' commands, held to their recipes: no input, nothing run.
        try:
            for path in arguments[1:]:
                with open(path, "rb") as handle:
                    count = hold_commands(json.loads(handle.read().decode("utf-8")))
                print(f"{path}: the {count} commands are the lines derived from the recipe")
            return 0
        except Refused as refused:
            print(f"== the commands do not hold: {refused}")
            return 1

    hold_only = "--hold" in arguments
    if hold_only:
        arguments.remove("--hold")
    log_path = None
    if "--log" in arguments:
        at = arguments.index("--log")
        log_path = arguments[at + 1]
        del arguments[at:at + 2]
    if len(arguments) != 4:
        print(__doc__, file=sys.stderr)
        return 2
    log = open(log_path, "a", encoding="utf-8") if log_path else None
    reader = None
    try:
        reader = Reader(*arguments, log)
        reader.log(f"a reader's re-check on {reader.platform}: {arguments[0]}")
        reader.hold()
        if not hold_only:
            reader.run()
        return 0
    except Refused as refused:
        message = f"== the re-check fails: {refused}"
        print(message, flush=True)
        if log is not None:
            log.write(message + "\n")
        return 1
    finally:
        if log is not None:
            log.close()


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
