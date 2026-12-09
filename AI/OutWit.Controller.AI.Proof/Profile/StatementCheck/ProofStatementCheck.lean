module

public import Init.System.IO
import all Lake.CLI.Check
import Lean.Data.Json

/-!
# The comparator's statement check and axiom audit, without its kernels

`proofstatementcheck --config <comparator.json> --challenge-from-export <file>
  --solution-from-export <file>`

Runs the part of `lake comparator` that comes before its kernels, and nothing else: the toolchain's
own `Lake.Check.verifyMatch.verifyCompare` (`Lake/CLI/Check.lean`). That function reads both exports
with `LeanExport.parseStream`, then calls `compareAt` (every named theorem has the challenge's kind,
name, universe parameters and type, and every constant the statements use, followed through types and
values, is the same in both exports) and `checkAxioms` (no axiom outside `permitted_axioms` in the
closure of the theorems). `lake comparator` runs exactly this, then its kernels.

This file reads the configuration as `lake comparator` reads it (the same `Lake.Check.Config`, its
fields taken the same way) and makes that one call. It never starts a kernel: it does not call
`runKernels`, and the context it passes names no program (every tool path is empty), so nothing
could be started from it. When the check passes it also lists the axioms the solution's export
refers to, by the toolchain's own `Lake.Check.usedAxioms`, which reads the export once more.

It prints one line of JSON and exits 0 when the check passes, 1 when the comparator refuses (its
message in `message`), and 2 when it could not run (the comparator's own code 2 for the same causes).
-/

open Lean

namespace ProofStatementCheck

/-- The command line: the configuration and the two exports. -/
structure Args where
  config : String := "comparator.json"
  challenge : Option String := none
  solution : Option String := none

/-- Reads the command line; an argument it does not know is an error. -/
partial def parseArgs : List String → Args → Except String Args
  | [], a => .ok a
  | "--config" :: v :: rest, a => parseArgs rest { a with config := v }
  | "--challenge-from-export" :: v :: rest, a => parseArgs rest { a with challenge := some v }
  | "--solution-from-export" :: v :: rest, a => parseArgs rest { a with solution := some v }
  | x :: _, _ => .error s!"unexpected argument {x}"

/-- Writes one line of JSON on standard output. -/
def emit (fields : List (String × Json)) : IO Unit :=
  IO.println (Json.mkObj fields).compress

/-- The first 2000 characters of a message: a message names constants, and a name can be long. -/
def clip (s : String) : String :=
  (s.toList.take 2000).foldl (fun acc c => acc.push c) ""

/-- What every line says of the program and of the toolchain it was built with. -/
def common : List (String × Json) := [
  ("tool", Json.str "proofstatementcheck"),
  ("function", Json.str "Lake.Check.verifyMatch.verifyCompare"),
  ("lean", Json.str Lean.versionString),
  ("lean_githash", Json.str Lean.githash),
  ("kernel", Json.str "not_run")]

/-- The line of a run that could not judge: exit 2. -/
def cannotRun (msg : String) : IO UInt32 := do
  emit (common ++ [("verdict", Json.str "could_not_run"), ("message", Json.str (clip msg))])
  return 2

/-- A file argument as the comparator takes one: it must exist and must not be a folder. -/
def fileArg (flag : String) (value? : Option String) : IO (Except String System.FilePath) := do
  let some value := value? | return .error s!"{flag} is required"
  let path : System.FilePath := ⟨value⟩
  unless ← path.pathExists do
    return .error s!"{flag}: '{path}' does not exist"
  if ← path.isDir then
    return .error s!"{flag}: '{path}' is a directory"
  return .ok path

/-- The context `lake comparator` builds, with the fields `verifyCompare` reads taken from the
configuration exactly as it takes them, and every tool path empty: no kernel can be named. -/
def contextFor (cfg : Lake.Check.Config) : Lake.Check.Context := {
  projectDir := ⟨"."⟩
  challengeModule := cfg.challenge_module.toName
  solutionModule := cfg.solution_module.toName
  theoremNames := cfg.theorem_names.map String.toName
  definitionNames := (cfg.definition_names.getD #[]).map String.toName
  legalAxioms := cfg.permitted_axioms.map String.toName
  leanPrefix := ⟨""⟩
  leanPath := ""
  binPath := ""
  whichSandbox := .noSandbox
  whichLake := ⟨""⟩
  lakeHome := ⟨""⟩
  whichLean4Export := ⟨""⟩
  whichLeanChecker := ⟨""⟩
  whichEnvBin := ⟨""⟩
  externalKernels := {}
  bundledKernels := #[]
  moduleStore := {} }

/-- The axioms the solution's export refers to, by the toolchain's own audit, sorted by name. -/
def axiomsUsed (solution : System.FilePath) : IO (Array String) := do
  let exported ← LeanExport.parseStream <| .ofHandle (← IO.FS.Handle.mk solution .read)
  let names := (Lake.Check.usedAxioms exported).map (·.1.toString)
  return names.qsort (· < ·)

/-- Reads the configuration, makes the one call, and says what came of it. -/
def run (args : List String) : IO UInt32 := do
  let a ← match parseArgs args {} with
    | .ok a => pure a
    | .error e => return ← cannotRun e
  let challenge ← match ← fileArg "--challenge-from-export" a.challenge with
    | .ok p => pure p
    | .error e => return ← cannotRun e
  let solution ← match ← fileArg "--solution-from-export" a.solution with
    | .ok p => pure p
    | .error e => return ← cannotRun e
  let contents ←
    try IO.FS.readFile a.config
    catch e => return ← cannotRun s!"could not read the configuration: {e}"
  let cfg ← match Json.parse contents >>= fromJson? (α := Lake.Check.Config) with
    | .ok cfg => pure cfg
    | .error e => return ← cannotRun s!"malformed configuration in '{a.config}': {e}"
  let ctx := contextFor cfg
  if ctx.theoremNames.isEmpty && ctx.definitionNames.isEmpty then
    return ← cannotRun "nothing to check: the configuration names no theorems or definitions"
  let fields := common ++ [
    ("theorems", toJson ctx.theoremNames.size),
    ("definitions", toJson ctx.definitionNames.size),
    ("permitted_axioms", toJson (ctx.legalAxioms.map toString))]
  let t0 ← IO.monoMsNow
  -- The one call: the comparator's own check, as `verifyMatch` makes it before its kernels.
  let refusal ←
    try
      ReaderT.run (Lake.Check.verifyMatch.verifyCompare challenge solution) ctx
      pure (none : Option String)
    catch e => pure (some (toString e))
  let t1 ← IO.monoMsNow
  match refusal with
  | some message =>
    emit (fields ++ [("verdict", Json.str "refused"), ("message", Json.str (clip message)), ("elapsed_ms", toJson (t1 - t0))])
    return 1
  | none =>
    let used ←
      try pure (Except.ok (← axiomsUsed solution))
      catch e => pure (Except.error (toString e))
    let t2 ← IO.monoMsNow
    match used with
    | .error e => return ← cannotRun s!"the check passed, and the axioms of the solution could not be read again: {e}"
    | .ok names =>
      emit (fields ++ [("verdict", Json.str "passed"), ("axioms_used", toJson names), ("elapsed_ms", toJson (t1 - t0)),
        ("axioms_ms", toJson (t2 - t1))])
      return 0

end ProofStatementCheck

/-- The program's entry. -/
public def main (args : List String) : IO UInt32 :=
  ProofStatementCheck.run args
