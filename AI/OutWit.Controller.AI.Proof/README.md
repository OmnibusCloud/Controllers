# OutWit.Controller.AI.Proof

Lean 4 proofs checked on the machines of one trust domain.

**Status: 0.1.0, not published, off by default.** The controller's manifest says
`"installByDefault": false`: a cloud installs it only on the machines it was accepted for. This
version holds the Lean side of a check, as internal code, and no activity yet: the controller's
own Lean module, one assembled item run through a fresh Lean process under caps on its whole
process tree, and the verdict read from what Lean said. The data side (the reader of a Lean
export with its pre-check, and the language layer that sanitizes the texts and assembles the
text an item becomes) is
[`OutWit.Controller.AI.Proof.Model`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof.Model/README.md).

A check runs the code it is given: a candidate proof is elaborated by Lean with the rights of the
process that runs it, on every platform, without a sandbox. The controller is for machines whose
owner would let them run the team's own Lean code.

## The controller's Lean module

The text an item becomes imports, behind the profile's modules, the controller's own module
`WitProof` (`Lean/WitProof.lean`), which defines the two commands the text is made of beside the
item's own texts. No item may hold either: the language layer refuses both by name.

| Command | What it does |
|---|---|
| `#wit_proof_measure "<part>" in <command>` | elaborates the command, and records the heartbeats it used on the thread that elaborates it (the counter Lean's own `maxHeartbeats` budget reads; Lean is started with `-DElab.async=false`, so that this is the command's own thread) and the nanoseconds it took. It says nothing |
| `#wit_proof_report <solution> <challenge>` | says, in one information message, what the solution declared against the challenge's theorem |

The module imports Lean alone, so one build serves every profile of a toolchain. The assembly
carries its source; a node writes it into a folder and compiles it with the toolchain's `lean`
(`ProofLeanPrelude`), once a toolchain, in seconds and with nothing but the toolchain, and puts
the folder on Lean's search path behind the profile's. The compiled module is the same bytes on
every platform.

### The report

The report is one JSON object, the text of one information message, of the form
`witproof-report/1`. The form is closed: every member below, each once, nothing else; a text of
another shape is no report (`ProofLeanReport`).

| Member | |
|---|---|
| `format` | `witproof-report/1` |
| `nonce` | the value of the process's environment variable `WIT_PROOF_NONCE` |
| `lean` | Lean's version |
| `name` | the solution's constant, by its full name |
| `kind`, `challenge_kind` | the kind of the solution's and of the challenge's constant: `theorem`, `definition`, `axiom`, `opaque`, `other`, `missing` |
| `same_type` | whether the solution's type and universe parameters are the challenge's |
| `axioms` | the axioms the solution rests on |
| `native_axioms` | those of them that stand for a native evaluation: `Lean.ofReduceBool`, `Lean.ofReduceNat`, `Lean.trustCompiler`, and the axioms `native_decide` leaves (a name with the part `_native`) |
| `type_hash`, `value_hash`, `challenge_type_hash` | Lean's structural hashes of the solution's type and value and of the challenge's type (0 where there is none) |
| `challenge`, `solution` | what the part's command cost: `{"heartbeats", "nanos"}`, or null when it was not measured |

The report is the controller's word about a solution, and a solution is code that runs while
Lean reads it. What keeps a solution from writing it:

- **The place.** Lean places a message by the syntax it is about. The report command stands on
  the text's last line, after the solution, and its message is at that line's first column. What
  a solution says (a trace of a string, a suggestion of a tactic) stands on the solution's own
  lines. Only a message at the report's place is read as the report.
- **One.** Two messages at that place leave the item without a verdict.
- **The nonce.** Every run gives its process a fresh random nonce in its environment, which no
  line of the text holds; a report that does not repeat it is no report of this run. To repeat
  it, a solution would have to read the process's environment, which takes running code of its
  own choosing.
- **What the layer refuses.** The language layer refuses every way of running code while Lean
  reads a text that it knows (evaluation commands, elaborators, macros, initializers, the
  attributes that put compiled code in place of a definition) and every string with a brace, so
  a solution cannot write a JSON object.
- **Lean's exit.** Lean ends with 1 when it gave an error and with 0 when it gave none; any other
  ending, or an exit code that does not fit the errors, leaves the item without a verdict.

What is relied on and not proved: that nothing a solution can reach writes to the process's
standard output a line that Lean would write, at the report's place, with the nonce. A solution
that can run code of its own choosing can do that, and anything else the process can do: the
boundary is the trust domain, not this check.

## One item through Lean

`ProofLeanRun.Check` takes the toolchain and the search path (`ProofLeanSetup`) and an assembled
item (`ProofLeanItem`: its text with the lines of its parts, its folder, its hard cap, its memory
cap), writes the text to the item's folder, and runs a fresh `lean --json -DElab.async=false` on
it. No budget is passed on the command line: the text sets two. The solution elaborates under
the item's budget; the challenge under the profile's, Lean's default of 200,000 heartbeats
(`ProofLangHeader.CHALLENGE_MAX_HEARTBEATS`), whatever the item's: a challenge that does not
elaborate within it does not elaborate on the profile, and one that does is never a
`challenge_error` for an item's lower budget.

- **The environment** is cleared and set (`ProofLeanEnvironment`): the search path, the
  toolchain's programs alone on the path, the home and temporary folders in the item's folder, a
  panic that ends the process, the nonce; on Windows the system's folder. Nothing of the
  machine's own reaches Lean (Mathlib's `says` reads `CI`).
- **The process tree** (`ProofProcessTree`): on Windows a Job Object of its own that kills every
  process in it when its handle closes, holds their commit together under the memory cap, runs
  them below normal priority, and ends a process on an unhandled exception without a dialog; on
  Linux and macOS the process group the program leads from its first instruction (started by
  `posix_spawn` into a new group, the signals at their defaults), at nice 10.
- **The caps** (`ProofProcessRunner`): the wall-clock cap is the item's hard cap and five
  seconds; the memory cap is the Job Object's limit of commit on Windows, and the sampled resident
  memory of the process group on Linux and macOS. A cap or a cancel ends the whole tree, and so
  does the end of the program, so that nothing it started runs on. A cap that acted is the
  runner's own record, never read from an exit code.
- **The output**: standard output read line by line while Lean runs, standard error alongside;
  a line over 4 MiB is counted and not read, and past 64 MiB everything is drained and counted.
- **The peak memory** of the tree: on Windows the Job Object's peak commit; on Linux the largest
  sample of the group's resident memory; on macOS that, or the kernel's account of the program's
  own peak, whichever is larger.

### The messages and the verdict

Every line that opens a JSON object must be one of Lean's messages (`ProofLeanOutput`), or the
item has no verdict; a line that opens none is counted and ignored. The errors are placed in a
part of the text by their line: the import lines, the item's lines (the item's budget and the
opened namespaces), the challenge with its namespace and its measuring command under the
profile's budget, the solution with its measuring command and, for a proof body, the
challenge's head before it.

| Verdict | When |
|---|---|
| `challenge_error` | an error in the challenge or on the item's lines, or a challenge's constant that is no theorem |
| `budget` | an error about the solution that says Lean's budget of heartbeats was reached |
| `rejected` | any other error about the solution, or no constant of the challenge's name |
| `incomplete` | the solution rests on `sorryAx` |
| `axioms_refused` | an axiom outside the permitted ones (by default `propext`, `Classical.choice`, `Quot.sound`); `native` when every refused axiom stands for a native evaluation, else `custom` |
| `statement_mismatch` | the solution's constant is no theorem, or its type or universe parameters are not the challenge's |
| `accepted` | none of these |
| `undetermined` | the execution did not complete, or Lean said nothing that decides |

| Execution | When |
|---|---|
| `completed` | Lean ended by itself and what it said can be read |
| `timeout` | the wall-clock cap ended the tree |
| `memory_cap` | the memory cap ended the tree |
| `cancelled` | the run was cancelled |
| `crashed` | Lean died by a signal or an exception, ended with an exit code that is neither 0 nor 1 or does not fit its errors, wrote a line that is no message, could not start, did not load the profile, or gave no report and no error |

Without the report (Lean stops a file after 100 errors) the errors alone decide. The first error
that decided the verdict is kept, cut to 1,024 characters, with its class by its opening words
(`unknown_identifier`, `type_mismatch`, `unsolved_goals`, `tactic_failed`, `syntax`, `other`);
the others are counted.

## Tests

The tests of `OutWit.Controller.AI.Proof.Tests` hold the classifier, the report's form, the
reader of Lean's output and the process runner on Linux, macOS and Windows without Lean. On the
build server the tests of the category `Lean` run Lean 4.36.0 with Mathlib v4.36.0 on Linux and
Windows: the 646 items of the golden set through this code, each held to its verdict; items
written for the report's form; what Lean does with the constructs the language layer refuses;
the lexer of the language layer against Lean's own reading of texts, with no spelling the layer
refuses read by Lean as a token where the lexer read something else; and the layer's tables
against the profile's token table, with no gap.
