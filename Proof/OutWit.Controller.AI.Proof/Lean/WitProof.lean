/-
The Proof controller's own Lean module: the two commands that the text of a `check` item is made
of beside the item's own texts. It is the controller's code, never a stranger's: no item may hold
either command (the language layer refuses both by name). It imports Lean alone, so it is built
once a toolchain, whatever the profile's library is. ASCII only, on purpose.

  #wit_proof_measure "<part>" in <command>
      elaborates the command, and records the heartbeats it used on the thread that elaborates it
      (the counter Lean's own `maxHeartbeats` budget reads; started with `-DElab.async=false`,
      that is the command's own thread) and the nanoseconds it took, under the nonce of the text
      being read. It says nothing.

  #wit_proof_report <solution> <challenge>
      says, in one information message, what the solution declared against the challenge's
      theorem: the kind of either constant, whether the solution's type and universe parameters
      are the challenge's, the axioms the solution rests on (those that stand for a native
      evaluation named again apart), the hashes of the solution's type and value and of the
      challenge's type, and what each measured part of the text cost. The message is one JSON
      object of the form `witproof-report/1` (reportFormat); it repeats the nonce of the text,
      which the text does not hold. The records of the measured parts are cleared, so that a
      process may take another text after it.

The nonce of the text being read: the value of the process's environment variable
WIT_PROOF_NONCE (a process that reads one text); when that is not set, what the file named by
the variable WIT_PROOF_NONCE_FILE holds (a process that reads one text after another, the
controller's pool: the file is written anew before each text is given). A record is kept under
the nonce of the text it was measured in, and a report reads only the records of its own nonce:
what an earlier text measured (one whose report never ran) never reaches the report of another.
-/
import Lean

open Lean Elab Command

namespace WitProof

/-- The form of the report: a reader takes no other. -/
def reportFormat : String := "witproof-report/1"

/-- The variable of the process's environment that holds the nonce, for a process that reads one text. -/
def nonceVariable : String := "WIT_PROOF_NONCE"

/--
The variable of the process's environment that names a file holding the nonce, for a process
that reads one text after another: the file holds the nonce of the text being read. Read only
when the other variable is not set.
-/
def nonceFileVariable : String := "WIT_PROOF_NONCE_FILE"

/--
What each measured part cost, in the order measured: its label, heartbeats, nanoseconds; with
the nonce of the text the records were made in.
-/
initialize measured : IO.Ref (Prod String (Array (Prod String (Prod Nat Nat)))) <- IO.mkRef ("", #[])

/-- The nonce of the text being read: the first variable's value, else what the file the second names holds, else empty. -/
def currentNonce : IO String := do
  let direct := (<- IO.getEnv nonceVariable).getD ""
  if !direct.isEmpty then
    return direct
  let path := (<- IO.getEnv nonceFileVariable).getD ""
  if path.isEmpty then
    return ""
  try
    IO.FS.readFile (System.FilePath.mk path)
  catch _ =>
    return ""

/-- The kind of a constant, as the report names it. -/
def kindOf (info : Option ConstantInfo) : String :=
  match info with
  | none => "missing"
  | some (ConstantInfo.thmInfo _) => "theorem"
  | some (ConstantInfo.defnInfo _) => "definition"
  | some (ConstantInfo.axiomInfo _) => "axiom"
  | some (ConstantInfo.opaqueInfo _) => "opaque"
  | some _ => "other"

/--
Whether an axiom stands for a computation made by compiled code rather than checked by the
kernel: the axioms of `reduceBool` and `reduceNat`, the compiler's own, and the one an evaluation
by `native_decide` leaves behind it (a name with the part `_native`).
-/
def isNative (name : Name) : Bool :=
  name == `Lean.ofReduceBool || name == `Lean.ofReduceNat || name == `Lean.trustCompiler
    || name.components.any (fun part => part == `_native)

/-- The cost of the last part measured under a label, or null when none was. -/
def costOf (marks : Array (Prod String (Prod Nat Nat))) (label : String) : Json :=
  match marks.toList.reverse.find? (fun entry => entry.1 == label) with
  | some (_, heartbeats, nanos) => Json.mkObj [("heartbeats", toJson heartbeats), ("nanos", toJson nanos)]
  | none => Json.null

/-- The hash of a constant's type; 0 when there is no constant. -/
def typeHashOf (info : Option ConstantInfo) : Nat :=
  match info with
  | some value => value.type.hash.toNat
  | none => 0

/-- The hash of a theorem's or a definition's value; 0 for anything else. -/
def valueHashOf (info : Option ConstantInfo) : Nat :=
  match info with
  | some (ConstantInfo.thmInfo value) => value.value.hash.toNat
  | some (ConstantInfo.defnInfo value) => value.value.hash.toNat
  | _ => 0

elab "#wit_proof_measure " label:str " in " cmd:command : command => do
  let h0 <- IO.getNumHeartbeats
  let t0 <- IO.monoNanosNow
  try
    elabCommand cmd
  finally
    let h1 <- IO.getNumHeartbeats
    let t1 <- IO.monoNanosNow
    -- Read after the count: what reading the nonce costs is never the command's.
    let nonce <- currentNonce
    let mark := (label.getString, h1 - h0, t1 - t0)
    measured.modify (fun entry =>
      if entry.1 == nonce then (entry.1, entry.2.push mark) else (nonce, #[mark]))

elab "#wit_proof_report " sol:ident chal:ident : command => do
  let env <- getEnv
  let solName := sol.getId
  let s := env.find? solName
  let c := env.find? chal.getId
  let same :=
    match s, c with
    | some si, some ci => si.type == ci.type && si.levelParams == ci.levelParams
    | _, _ => false
  let axs : Array Name <-
    match s with
    | some _ => collectAxioms solName
    | none => pure #[]
  let nonce <- currentNonce
  let entry <- measured.get
  let marks := if entry.1 == nonce then entry.2 else #[]
  measured.set ("", #[])
  let fields : List (Prod String Json) := [
    ("format", Json.str reportFormat),
    ("nonce", Json.str nonce),
    ("lean", Json.str Lean.versionString),
    ("name", Json.str solName.toString),
    ("kind", Json.str (kindOf s)),
    ("challenge_kind", Json.str (kindOf c)),
    ("same_type", Json.bool same),
    ("axioms", Json.arr (axs.map (fun n => Json.str n.toString))),
    ("native_axioms", Json.arr ((axs.filter isNative).map (fun n => Json.str n.toString))),
    ("type_hash", toJson (typeHashOf s)),
    ("value_hash", toJson (valueHashOf s)),
    ("challenge_type_hash", toJson (typeHashOf c)),
    ("challenge", costOf marks "challenge"),
    ("solution", costOf marks "solution")]
  logInfo (MessageData.ofFormat (Std.Format.text (Json.mkObj fields).compress))

end WitProof
