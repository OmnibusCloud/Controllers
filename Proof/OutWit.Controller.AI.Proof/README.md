# OutWit.Controller.AI.Proof

Lean 4 proofs checked on the machines of one trust domain.

**Status: 1.0.11, not on nuget.org yet, off by default.** Both modes are built, and have run on the test server:
`check` and `replay`, with the six scripts of
[`OutWit.Controller.AI.Proof.Scripts`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Scripts/README.md).
The controller's manifest says `"installByDefault": false`: a cloud installs it only on the machines it was accepted
for.

For `check`, a node has five activities (below): a package of proofs checked, the challenges exported, the accepted
proofs confirmed by the toolchain's comparator, the profile made ready ahead of a run, and what a machine holds and can
do. The host has what comes before a run (the preflight of an item set, the preparation of the machines, the
capabilities document) and the run itself, from the set to its documents ([below](#a-run)). For `replay`, a node has
the two verifications of the full stage on an export (`Proof.Compare`, `Proof.Kernel`) and three activities of a
project's compiled form (a revision's replay profile made, the solution's export made and its statement checked, the
modules replayed by Lean's kernel), and exports a challenge on a revision's profile; the host has the preflight, the
plan of every step, the settlement of each verification by its copies, and the certificate with its documents
([below](#a-replay-on-the-host)). The data side (the reader of a Lean export with its pre-check, the language layer
that sanitizes the texts and assembles the text an item becomes, and the model and the documents of a run) is
[`OutWit.Controller.AI.Proof.Model`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Model/README.md).
What an application sends and what it reads back is
[`docs/application.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/application.md);
what Proof is for, the machines and the times it needs, the limits and the words are
[`docs/capabilities.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/capabilities.md).

Proof runs the code it is given: a candidate proof or a challenge is elaborated by Lean with the rights of the process
that runs it, and a compiled form's files are loaded by Lean. A `check` runs without a sandbox on every system, under
caps alone; a `replay`'s programs run in one on Linux, and nowhere else. The controller is for machines whose owner would
let them run the team's own Lean code.

## The activities

| Activity | Given | Returns | A machine needs |
|---|---|---|---|
| `Proof.CheckBatch(package)` | a `ProofBatch` whose `Verification` is `check` or `recheck`: the reference to a blob of items, and the options | a `ProofResultBatch`: the reference to a blob of rows, one an item, in the package's order; the export of every accepted item a blob of its own, which its row and the reference name | 15,360 MiB of memory (what a machine sold as 16 GB reports) |
| `Proof.ChallengeExport(package)` | a `ProofBatch`, `challenge_export`: a blob of challenges, each with its key; or a `ProofChallengePackage` of a `replay`: the challenge's modules, its options and theorems, the revision, and the replay profile's document when the revision is not the `check` profile's | a `ProofResultBatch`: a blob of rows, one a challenge; every export a blob of its own, which its row and the reference name; or a `ProofChallengeExport`: the export, a blob of its own, its pre-check, the seconds, the peak and the sandbox its programs ran in | the same |
| `Proof.ConfirmBatch(package)` | a `ProofBatch`, `confirm`: a blob of confirmations, each naming the blobs of two exports, which the reference names too | a `ProofResultBatch`: a blob of rows, one a confirmation | 4,096 MiB |
| `Proof.PrepareProfile(profile)` | a `String`: the profile's id, or empty for the controller's own; or a `ProofProfileRef`: a replay profile's document by its blob | a `ProofPreparation`: what is ready, the bytes fetched, the seconds and the steps, the degree and its reason; or the fault | 4,096 MiB |
| `Proof.RuntimeDiagnostics()` | nothing | a `ProofRuntimeDiagnostics`: the controller's version, the toolchains and profiles held, memory, commit, free disk, the degree and why; `Sandbox`, the sandbox a verification of the full stage runs in here (`bwrap` or `none`), and in `SandboxProblem` why there is none, how the caps hold where they are not a systemd scope's, and whether a toolchain held lacks nanoda | nothing |
| `Proof.Compare(package)` | a `ProofVerificationPackage`, `compare`: the blobs of an export and of its challenge's export, their sizes and digests, the main theorems, the axiom policy, the caps | a `ProofVerificationResult`, inline: the node's pre-check, the digests it read, how the comparator ended, its time, the tree's peak, the caps, the sandbox | 4,096 MiB, and its cap free now |
| `Proof.Kernel(package)` | a `ProofVerificationPackage`, `kernel`: the same, without the challenge | a `ProofVerificationResult`: the same, of nanoda | the same |
| `Proof.Verify(package)` | a `ProofVerificationPackage` of either: the work of `Proof.Compare` or of `Proof.Kernel`, as the package asks | a `ProofVerificationResult`; `ProofReplay` sends its full stage so, both verifications in one fan-out | the same |
| `Proof.MakeProfile(request)` | a `ProofProfileRequest`: a Lean version, its commit and a Mathlib commit | a `ProofProfileMade`: the revision's `proof-profile/1` document, a blob of its own, with the counts, the bytes fetched, the seconds and the steps; or the fault | 4,096 MiB, `curl`, a `git` (a Windows machine without one fetches a portable one), and about 14 GB of free disk |
| `Proof.ExportCompiled(package)` | a `ProofCompiledPackage`, `export_compiled`: the blobs of the compiled form's archive, of the manifest's modules and of the challenge's export, the solution module, the theorems and the policy, the replay profile's document when the revision is not the `check` profile's | a `ProofCompiledExport`: the export, a blob of its own, its digests, the pre-check's verdict, the statement check's outcome, message and `axioms_used`, each step's seconds and peak | 15,360 MiB |
| `Proof.ReplayModules(package)` | a `ProofCompiledPackage`, `fast`: the same blobs and a batch of the manifest's modules | a `ProofReplayModules`: a blob of rows, one a module, and the batch's aggregate | 15,360 MiB |

```
ProofResultBatchCollection:results = Grid.ForEach(package in packages) => Proof.CheckBatch(package);
```

Each is a function of its input: a retry, or a copy on another machine, is safe. The host has activities
of its own, which no machine is sent: they are below, [before a run](#the-host-before-a-run) and [in one](#a-run). The messages that
assign the work and report it carry references alone; items, rows and exports travel as blobs.
Nothing an activity returns, reports or logs holds a folder, a user's name or a machine's.

### A package and its rows

A package's blob is a header of eight bytes (`WPRF`, the kind, the format's version, two zeros) and
a Brotli stream of frames, each the length of a MemoryPack image and the image
(`ProofPackageCodec`); rows come back in the same form. A package holds at most 256 entries. Nothing
is read without a bound. An export's blob is one zstd frame; its record holds the size and the
SHA-256 of the blob and of what it unpacks to, and a reader holds it to both.

Every blob stands in a reference (`ExportBlobIds` for the exports, beside the blob of the entries or the
rows). The platform keeps for the job, and carries to and from the machines of another server, the blobs
that a parameter or a returned value names; it does not look inside a blob for more. An answer's names add
16 bytes for each export.

A node holds a package to its reference before it works on an entry: the controller's version, the
ticket, the options within their ranges, the blob's size and SHA-256, the count and the digest of
the indices, the exports its entries need among those it names, every key by making it again. A package
it does not work on comes back with a code, a sentence of fixed words and no blob:

| Code | When |
|---|---|
| `version_mismatch` | the package was made for another version of the controller |
| `package_invalid`, `ticket_invalid`, `package_too_large` | the reference is not one a node takes; `package_invalid` also where an entry needs an export the reference does not name |
| `package_hash_mismatch`, `package_unreadable`, `package_mismatch` | the blob is not the one the reference names, cannot be read, or holds other entries than it says; `package_unreadable` also where a project's files have paths too long for the job's folder on this machine (Windows) |
| `memory_insufficient` | the machine cannot hold a process of the work: never, or not now while nothing of the controller's runs on it (it is asked first, and nothing is fetched), or, once at work, it has had no room for one for ten minutes while nothing of the controller's ran |
| `disk_insufficient` | the volume has not the free disk, asked for before anything is fetched and, for the export of a project's compiled files, once more when they are unpacked; or it was full in the middle of the work. The making of a replay profile asks for the disk of the whole work at once. The figures are in the node's log alone |
| `toolchain_unavailable`, `profile_unavailable` | Lean or the profile could not be made ready or did not start, the store's or the job's folder is too deep on this machine (Windows), the machine has no `git` (Linux, macOS) or no `curl` to make a replay profile with, or the package is for another profile than the controller's; `toolchain_unavailable` also where the machine failed at the work for a reason of its own that has no code (its log says which): the package alone is given back, and the node's other packages stand |
| `download_failed`, `upload_failed` | a blob could not be moved, retries included |

An item that fails on its own is a row with its execution, never a fault. An item Lean could not be
had for (no room, a process that did not start, a profile that did not load) while others of its
package had an answer is a row with the execution `unavailable`: no answer about the item, which
belongs to another machine. A cancel ends every process of the package and gives no result.

### How a node works on a package of proofs

1. Every item's text is sanitized and assembled again by the code the host uses; an item the layer
   refuses is a row and never reaches Lean.
2. With more than two items for each process the machine runs at once, the items go through the
   pool; with fewer, each through a fresh process.
3. An accepted item is exported (from a fresh run that writes its module, see the exports below),
   packed and sent. An accepted item whose export could not be made keeps its verdict and names
   none, so nobody can confirm it.

A node starts every package of its share together, so that blobs arrive ahead of the work; all its
processes take their shares of one admission. A package that begins while others hold the machine
asks for as many processes as the machine holds when nothing else runs, and the admission holds
each back until there is room (`ProofDegreeAdmission.Places`); a batch of a replay's modules does
the same. Progress is one picture of the share: the preparation
first, when something has to be made ("preparing Lean and Mathlib: fetching Mathlib, 120 of 475 MB"),
then the work ("51/256 proofs checked, 12/40 exported").

### The benchmark

A client measures every activity of a controller it accepted, when it installs the controller and at every new version
of it. Grid deals a fan-out once, by these rates, and a fan-out ends with its last machine: a rate that is too good for
its machine costs the whole run. So a machine is measured by what it will be given. The rate of an activity (unit
`proof-bench@v1`) is the answered entries a second, by the clock on the wall, of packages of a fixed set that the host's
code makes and the node's own task works on (`ProofBenchmarkShare`): two entries for each process the machine holds at once,
in packages of eight, as a run's copied fan-outs are cut, all of them given to the node together, under a run's default options.

| Activity | The fixed entries | What its rate holds beside the entries themselves |
|---|---|---|
| `Proof.CheckBatch` | packages of eight small proofs, four of them accepted, the others rejected, with a hole, or of another statement | the profile's import by every pooled process of a package; every accepted item run once more and exported |
| `Proof.ChallengeExport` | the statements of those eight; one package of four on a machine of one or two processes, of six on one of three | a fresh program and an exporter for each, with an import of the profile each |
| `Proof.ConfirmBatch` | one pair of exports of the size of a run's (32 and 22 MB), made with the toolchain alone: a theorem of Lean's own library and its proof | both exports unpacked, hashed and pre-checked, the proof replayed by Lean's kernel; needs no library |

In each are the path a package takes by its size and the machine's degree, the shares the admission really gives and
the wait for them, what the machine's memory and commit do to programs that run beside each other, a program the machine
ended and that ran once more, and the last entries of a package, which the other processes wait for. What is not in it:
the network (the fixed packages' blobs lie on the machine's disk), and what a set's own items compute, which are
seconds for most and the whole cap for some: a set whose items compute for a minute each weighs the machines by their
processors more than the rate does.

- **Its time.** The profile is made ready first and is no part of it. Then a machine of 16 GB that holds one process
  takes about 6 to 7 minutes (the checks 3, the challenges 2 to 3, the confirmations about 1), one that holds two about 4,
  machines of seven and of fourteen processes 2 to 5. None of the three measurements takes more than 10 minutes (`BUDGET`): a
  machine that was not done by then has the rate of what it had finished, and one that had finished nothing has none.
- **It fails where a package would.** A machine that cannot hold the work, has not the disk, or cannot have the profile
  gives the engine's unmeasured result with the package's own reason, and the planner ranks it last. A wrong
  verdict does too. An entry without an answer (a cap, a crash, an acceptance without its export) is none of those: a
  run gives such an entry to another machine, so the rate counts the answered ones, as long as they are more than half.
- **What else has a rate.** `Proof.ExportCompiled` and `Proof.ReplayModules`, which run the profile's programs on a project's
  compiled files, are given the checks' rate, and `Proof.Compare`, `Proof.Kernel` and `Proof.Verify` the confirmations', each
  without a measurement of its own. The work of a package of those three is the bytes its program reads, the two exports for
  the comparator and the export for nanoda, at what each program takes for a byte: 25 MB a unit for the one, 100 MB for the
  other (`ProofVerificationUnits`). `Proof.MakeProfile` is given the confirmations' rate on a machine that can make a
  replay profile, and the unmeasured result with why on one that cannot (`ProofProfileMakeMeans`: no `git` and no portable one
  for its platform, no `curl`, too little free disk, folders too deep), so a machine that could only refuse the work is asked
  last. It says what the machine had when it was measured. `Proof.PrepareProfile` and `Proof.RuntimeDiagnostics` are not
  measured: the engine's own result.

The machine is asked before anything is fetched. One that cannot hold a process of the profile fetches no library; one
that cannot hold a comparator fetches nothing. What keeps an activity from a machine for good is the memory it requires
(the table above), so a machine of 5 GB is sent confirmations and no proofs.

A rate is the machine's at the degree it had when it was measured. A machine whose free memory is another one when
a run comes works at another degree, and its rate does not know.

## The profile on a node

A check needs Lean's toolchain and Mathlib compiled, and neither is in this package.
`ProofProfilePreparation` fetches what a node lacks, unpacks it, holds every file to the pinned lists
(`Profile/ProofProfilePins.cs`) and builds the controller's own programs with the toolchain. It takes
what is whole and makes what is not.

| Part | From | Needed by |
|---|---|---|
| the toolchain | Lean's own release, 608-638 MB; 3.2-3.4 GB on the disk | everything |
| the library | this repository's release of Mathlib's compiled files, 475 MB; 6.2 GB on the disk | checks and challenges |
| the controller's Lean module | `Lean/WitProof.lean`, in the assembly | checks and challenges |
| the read-eval-print loop a pooled process runs | its sources, in the assembly (`Profile/Repl`) | checks |
| the program the comparator asks | `Profile/Which/Which.lean`, in the assembly | confirmations |
| the statement check | `Profile/StatementCheck/ProofStatementCheck.lean`, in the assembly | a compiled form's export |
| a revision's release | Lean's own release of the revision, by the SHA-256 GitHub states for it | a revision other than the `check` profile's |
| a revision's library | Mathlib's cache of the revision, file by file by key, by a replay profile's document | a revision other than the `check` profile's |
| the portable git (Windows) | MinGit, from the release of Git for Windows, 53 MB; 128 MB on the disk | making a replay profile on a machine that has no git |

The store is in the host's cache storage, which outlives the client's process, where the host has one
(`ProofProfileRootCache`: the engine's `IWitCacheStorage`, looked up by its name, so the controller
loads on a host that does not know it); otherwise in the host's temp storage, which a client clears at
its start. It is a cache either way: a part is whole or is not there, is checked when it is taken, and
is made again when it is gone. One preparation works in a store at a time, others wait for it. One that
is ended at any point leaves what was whole and the bytes that were fetched, and the next goes on from
there. A part in use is never removed; one no longer pinned is removed when nobody uses it.

Beside the `check` profile, which is never removed, a store keeps at most two replay profiles
(`Profile/ProofProfileKeeping.cs`): of each kind of their parts, the two used last, a part a preparation holds
counting among them. A part a running job holds is never removed, whatever its age. When a preparation needs more
disk than the volume has free, the replay parts nobody holds go first, the one used the longest ago first, until the
disk is enough. Jobs that need one profile at once install it once: the second waits for the store and finds it
whole.

On Windows Lean's programs open no path past 255 to 259 characters, whatever the system's setting for long paths, so a
store is held to the length of the longest path it will have (`Profile/ProofProfileDepth.cs`): before anything is
fetched by the figures measured for Mathlib's libraries, and before a replay profile's files are unpacked by their own
names. The store's folder may have up to 98 characters, which a client's default folder has for a user's name of 32. A
deeper one is this machine's fault (`toolchain_unavailable` or `profile_unavailable`), the figures are in the node's
log, and a shorter "Activity temp folder" in the client's settings is the remedy.

## The controller's Lean module

The text an item becomes imports, behind the profile's modules, the controller's own module
`WitProof` (`Lean/WitProof.lean`), which defines the two commands the text is made of beside the
item's own texts. No item may hold either: the language layer refuses both by name.

| Command | What it does |
|---|---|
| `#wit_proof_measure "<part>" in <command>` | elaborates the command, and records the heartbeats it used on the thread that elaborates it (the counter Lean's own `maxHeartbeats` budget reads; Lean is started with `-DElab.async=false`, so that this is the command's own thread) and the nanoseconds it took, under the nonce of the text. It says nothing |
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
| `nonce` | the nonce of the text: the value of the process's environment variable `WIT_PROOF_NONCE`; for a pooled process, which has none, what the file named by the variable `WIT_PROOF_NONCE_FILE` holds |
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
- **The nonce.** Every item is given a fresh random nonce, which no line of its text holds: a
  fresh process in its environment, a pooled process in a file of its own folder, written anew
  before each item's text is given (an environment cannot change after a process starts). A
  report that does not repeat it is no report of this item. To repeat it, a solution would have
  to read the process's environment or that file, which takes running code of its own choosing.
  The measures are kept under the nonce of the text they were made in, and the report reads only
  those of its own: what an earlier text of a pooled process measured never reaches the report
  of a later one.
- **What the layer refuses.** The language layer refuses every way of running code while Lean
  reads a text that it knows (evaluation commands, elaborators, macros, initializers, every
  attribute off a short list of those that register no code, the parameters through which a
  tactic takes code: linarith's oracle, preprocessors and discharger, Aesop's rule builder
  `tactic`, a configuration given otherwise than by named fields) and every string with a
  brace, so a solution cannot write a JSON object. Tactics that evaluate terms of the text
  without input or output (`plausible`, `inclusion`, `trace`, `success_if_fail_with_msg`,
  `from_lrat`, `pi_lower_bound`, `pi_upper_bound`, and native evaluation, however spelled) stay:
  only the wall-clock and memory caps bound them, and the axiom native evaluation leaves is the
  policy of axioms' to hold (`allow_native`).
- **Lean's exit.** Lean ends with 1 when it gave an error and with 0 when it gave none; any other
  ending, or an exit code that does not fit the errors, leaves the item without a verdict.

What is relied on and not proved: that nothing a solution can reach writes to the process's
standard output a line that Lean would write, at the report's place, with the nonce. A solution
that can run code of its own choosing can do that, and anything else the process can do: the
boundary is the trust domain, not this check.

## One item through Lean

`ProofLeanRun.Check` takes the toolchain and the search path (`ProofLeanSetup`) and an assembled
item (`ProofLeanItem`: its text with the lines of its parts, its folder, its hard cap, the cap of
the profile's import, its memory cap), writes the text to the item's folder, with a sign behind its
import lines (below), and runs a fresh `lean --json -DElab.async=false -DmaxErrors=10000` on it
(Lean's own limit of 100 errors would end the text before its report, and a pooled process has no
such limit: the two paths give one answer). No budget is passed on the command line: the text sets two. The solution elaborates under the item's budget; the
challenge under the profile's, Lean's default of 200,000 heartbeats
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
- **The caps** (`ProofProcessRunner`): the profile's import has a cap of its own, 10 minutes, the
  pool's; from its end the wall-clock cap counts, the item's hard cap and five seconds. What an
  import takes is the machine's: 6-8 s on one, 54-71 s on one that began a dozen at once, 314 s, the
  slowest seen, on one that read the profile's files from a slow volume for the first time. Under
  one cap for both, good items ended as ones that ran out of their time. An import that passes its
  cap is a profile that did not load, and the item has no answer from this machine (`unavailable`),
  never a `timeout`. It is also the last its package begins (below). The memory cap is the Job
  Object's limit of commit on Windows, and the sampled resident memory of the process group on Linux
  and macOS. A cap or a cancel ends the whole tree, and so does the end of the program, so that
  nothing it started runs on. A cap that acted is the runner's own record, never read from an exit
  code.
- **The import's end** (`ProofLeanProbe`): the text Lean is given has one command more than the
  assembled one, behind the last import line and on it: Lean's own `#print` of a string. It is the
  first thing Lean elaborates, so what it says is the first thing Lean writes, and the process runner
  arms the item's cap at that first output (`ProofProcessRequest.SilenceCap`). Lean writes a message
  when its command has ended, but the C library keeps it until its buffer before the pipe is full, so
  the string is of 128 KiB, which no such buffer holds. The command declares nothing and takes no line,
  so the item's lines, its module and its export are what they were. A challenge elaborated alone is
  given the same sign.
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
| `timeout` | the item's wall-clock cap, from the end of the profile's import, ended the tree |
| `memory_cap` | the memory cap ended the tree |
| `cancelled` | the run was cancelled |
| `crashed` | Lean died by a signal or an exception, ended with an exit code that is neither 0 nor 1 or does not fit its errors, wrote a line that is no message, could not start, did not load the profile, or gave no report and no error |

Without the report (Lean stops a file after 10,000 errors) the errors alone decide. The first error
that decided the verdict is kept, normalised (below), with its class by its opening words
(`unknown_identifier`, `type_mismatch`, `unsolved_goals`, `tactic_failed`, `syntax`, `other`);
the others are counted.

### The messages kept

A message of Lean's can name the folders of the machine that ran it (the item's folder, the
profile, a home folder, and with it the user's name). Every error kept from Lean, on either path,
and every reason an export gives is normalised before it is kept (`ProofCheckMessages`):

1. the item's folder, the profile's folders (its own and its search path), the toolchain's folder
   and the homes (the process's and the user's) are replaced by `<item>`, `<profile>`,
   `<toolchain>` and `<home>`, the rest of the path kept, in any spelling a machine gives them:
   either separator, any case, a run of separators (a path shown as a string literal), the
   prefixes `\\?\` and `\\.\`, `file:` addresses with their escapes, a folder's resolved and
   short names (`ProofCheckRoots`); the longest folder first, so that a folder inside another
   gets its own token;
2. any other absolute path, in any platform's shape (a slash and two parts, a drive, a share, a
   device path, a `file:` address), is cut to its last part; a formula's slash, a relative path
   and a web address are left alone;
3. then the text is cut to 1,024 characters, never inside a surrogate pair;
4. and all of it once more until nothing changes, since what a cut leaves can read as a path again
   (`//C:/x` leaves `C:/x`): the host takes a row only when its message, normalised once more, is
   the same.

## The pool

`ProofPool.Run` takes the setup with the pooled program (`ProofLeanSetup.Repl`: Lean's community
read-eval-print loop, `leanprover-community/repl`, built against the toolchain), the assembled
items and the options (`ProofPoolOptions`), and gives one row an item (`ProofPoolRow`: the result,
the path that gave it, how the item's turn in the pool ended), in the items' order, with what the
run did (`ProofPoolStats`). Where the import of the profile costs seconds, a pool is what makes a
batch fast: a pooled process imports it once.

- **A pooled process** (`ProofPoolRepl`) runs the loop in a process tree of its own, as a fresh
  process runs (the same Job Object or process group, below normal priority, the same cleared
  environment, and the toolchain's root, so that the loop does not ask `lean` for it at every
  item). Its first command imports the item's import lines, the profile's modules and the
  controller's own; each item after it is the rest of the item's text, byte for byte, run in the
  environment the import left. The loop leaves that environment as it was and puts what an item
  declares, opens or sets in a new one beside it, so an item never sees what an earlier one did.
- **An import must show itself** (`ProofLeanProbe`). Where Lean cannot read a compiled file of the
  profile, it gives an empty environment and an error, and the loop answers `{"env": 0}`, as it does for
  an import that did not fail: it makes its messages anew and the error is not among them. Every item
  run there fails at its first word and reads as one whose challenge does not elaborate, a verdict
  that looks certain. So the process is asked, in the environment its import left, for the report of a
  constant of the controller's module and a theorem of Mathlib. Only the report that has both, with the
  nonce of the question, makes it a process the pool uses; any other answer is an import that failed,
  the process is ended, and the pool's log says what it answered.
- **The answer** is read by the reader and the classifier of the fresh path. The loop's forms
  are in one place (`ProofPoolReplProtocol`): a command is one line of JSON (a character beyond
  the basic plane goes unescaped, which Lean's reader of JSON needs); in an answer a place counts
  from the command's first line, so the import lines are added to it, and information is named
  `info`. A pooled process does not end with an item, so the rule of the exit code does not
  apply; every other rule does.
- **The places** of the pool (`ProofPoolSlot`) take items from one queue, one at a time, each
  holding one Lean process at a time.
- **Recycling.** A process keeps what every item left behind, and grows: on Linux 4-7 MiB an
  item, on Windows 8-14 MiB of commit. It is ended between two items after 150 items, or as soon
  as its own memory (its private commit on Windows, its anonymous resident memory on Linux, its
  footprint on macOS) is 1 GiB above what it held after its import, whichever comes first, and
  when the next item has another header; the next item starts a new one.
- **Failures.** A crash or an end from outside, the watchdog (the item's hard cap and five seconds,
  as in a fresh process from its import's end), the pool's memory cap, an answer that cannot be
  read, an error of the loop's own, an answer that gives no result: the process is ended, the item
  runs again once in a fresh process, under the pool's memory cap, and the run goes on with a new
  process. A process takes an item only when it has answered the one before, so nothing else is lost
  with it. An item that carries a memory cap of its own runs in a fresh process; so do the items of
  a place whose processes could not import twice in a row. A fresh process that the machine ended
  rather than the item is run once more, as on the fresh path. A cancel ends every tree, and the
  items not taken get a cancelled row. No item is lost or given two results.
- **An import that does not end** (`ProofLeanImports`). A package has no bound of its own, and on a
  machine whose import never ends each of its entries, as many as 256, would take the 10 minutes in its
  turn. So once an import of a package has passed its cap, a pooled process's, an item's or a
  challenge's, the package begins no other on this machine. What it has not begun has no answer from
  here, at once (`unavailable`), and goes to another machine; where nothing was judged the package
  faults (`profile_unavailable`). What runs goes on: an import that had begun may still end, and a place
  whose process has imported takes the items that are left, which the other places leave to it. A
  verdict that was given stands, without an export where the run again or the exporter had not begun. The
  next package asks the machine anew. An import that failed by itself is none of this: it took no time.
- **Heartbeats** of the two paths are not comparable: a pooled process has initialised what
  earlier items touched, so its counts are a little lower and depend on its history.

The assembly carries the loop's sources at the pinned commit (the tag `v4.36.0`), and a node builds
them with the toolchain's `lake` when it prepares the profile. Its licence (Apache-2.0) is in
`THIRD-PARTY-NOTICES.txt`.

## The degree

`ProofDegree.Of` takes a machine's figures (`ProofDegreeMachine`; `ProofDegreeMachine.Current()`
reads those of the machine it runs on) and says how many Lean processes of the profile it runs at
once, what decided it, and why in words; a degree of 0 says why the machine cannot run a check.
A process is counted with the 1 GiB its own memory may grow by before it is recycled.

| System | Processes at once |
|---|---|
| Linux | the cores, at most 16, and at most what the memory available now holds beside the profile's files, mapped once (7.1 GiB), at 0.6 GiB and 1 GiB a process; none on a machine of less than 8.7 GiB |
| Windows | the cores, at most 16, and the lower of two bounds. The commit: every process is charged the whole mapping of the profile's files (8.5 GiB and 1 GiB a process), and the commit that can be charged is the limit now and what the page files may still grow by (`ProofDegreePageFiles`: up to a file's stated maximum, or for a system-managed file Windows' rule of three times the memory or 4 GB at most an eighth of its volume, and into half of its volume's free room at most), less the charge now. The memory: what the memory available now holds beside the pages of the profile's files the processes touch, held once (3.4 GiB: what the first pooled process took of the build runner's memory after its import, its own with it), at 0.6 GiB and 1 GiB a process, so that the profile is never held by paging; none on a machine whose whole memory holds not one |
| macOS | from 15 GiB of memory (a Mac sold as 16 GB; below it the profile is held only by paging): the cores, at most 16, and at most what the memory available holds beside the files (4.7 GiB), at 0.8 GiB and 1 GiB a process |

### The admission

The client runs several packages at once, so a degree read when a batch starts reserves nothing.
One admission in the process (`ProofDegreeAdmission.Shared`) gives a share of the machine to every
process of the toolchain the controller runs on an entry, before it starts, and takes it back when
its process tree has ended. A process of the profile (a pooled process, a fresh run, an export, a
challenge's elaboration and its export) takes a share of the profile's size, and no more of those are
out at once than the degree of the machine's figures. A comparator holds two exports and no profile:
it takes a share of its own size, 1.1 GiB, or more when its two exports are past 450 MB together. The two kinds are
counted together, against the same memory and the same cores.

A reading taken while no share is out sets the budget; one taken while shares are out may only
raise it, every share out counted as a process whose memory the figures do not show yet. The
figures are read when the admission is first asked, again when a request would otherwise wait or
be refused (so a machine that gives its memory back late after other work admits as soon as it
has), and again when no share is out and the last reading is older than a minute. A request that
can never fit (the machine's whole memory is below one process) is refused with the reason in
words; one that can fit later waits, for a share given back or the next reading, until it is
cancelled, or until nothing of the controller's has run for ten minutes and there was still no
room: then the memory is another program's, and the request is refused. A place of the pool holds
one share at a time: before it runs an item in a fresh process it ends its pooled process.

On Windows the figures say how many processes may run, not how many may begin at once. What the page
files may still grow by is counted as commit that can be charged, and it is, but not yet: Windows
grows a page file when the charge comes to the limit, and may deny memory meanwhile. Every process
of the profile is charged 8.5 GiB while it imports, so a dozen started in one second ask for a
hundred gibibytes of a limit that has fewer: on a Windows machine with 64 GB their imports took
54-71 s each, and some failed. So a process that begins with the import (`EnterImport`: a pooled
process, a fresh run, an exporter, a challenge's elaboration) waits while others are being charged
for theirs, until the commit free at that moment (the limit less the charge) holds what those have
still to be charged and the whole of its own, or until none is being charged any more
(`ProofDegree.HoldsImport`). The process runner tells the share at every sample what its process has
been charged; one that has all but 1 GiB of its 8.5 counts as charged. So where the page file must
grow, it grows for one process at a time.

A process is charged early: on the 16 GB build runner it had nine tenths of its commit 2-2.5 s into an
import of 6-8 s, the profile's files being in memory. So the next begins while the one before still
imports. The rule costs time where the page file must grow: that runner's goes back to its 2.9 GiB
within seconds of its processes' end and grows again for the next. There, in one run with and without
the rule and three processes at once, 15 short items in fresh processes took 44-47 s against 40-41 s,
and 15 challenges with their exports 77-80 s against 69-71 s. Waiting for each import to end took,
in another run, 90-92 s and 144-145 s. On a machine that maps the files slowly the processes begin as
much further apart; how far was not measured. Where the commit holds the processes nobody waits. The programs of a
replay that load the library (the elaborator and the exporter of its challenge, the exporter and the checker of its
compiled files) take their shares by the same rule. On Linux and macOS nothing is charged.

## The exports

An accepted item leaves an export that machines other than the checker judge against the
challenge's export (`ProofCheckExports`). The toolchain's exporter (`leanexport`, which the
official release carries) imports the item's compiled module with the profile behind it and
writes the theorem and everything it rests on, with the quotient's four constants, the permitted
axioms and the kernel's primitives, as the toolchain's comparator exports them and in its order
(`ProofLeanExport`). Its output is written into a file byte for byte, at most 1 GiB, with its
SHA-256 on the way, and the export is then read by the structural pre-check of the model package:
an export the toolchain made must pass it, and a refusal is a defect, never a verdict on the item.
The exporter runs in the module's folder, under caps on its whole process tree, with a cleared
environment, and takes its share of the machine as a checking process does.

- **The fresh path**: the item's own run writes its compiled module (`lean -o`; Lean names the
  module after the file in any case, so the run is the same), and the module is exported when the
  run accepts the item.
- **The pool path**: a pooled process writes no module (the read-eval-print loop keeps what an
  item declared in its memory, and what it can write to disk, its pickle of an environment, is its
  own record of the session, not a module the exporter can import). An item a pooled process
  accepted is run once more, alone, in a fresh process that writes its module, and exported from
  that run, which must accept the item too: the text is the same bytes, and the export the same
  bytes as the fresh path's. That run has the bounds the pooled process had, as every fresh run of an
  item has: the profile's import under the import cap (10 minutes), the item under its hard cap from
  the import's end.
- **A program the machine ended** (`ProofLeanRetry`) is run once more, after the admission's period
  of reading the machine again (5 s), with its share taken again: an exporter that ended on its own
  with an exit other than 0 or by a signal, and a run of `lean` (a fresh run of an item, the run
  again of a pooled acceptance, a challenge's elaboration) that crashed at the profile's import or
  with an exit or a signal no text gives. Every Lean process of the profile is charged on Windows
  for the whole mapping of its files, the admission counts what the page files may still grow by,
  and while Windows grows a page file memory requests may be denied (the admission lets only so many
  begin together as the commit free holds, and one that makes the page file grow may still meet it):
  Lean then cannot read a compiled file of the profile ("failed to read file"), or an allocation
  fails, and the program ends at once. An import that passed its 10 minutes is not run again. An
  acceptance without its export is one the re-check of another machine cannot repeat, and three more
  machines are asked (`digests_differ`). The second runs of a node go one at a time: programs the
  machine ended together, run again together, meet the same want of memory (four exporters started
  at once on the 16 GiB hosted Windows runner all ended so, and their second runs started together
  ended so again). The second run's ending is the answer, whatever it is; a verdict, a cap, a
  refusal of the pre-check and a cancel are never run again.

### The challenges

Items share a challenge by its key, not by its text (the packages of the items do not keep a key's items
together: they are dealt in the set's order, below): the model's `ProofKeys.Challenge`
(`ProofChallengeExport.Key`) over the profile's manifest digest, the assembler's version
(`ProofLangAssembler.VERSION`, of which the text a challenge is elaborated alone in is a part),
the challenge's text, the item's `open` entries in order, and the challenge's budget (the
profile's 200,000 heartbeats, never the item's). Each key's challenge is elaborated once, alone
(`ProofChallengeText`: the profile's imports, the profile's budget, the profile's namespaces and the
item's entries, the challenge inside the controller's namespace as an item's text has it, then the
challenge at the top level), by a fresh `lean` that writes its module, and exported as a solution's
export is (`ProofChallengeExport`). The copy in the namespace gives the theorem the context a
solution has: a pattern in a statement (`{(x, y) | ...}`, a `match`) becomes a matcher, a constant
named after the declaration Lean first met it in and used again by the next, and the comparator
compares two statements to the term. A challenge that gives an error does not elaborate
on the profile: it is a `challenge_error` for every item of its key, with Lean's first error
normalised, and has no export.

The comparator compares every permitted axiom in both exports, so a challenge's export carries the
axioms of one policy (`ProofConfirmPolicy`: the axioms a job permits as a set, `sorryAx` and the
axioms of a native evaluation left out, and whether the job allows native evaluations), named as a
solution's export names them: the standard three first, then the others by name. An export is made,
and reused, by the model's `ProofKeys.ChallengeExport`: the challenge key and the policy. One
challenge under two policies is two exports; under one policy, one. A policy that names an axiom
the profile does not have has no challenge export: the exporter finds no such constant.

No comparator is ever told of an axiom of a native evaluation (`Lean.ofReduceBool`,
`Lean.ofReduceNat`, `Lean.trustCompiler`, or a name with the part `_native`), whether the job names
it or allows native evaluations: the axiom belongs to the solution's own declaration, the comparator
asks the challenge's export for every axiom it permits, and no kernel checks the computation. So a
proof that rests on one is refused by every confirmation (`axioms_refused`), and never confirmed.

## The confirmations

An accepted item's export is judged against its challenge's export by the toolchain's comparator
(`ProofConfirmRun`): `lake comparator --challenge-from-export --solution-from-export` with a
configuration of the theorem, the policy's axioms and no kernel but Lean's own. It checks that the
theorem is the challenge's, that every constant the statement uses is the same in both exports,
that no axiom outside the policy is used, and then Lean's kernel replays the export. It runs no
code of the candidate: it reads two data files, so its own sandbox, which would wrap only the
kernel, is off. It runs in a folder of its own, with a cleared environment, under caps on its whole
process tree, and takes its share of the machine from the admission.

Its path holds the toolchain's programs and one of the controller's, and nothing of the machine's.
Judging two exports the comparator runs one program from its path, `which`: for `git` and for `env`,
before it reads anything, and it runs neither of them; and for its own kernel by its full path, which it
runs as it is when there is no answer. The controller's `which` (`Profile/Which/Which.lean`) answers
the first two with the bare name and the rest not at all. So a confirmation depends on nothing a
machine's user installed, and works where there is no `which` (Windows).

Before it runs, both exports are held to their records (`ProofConfirmInputs`), and a difference
is a refusal of the input, never a verdict: the challenge's export must be the one of this
challenge under this policy (`package_mismatch`), there (`package_unreadable`), of the size and
SHA-256 its maker stated (`package_hash_mismatch`); the candidate's export there, of the size and
SHA-256 its row states (`export_size_mismatch`, `export_digest_mismatch`). Such a refusal, and a
machine that cannot hold the comparator (`memory_insufficient`), is no answer: three more machines
are asked, with other blobs of the same two exports where there are others.

Then the candidate's export must pass the structural pre-check with the challenge's theorem declared.
A refusal there (the pre-check's code) is the machine's answer: it refuses the export, with
`statement_mismatch`, as the comparator refuses an export that lacks the theorem. Where two machines
of one round, each bound to its package, refuse an export so and the confirmation settles as that
refusal, every item that returned the export is checked again by three more machines after the
confirmations (the reviews, below). The checker ran the
same pre-check over the same bytes before it returned them, and returns an export only when it passed,
with the same limits, the same size, the same theorem (the challenge's name, which its run reports)
and the same Lean (the one its run reports, the pinned one on the pinned toolchain); the bytes are the
ones its row states, held to their size and SHA-256 first. So an honest checker's export never meets
a refusal of the pre-check, and every one of its codes speaks against the acceptance
(`ProofIntakeKindConfirm.CONTRADICTIONS`).

The comparator's ending is read by a table pinned to the messages of Lean 4.36.0's comparator line
for line (`ProofConfirmEndings`). Every message in it is one the comparator wrote on exports made
wrong on purpose, the same bytes on Linux and Windows (`Confirm/Fixtures` of the tests):

| Ending | Execution | Outcome |
|---|---|---|
| our wall cap, our memory cap, a cancel | `timeout`, `memory_cap`, `cancelled` | `undetermined` |
| a signal, an exception code, any exit but 0, 1, 2 | `crashed` | `undetermined` |
| exit 0: the kernel accepts, "Your solution is okay!" | `completed` | `accepted` (`confirmed`) |
| exit 1, nothing printed, "Const does not match between challenge and target '...'", "Challenge and solution theorem statement do not match: '...'", "Const not found in solution: '...'" (the theorem), "Const not found in solution '...'" (a constant its statement uses) | `completed` | `statement_mismatch` |
| exit 1, nothing printed, "Illegal axiom detected: '...'" | `completed` | `axioms_refused` |
| exit 1, "Lean default kernel rejected the solution", "Lean default exited with 1" | `completed` | `kernel_rejected` |
| exit 1, nothing printed, "Constant not found in solution '...'": the export lacks a constant only its proof uses, which the toolchain's exporter never leaves out | `completed` | `kernel_rejected` |
| exit 2 (it could not start: no answer for `git` or `env`, a configuration it cannot read), or exit 1, nothing printed, "Const not found in challenge: '...'" (a permitted axiom) or "Const not found in challenge '...'" (a primitive of the kernel): the challenge's export lacks a constant | `unsupported` | `undetermined` |
| a program that could not be started | `unsupported` | `undetermined` |
| anything else, one line more or less among them | `crashed` | `undetermined` |

Three endings of the fixtures are in no row, and are read as `crashed`: an export cut short ("Invalid
JSON: ..."), and a theorem that is an axiom in the candidate's export or in both ("Challenge and solution
constant kind don't match: '...'", "Solution constant is not a theorem: '...'"). None of them reaches
the comparator in a confirmation: the pre-check refuses such an export first, a candidate's, which is then
the confirmation's answer (above), or a challenge's, which then leaves nothing to confirm against.

The comparator runs Lean's kernel silent: a rejection has no words of the kernel's, only the
comparator's two lines.

The message kept is the line that decided, normalised as Lean's messages are. A confirmation key
(`ProofConfirmPolicy.ConfirmationKey`) holds the challenge key, the candidate export's SHA-256, the
policy and the verifier, `lake comparator 4.36.0`.

## The full stage of a replay

`replay`'s full stage is two verifications of one export, each run on a node as a package of its own:
`Proof.Compare`, the toolchain's comparator (the statement, the axioms, then Lean's kernel over the whole
closure), and `Proof.Kernel`, nanoda alone over the same closure. A package names the export's blob and
the challenge's export's, the digests and sizes each must have, the main theorems, the Lean the export's
first line must name, the axiom policy and the caps; the result comes back inline. They run on an export that
exists: the one a submitter sends, or the one a node made of the compiled files.

A node works on a package in this order, so that nothing is fetched or started in vain
(`ProofVerificationTask`):

1. the package is held to the rules (`ProofReplayPackageRules`): the version, the ticket, the digests and
   sizes, the theorems, the caps within 24 GiB and eight hours, the policy;
2. the machine is asked whether it holds the memory cap now (`ProofReplayMachine`), beside the
   controller's other work; on Windows the commit that can be charged, less 8 GiB the machine keeps free,
   must hold it. A machine that does not is `memory_insufficient`, and nothing is fetched;
3. the export's blob (and the challenge's export's) is fetched through the node's blob gate;
4. in the package's turn, the toolchain and the controller's `which` are made ready;
5. the blob is held to the package's size and SHA-256 (`package_hash_mismatch` otherwise), and the
   structural pre-check reads it in one pass, decompressing a zstd blob as it reads, with the export's
   length and SHA-256 computed on the way (`ProofReplayInputs`). A pre-check refusal, or an export of
   another length or digest than the package's (`export_size_mismatch`, `export_digest_mismatch`), ends
   the copy here: no program starts and nothing is written;
6. the export is written into the job's folder, held to the digest the pre-check read; the challenge's
   export is held to its size and SHA-256;
7. the program takes its share of the machine and runs under the caps of its whole tree.

The machine must hold the whole cap now, not the program's expected peak: the cap is a tenth above the
largest peak measured, and nothing of the tree may be paged out to fit it. A `compare` of the largest size
taken (the shorter RH/GRH formalization, 5.53 GB of exports, capped at 13.54 GiB) therefore needs a machine
above 16 GB: on the build server a 16 GB runner had 13.59 GiB available once and ran it (the tree's peak
11.92 GiB), and 13.53 GiB another time and refused it.

### The caps and the sandbox

| Platform | The tree's caps | Sandbox |
|---|---|---|
| Linux | a systemd scope of the node's user around the tree (`MemoryMax`, `MemorySwapMax=0`, `RuntimeMaxSec` a minute past the wall cap), when the user's systemd holds a scope's memory; the node's own wall cap, and a sampled kill of the tree beside it. Without a scope, the sampled kill of the tree's processes found by their parents | our bubblewrap around the tree when it starts here: every namespace unshared, a cleared environment, `/usr`, `/etc/ld.so.cache`, `/etc/alternatives`, the toolchain and the controller's `which` read-only, the job's folder writable, a private `/proc`, `/dev` and `/tmp`, nothing of `/run` or of the home folder (`ProofReplaySandbox`) |
| Windows | a Job Object that holds the tree's commit and kills it on close, and a watch on the machine's free commit: below its 8 GiB floor the tree is ended as by its memory cap | none |
| macOS | the process group, killed when its sampled physical footprint passes the cap: what its processes hold, compressed pages among it. The resident memory counts pages they have given back as well, for as long as the machine has memory free | none |

The scope's first process is a shell of ours that stays in it while the program runs and writes, before
it ends, the kernel's count of the processes it ended at the cap (`ProofReplayScope`); a process the kernel
ends there does not end the scope, so the shell lives to write it. A cap that acted is our record, never the
program's exit code. Where the machine has no scope or no sandbox (no systemd of the user's, the memory
controller not given to it, user namespaces refused to bubblewrap), the node finds it by trying both with the
arguments of a real run (`ProofReplayProbe`), says why in fixed words, and runs under what is left. Every
copy states its sandbox word, `bwrap` or `none`, and `Proof.RuntimeDiagnostics` says which a verification
runs in here, why there is none, and whether a toolchain held lacks nanoda.

When several stops are seen at once, the first of these decides: the cancel, the memory cap, the wall cap,
a signal, the exit. A cap or a crash is never a rejection, and nothing of a tree runs on after its end.

### The programs and their endings

`Proof.Compare` runs `lake comparator --config comparator.json --challenge-from-export
--solution-from-export --inadvisably-no-sandbox` (`ProofCompareRun`): the configuration names the main
theorems, the effective policy's axioms (the job's, without `sorryAx` and without the axioms of a native
evaluation) and no kernel but Lean's own. Its ending is read by the comparator's one table (above, under
the confirmations).

The axioms of a native evaluation are never permitted to the comparator, whatever the job's `allow_native`:
Lean 4.36.0's comparator requires every permitted axiom to exist in the challenge's export too, and a
project's native-evaluation axioms never do. So a closure that uses one is `axioms_refused` by `compare`.
nanoda is given the same effective policy, so the two verifications of one export never judge it under
different policies.

`Proof.Kernel` runs the toolchain's `nanoda_bin` alone (`ProofKernelRun`) with the configuration
Lean 4.36.0's `lake comparator` writes for it: the export by its path, the effective policy's axioms, an
axiom outside them left out of the environment (a declaration that uses it is refused), four threads, the Nat
and String extensions of the kernel. Its ending is read by a table pinned to nanoda 0.4.17 as it writes
(`ProofKernelEndings`), held by its real endings (`Replay/Fixtures` of the tests):

| Ending | Execution | Outcome |
|---|---|---|
| our wall cap, our memory cap, a cancel | `timeout`, `memory_cap`, `cancelled` | `undetermined` |
| a signal, an exception code, a stack that overflowed | `crashed` | `undetermined` |
| exit 0 | `completed` | `accepted` |
| exit 101, every checking thread's panic one of the pinned rejections | `completed` | `kernel_rejected` |
| exit 101 with any other panic | `crashed` | `undetermined` |
| exit 1 with nanoda's `Error:` line: it refused its configuration or could not read the export | `unsupported` | `undetermined` |
| a program that could not be started | `unsupported` | `undetermined` |
| anything else | `crashed` | `undetermined` |

nanoda's rejections, as this version writes them: the panic of the thread that checked the declaration,
by the place in nanoda's source (the file's name and the line, whatever folder it was built in) and the
opening of the message. Both were read from nanoda's real endings on the drills of the build server, on
Linux, Windows and macOS:

| Place | Message | What it refused |
|---|---|---|
| `tc.rs:955` | `assertion failed: self.def_eq(u, v)` | a declaration whose value is not of its type: a proof of another statement |
| `tc.rs:230` | `declaration not found in infer_const` | a declaration that uses a constant the kernel does not have: an axiom outside the policy (`sorryAx` among them), which nanoda leaves out of its environment, or a constant the export lacks |

Each checking thread that meets a rejection panics with it, and the main thread then panics as it joins
one of them (`A thread in check_all_declars panicked while being joined`, at `tc.rs:173`): that panic is
no rejection of its own, and decides nothing. The number the system gave a thread, which this nanoda writes
beside the thread's name, is not read. A panic anywhere else (nanoda's reader of its configuration, for
one) is a crash.

A kernel checks what is there: nanoda, like Lean's kernel, accepts an export whose statement was replaced by
`True` and proved by `True.intro`. Only the comparator checks the statement, so a kernel's acceptance never
stands without the comparator's of the same export.

Lean's kernel gives up on an unfolding too deep for it (`(kernel) deep recursion detected`), and the comparator,
which runs it silent, reports that as `Lean default kernel rejected the solution`: `kernel_rejected` in its
table. On the drills an unfolding of a hundred thousand steps was accepted and one of ten million refused, in
12-20 s at a peak of 2.0-2.2 GB, on every platform; the stack the tree inherits made no difference (8 MiB or
unlimited on Linux, 8 or 64 MiB on macOS), so none is set for it. A rejection by Lean's kernel beside nanoda's
acceptance of the same export is the kernels disagreeing, for the host's settlement to say.

### The copy's result

`ProofVerificationResultData`: the verification and the ticket; the node's pre-check of the export, with its
counts; the export's SHA-256 after decompression and the challenge's export's, as read; a refusal of the
export's identity; the ending (the exit or the signal, the message normalised and cut to 1,024 characters),
only when the program ended by itself or by a signal; the execution and the outcome; the seconds; the tree's
peak as the platform measures it (the scope's anonymous memory or the tree's resident memory on Linux, the
job's peak commit on Windows, the group's physical footprint on macOS); the caps it ran under; the sandbox word.
A member is null where its step did not run. A node fault carries its code alone. Nothing in it names the
machine or its platform.

The axioms the export uses are in the pre-check (`AxiomsUsed`, `axioms_used` in the documents): each axiom
it declares that a constant expression of it refers to, wherever the expression stands, as the comparator's
`usedAxioms` has them, found in the same one pass (the comparator does not write them). They are part of what
makes two copies agree, and a certificate's `axiom_integrity.used` is their union over the settled copies of
`compare` (`ProofAxioms.UsedBy`). The axioms of each main theorem alone are not found: that would take a
second walk over the export, so the documents hold null for them.

## The compiled form on a node

A project built by its own `lake build` is replayed from its compiled files. A node does three things with it; the
host's side is below (*A replay on the host*).

**The archive.** The compiled form is one zip of the project's own compiled files, each at its module's path:
`A/B/C.olean`, and beside it `A/B/C.olean.server`, `A/B/C.olean.private` and `A/B/C.ir` where the manifest names
them (`proof-replay-manifest/1`, `compiled`: every module with the SHA-256 of each of its files, and the
`solution_module` whose environment holds the main theorems). A node fetches the archive, holds its size and SHA-256
to the package's, and takes it apart into the job's folder (`ProofCompiledArchive`): only the files the manifest
lists, each once, at most 20,000 modules and 16 GiB, no absolute path, no `..`, no backslash or colon, no link, no
name the manifest lists under other case; every file is hashed as it is written and removed when it is not the file
the manifest names, before Lean reads anything. A break of these rules is `compiled_invalid` (the archive is not a
compiled form) or `compiled_mismatch` (it is not the manifest's), and the refusal names at most 64 characters of an
entry. Before the archive is opened, once the profile is held, a manifest that names a module the revision's library
or toolchain already holds (a module of `Mathlib`, `Init`, `Lean`, `Std` or `Lake`: its `.olean` on the revision's search
path or under the toolchain's `lib/lean`) is refused `compiled_invalid` with a fixed sentence
(`Compiled/ProofCompiledHeldModules.cs`): Lean searches those first, would load their file in place of the submitted
one, and that module would be said replayed and was not.

**`Proof.ExportCompiled`.** The revision's `leanexport` writes the solution module's export with the theorems, the
policy's axioms and the targets `lake comparator` exports, with `--ignore-missing`; the export is held to the
structural pre-check; when the pre-check accepts it, the statement check judges it against the challenge's export.
The statement check is a program of its own (`Profile/StatementCheck/ProofStatementCheck.lean`), built with the
toolchain at preparation as the controller's other programs are: it reads a configuration as `lake comparator` does
and makes one call of `Lake.Check.verifyMatch.verifyCompare` (nothing of the comparator is copied), and on a pass
the comparator's own `usedAxioms` over the solution's export, printed sorted. It runs no kernel: the kernel is the
replay's. It prints one JSON line and exits 0 (`passed`, with `axioms_used`), 1 (a refusal, read by the same table
as a confirmation's: `statement_mismatch` or `axioms_refused`; a challenge's export that lacks a constant is
`unsupported`) or 2 (it could not run: `unsupported`); any other ending is a crash, never a refusal. The export is
uploaded compressed as a blob; the copy returns its digests, the pre-check's verdict and counts, the check's
outcome, message and axioms, and each step's seconds and the peak of its process tree. The exporter takes its share
of the machine from the archive's bytes: sixteen bytes a byte of the archive (its tree held 13.40 GB for the 0.935 GB
of the largest project's archive), never below the default share of a process of the profile, which holds the kits'
exporters (3.4-5.1 GB for archives of 28-40 MB).

**`Proof.ReplayModules`.** A batch of the manifest's modules, each replayed by the revision's `leanchecker` in a
process of its own, on top of the revision's library and the unpacked files, as many at once as the machine's
admission gives room for. `leanchecker M` replays every module of its search path whose name is `M` or begins with
`M.`; so a module whose name a folder of the search path holds (a project's root module `A` beside `A.B`) is
replayed under a name of its own: its compiled files are copied, as they are, into a folder of the process's own as
the module `WitProofReplay_<16 hex digits>`, which no other name begins with. A compiled module does not hold its
own name, so the copy is the module; its imports are found where they are. Every module the package names is
replayed exactly once. The endings (`Compiled/ProofCompiledEndings.cs`):

| `leanchecker` ends | Execution | Outcome | Refusal |
|---|---|---|---|
| exit 0 | `completed` | `accepted` | |
| exit 1, the kernel's error while it replays a declaration, or a constructor or recursor that is not the kernel's | `completed` | `kernel_rejected` | |
| exit 1, a file Lean cannot read, open or map, a header of another kind or version, a module it cannot find | `completed` | `undetermined` | `load_error` |
| our wall-clock cap, our memory cap, a cancel | `timeout`, `memory_cap`, `cancelled` | `undetermined` | |
| a signal, an exception code (among them a compiled file cut in its data, which Lean maps and reads past its end without a word), any exit or message the table does not name | `crashed` | `undetermined` | |

The batch returns every module's row in a blob of its own (the module, the ending, the normalised message, the
seconds and the peak) and the aggregate: the outcome `kernel_rejected` when the kernel rejected a module, `accepted`
when it accepted every one, `undetermined` otherwise; the refusal `load_error` when Lean could not load a module's
files; the execution `completed` when every process ended by itself, else the first of `cancelled`, `memory_cap`,
`timeout`, `crashed`, `unsupported` that a module ended with.

**The sandbox.** The programs of the compiled form (the revision's `leanexport` and `leanchecker`, the program of
the statement check) read a stranger's compiled files, which Lean maps and trusts: a crafted `.olean` is a risk to the
node's memory safety, not only to the verdict. On Linux they run as the full stage's verifications do
(`Compiled/ProofCompiledLaunch.cs` over `Replay/ProofReplayLaunch.cs`): in our bubblewrap and, where the probe finds
one, a systemd scope of the user's, by the same probe, with the same mark, bound read-only to exactly what they read
(the toolchain, the revision's library, the unpacked files, the statement check's program and exports) and writable
only in their own folder. A program a package gives no memory cap runs in a scope without a memory bound
(`MemoryMax=infinity`). Under a scope the memory cap holds the tree's own memory, as the full stage measures it
(the scope's anonymous memory), not the compiled files Lean maps: `leanchecker` holds about 0.1 GiB of its own beside
2.6-4.5 GB of mapped files, so a cap of 256 MiB ends `leanexport` and lets `leanchecker` finish; elsewhere the cap
holds the tree's resident memory, mapped files included. Every answer states its sandbox word, `bwrap` or `none`. Windows and macOS keep the caps the
process runner holds on the tree. `Proof.MakeProfile` runs outside the sandbox: its inputs are the pinned official
releases and Mathlib's cache by digest, and it needs the network.

**`Proof.MakeProfile`.** A revision other than the `check` profile's needs a replay profile. A node makes it from
its pins (a Lean version and its commit, a Mathlib commit): the revision's official Lean release, by the SHA-256
GitHub states for its asset, and Mathlib's compiled files fetched by Mathlib's own cache tool (`lake exe cache get`,
with `HOME` and the caches in the job's folder) at that commit, unpacked by the revision's `leantar`. It returns a
`proof-profile/1` document: the release's archives for every platform with their digests, every packed file of
Mathlib's cache by its key, SHA-256 and size, and the manifest of the unpacked files. A node that did not make it
takes the document (`Proof.PrepareProfile` with a `ProofProfileRef`) and fetches the packed files by key from
`https://cache.mathlib.org`, each held to its size and SHA-256 before it is unpacked, and the unpacked files held
to the manifest; the fetch shows its progress in bytes. A document is held to the rules a fetch depends on before
anything is fetched (`Profile/ProofProfileReplay.cs`).

Mathlib's tool needs `git`, with which `lake` fetches the revision's packages, and `curl`, with which it fetches the
files. A machine's own are taken when it has them, the first of its path that work (`Profile/ProofProfileProgramSearch.cs`).
A Windows machine without a git, as most at home are, fetches MinGit, the portable build of Git for Windows
(`Profile/ProofProfilePartGit.cs`): from its publisher's release, held to the pinned SHA-256, size and list of files,
into the store, where it stays. Nothing is installed and no path of the machine's is changed; the tool's own environment
names its folder. One is pinned for `win-x64` alone, the one Windows platform the controller has a toolchain for. On Linux
and macOS git is the machine's or there is none. macOS has a
`/usr/bin/git` in either case, a stub that opens a window which offers Apple's developer tools where they are not installed:
it is never started before `xcode-select -p` has named a folder of them that holds a git. Whichever git it is reads no
settings of the machine's or its user's (`GIT_CONFIG_NOSYSTEM`, `GIT_CONFIG_GLOBAL`), so a proxy that is set there alone is
not used. The job's own settings turn off the maintenance git begins by itself behind a fetch, whose files have longer
names than the folder is measured for.

A machine that cannot make a profile says so before it fetches anything but the release's description, some tens of
kilobytes (`Node/ProofProfileMakeMeans.cs`): the folders' depth, `git` and `curl`, and then the disk of the whole work
at once, since the description says how large the release is: the toolchain and the portable git, the tool's own folder
(1 GiB: the checkout, its packages, the tool's build, the packed files), and the library unpacked, by the `check` profile's
figures, about 14 GB where one volume holds it all. It is asked for once more when the packed files are there and their size is
known, and a program that finds the volume full ends the work with the same `disk_insufficient`.

## The host before a run

| Activity | Given | Returns |
|---|---|---|
| `Proof.Preflight(items, options)` | a `Blob`: an item set of JSON lines; a `ProofCheckOptions` | a `ProofCheckPreflight`: what the two come to |
| `Proof.Split(items, options)` | the same | a `ProofBatchCollection`: the packages of the taken items, each a blob in the host's store and its reference |
| `Proof.PlanPreparations(profile)` | a `String`: the profile's id, or empty for the controller's own | a `StringCollection`: the profile's id, once for each machine that can take `Proof.PrepareProfile` |
| `Proof.Capabilities()` | nothing | a `Blob`: the capabilities document, `proof-capabilities/1` |

`Proof.RuntimeDiagnostics()` in a job describes the process that runs the job: the host.

Three scripts stand around a run, and a fourth is the run (below). They come with the controller, in the package
[`OutWit.Controller.AI.Proof.Scripts`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Scripts/README.md),
and run on a server that has the Grid module:

```
ProofPreflight(Blob:items, ProofCheckOptions:opts)
ProofPrepareProfile(String:profile)
ProofRuntimeDiagnostics()
```

### The preflight

`Proof.Preflight(items, options)` says on the host what an item set (a `Blob` of JSON lines) and a run's
options (a `ProofCheckOptions`) come to before anything is sent to a machine, as a
`ProofCheckPreflight`: the published `proof.checkPreflight@1`. It reads the set once, by the model's
reader, as a run reads it, and asks no machine.

- **Options** out of range are said by their names, and the set is read all the same with each such
  option at its default. Two more things keep a run from starting (`ProofPlanOptions`): a profile that is
  not the controller's, and a permitted axiom the profile lacks. The comparator asks the challenge's
  export for every axiom a policy permits, and the exporter cannot export one that does not exist, so
  under such a policy nothing could be confirmed. The axioms of the profile are pinned
  (`ProofProfilePins.Axioms`: the standard three and `sorryAx`); a test reads them from Lean with the
  profile imported. To name `sorryAx` or an axiom of a native evaluation is no problem and permits
  nothing; the preflight says so.
- **Packages** (`ProofPlanPackages`): one pure function of how many entries a fan-out sends and of how many
  machines each package goes to; neither the pool nor the challenges have a part in it. The entries are dealt
  in their order, entry `i` into package `i mod P`, so the packages differ by one entry at the most and none
  holds the hard end of a set or all the attempts at one theorem when they stand together in it. With `F` =
  `n` times the copies `/ 128` rounded up, but at least 64 for the items (one machine a package) and 8 for
  every other fan-out (two or three), and 256 at the most, `n` entries make `P` = `n / F` packages, rounded
  down, and never fewer than it takes to have 256 at the most in each; the confirmations keep a challenge's
  together, at most as many a package as that cut's largest. A fan-out of copies waits for every copy, and a
  machine holds one copy of a package at the most: in one package, the slowest machine given a copy works
  through all of it while the others wait, so the copies are cut small and spread by the machines' rates. The
  least of 64 is what a pool of sixteen processes needs (each imports the profile again a package); the least
  of 8 keeps a package's own cost, about ten seconds on a machine of one process, under a tenth of its time
  there, and two such packages keep a machine of sixteen processes busy. No cut does better than this: every
  machine runs at most one copy of each entry, so with one fast machine and two slow ones the slow ones run one
  copy of every re-checked item and of every challenge between them. Only more machines, or fewer entries checked twice,
  make that shorter.
- **What a run moves** (`ProofPlanTraffic`) is nearly all exports, and how many items will be accepted is
  not known before it. The figures are for a run in which every taken item is, made of typical sizes and
  marked as such: 44 MB an accepted item's export and 20 MB a challenge's, the medians over the golden
  set, which travel as 6.8 and 3.2 MB. A challenge's export is reckoned twice, for the two machines that
  make it; a challenge that goes out once more adds to that, as all work that is sent again does. A node packs an export with zstd at level 5, which makes it 6.4 times
  smaller: measured on forty golden items by the node's job of the workflow, on Linux and on Windows, which
  states the figures and holds the factor.

### The packages of a set

`Proof.Split(items, options)` (`ProofSplit`) reads the set once more, as the preflight read it. Each taken
item goes into a working file of the host's as it is read (`ProofItemSpool`), since how many were taken is
known at the end alone and decides the packages; then each package is put together, written, stored and
forgotten (`ProofPackages`). The host holds one package in memory, never the set. Options no run starts
under end the job before the set is read, and a set without a row ends it too; a set whose every row is refused has no
package, and its run is one of refusals. The same set gives the same packages, byte for byte; their tickets
and blobs are others each time. A cancel ends the split at the next row or package, and the working files go
however it ends.

### A profile ahead of a run

A machine makes the profile ready with the first package it is given, which takes some minutes of that
package. `ProofPrepareProfile` does it ahead: the host counts the machines that can take the preparation
(`Proof.PlanPreparations`), and Grid's fan-out gives each an entry. No machine is chosen or named: the entries
are alike, and machines that are not measured for an activity, as none is for this one, get one each. That is
a plan and no promise. A machine that comes or goes between the count and the fan-out, or an entry that is
sent again, leaves a machine with two entries, the second of which finds everything held, and another with
none; that one makes the profile ready with its first package. At most 1,024 entries are planned. A host that
cannot count its machines, a pool without one, and a profile that is not the controller's each end the job in
words. What comes back for each entry is what is held now, what it took, or why it is not held.

### The capabilities document

`Proof.Capabilities()` writes what a form needs without a run: the versions, the profile, the options with
their defaults and ceilings, the limits, every list of words, the caps' figures, what each activity needs of a
machine (read from the activities themselves), and the pool in totals when the host can say them
(`ProofPool`): the machines that can confirm, and those that measured themselves on the profile, which is not
a count of those that have it in place. How much of a machine is free the host does not know, and the document says null. Nothing in it tells
one machine from another.

## A run

`ProofRun(Blob:items, ProofCheckOptions:opts)` checks a set and gives four documents: `results`, `report`,
`integrity` and `provenance`, each a `Blob`. The script is nine fan-outs, one after another; one with nothing
to send is empty and costs nothing.

| | Fan-out | Sent | Machines each | What it holds |
|---|---|---|---|---|
| 1 | `items` | `Proof.CheckBatch` | 1 | every taken item |
| 2 | `repairs` | `Proof.CheckBatch` | 2 | the items without an answer: a package lost, a node's fault, a program that did not end by itself |
| 3 | `rechecks` | `Proof.CheckBatch` | 2 | of the settled answers that rest on one machine, a sample of the acceptances and one of the others; and every acceptance whose export another item's settled answer has as well, unless they are one solution under one challenge key |
| 4 | `disputes` | `Proof.CheckBatch` | 3 | the items whose copies of 2 or 3 differ or are too few, those a re-check accepts and the first answer did not or does not accept where the first answer did, and the other items on one machine's word of a package of 1 in which a re-check found a lie |
| 5 | `challenges` | `Proof.ChallengeExport` | 2 | one for each challenge key with an accepted item to confirm |
| 6 | `rechallenges` | `Proof.ChallengeExport` | 3 | the challenges of 5 whose copies differ or are too few; nothing in a run whose machines all gave one export |
| 7 | `confirmations` | `Proof.ConfirmBatch` | 2 | one for each confirmation key: the items that returned one export for one challenge share it |
| 8 | `reconfirmations` | `Proof.ConfirmBatch` | 3 | the confirmations of 7 whose copies differ or are too few |
| 9 | `reviews` | `Proof.CheckBatch` | 3 | the accepted items whose export two machines refused at the pre-check of its confirmation, in 7 or 8; nothing in a run without such a refusal |

The activities between them run on the host and are sent to no machine:

| Activity | Given | Returns |
|---|---|---|
| `Proof.Begin(items, options)` | the set and the options | a `Blob`: the run's ledger, with nothing in it yet |
| `Proof.Take(run, fanOut, packages, results)` | the ledger, the fan-out's word, what was sent and what came back | the ledger with it |
| `Proof.Plan(run, fanOut)` | the ledger and the next fan-out's word | a `ProofBatchCollection`: its packages, none when there is nothing to send |
| `Proof.Settle(run)` | the ledger with every fan-out | a ledger that names the documents and holds no answer any more |
| `Proof.Collect(run, document)` | the settled ledger and `results`, `report`, `integrity` or `provenance` | a `Blob`: the document |
| `Proof.Forget(results)` | the collection of what the machines returned | the same collection, empty |

An activity called out of the run's order, or with collections of another fan-out, ends the job and says so.

### What comes back

A machine's word is a claim. `Proof.Take` reads every result once and holds it to what was asked: the ticket and
the package the platform says the result came back for, the reference's form, the blob's size and digest, exactly
the package's entries, each row to one the controller's own node could have written of its entry (its words
from the vocabulary, an export only beside `accepted`, the axioms sorted, the heartbeats and the seconds within
what the options allow, a message within its bound and normalised), and the exports of the rows to those the
reference names, no more and no fewer. What does not hold is counted by its reason
and is no answer; nothing a machine returns ends the run. A failure of the host's own files does, and the activity
can be run again over the same ledger. Two things end a run before its end: every machine that was given the items
and then the repairs said it could not work on them (another version of the controller, no Lean), which is said with
the machines' codes instead of as a thousand rows without a result; and Grid's own failure, when a fan-out finds
no machine at all.

Which package a result came back for is the platform's word, not the machine's: Grid 1.4.0 and later says it, and
the manifest asks for 1.4.0 or later. Results the platform binds to no package (an older Grid) are read and settled
all the same, but no answer then rests on two machines: no row is `complete` or `verified`, the report's
`run.binding` is `unbound`, the integrity document raises `not_bound` and `machines_below_two`, and no copy is
counted as a lie.

What a machine can make the host hold is bounded (`ProofIntakeBounds`): at most one answer more than was asked for
is read of a package; the rows of a package are at most 256 KiB and 8 KiB an entry; a fan-out keeps at most 1 GiB
of result blobs, and what is over it is no answer. An export is never read by the host: it is a blob's id, a digest
and a size that travel on to the machines that confirm it, which hold the blob to all three.

### The ledger

The ledger is a small blob, written anew by every `Take`: the set, the options, the samples' seed, what each
fan-out came to in numbers, and the blob of each fan-out's records, which is written once. A record is one entry
with its answers in the order of their content. Nothing in a ledger follows from when an answer came or from where:
the same answers in any order give the same ledger and the same documents, byte for byte.

### What settles an item

Two answers are the same when their verdicts are, their axioms as a set are, and for `accepted` the SHA-256 of
the exports is (`ProofAnswerKey`). Two equal answers of two machines in one round settle an item. What two do not
settle goes to three more, and two equal ones of those with no tie do; an item that they leave open keeps its
one answer when nothing contradicts it (`one_copy`) and is `disputed` otherwise. Two answers on either side of the
budget are a flip: both can be honest, and the report lists them apart. A lie is an answer that contradicts the
one two machines settled, and is no flip.

A re-check of two settles an item, for the first answer or another, unless an acceptance is on either side and the
two do not repeat it: an acceptance is what a machine gains by, and what a confirmation then rests on, so that goes
to three more. One machine answers a whole package of the first fan-out: where a re-check finds a lie in one of its
answers, every other item of that package that rests on its word goes to three more as well
(`lie_in_package`), once, since there is one round of three. That is at most 255 items for every package a lie is
found in (a package of the first fan-out holds 256 at the most), each on three machines; the documents name no
package.

An acceptance whose export another item's settled answer has as well is checked again whatever the samples take
(`ProofPlanSharedExports`): a machine that gives a false proof the export of another attempt at the same challenge
gives an export that proves the statement, so its confirmation holds, and only two machines that elaborate the item
anew can tell. Where every such item has the same challenge key and the same solution, byte for byte, nothing is
checked: one text under one challenge makes one export. The same solution under another key (other `open` names, or
another challenge text of the same statement) may fail where the other succeeds, so it counts as another text. An export of a proof the liar made itself, which no other item has, is found only where the sample takes
the item.

The re-checks and, with `confirm: sample`, the confirmations are samples (`ProofSample`): the rows of the
lowest SHA-256 of the sample's purpose, the run's seed and the row's index. The re-checks are two samples, each of
`recheck_rate` and at least 50: one of the accepted items on one machine's word, one of the others. The seed is 32 bytes of the system's
generator, drawn when the repairs are in and not before, so that no machine can tell while it answers which of its
answers will be looked at again; the report names it, and a reader makes the samples again from it.

**At `recheck_rate` 0** nothing is checked again by chance, and the run's documents say so (`report.run.options`). A
verdict on one machine's word that is no acceptance is then never looked at: a false rejection stands, and an honest
item that a node rejected, or said anything else than accepted of, stays so, with no alarm. A false acceptance does
not pass that way unseen. An export that another item has as well is checked again whatever the rate. An export the
pre-check refuses (another challenge's, say) meets two refusals at its confirmation and then the reviews (below), which
settle the item. An export of another statement that passes the pre-check is refused by the comparator: the row stays
accepted, never verified, with the alarm `accepted_confirmation_refused`. What passes is what no confirmation can see:
an export of another valid proof of the same statement that no other item has, the liar's own. That is found only where
a sample takes the row, so at rate 0 never.

**What no machine can decide.** A machine that rejects an item the honest machines cannot decide, because their
programs run out of time on it, is believed at any rate: their timeouts are no answer, so its rejection stands on its
one copy (`settled_by: one_copy`, `partial`), with no lie and no alarm, where the row would say `undetermined` with
`timeout`. It can write an error into the row or none. An honest rejection without an error exists too: the solution's
theorem not in the environment, with no error from Lean (`ProofCheckClassifier`), so the controller cannot refuse the
one row without the other. Neither is an acceptance.

An accepted item is confirmed on the export its settled answer gave, against the export of its challenge that two
machines made alike (below). Every acceptance is confirmed in the run's one fan-out of confirmations, also one that
a re-check found and three more machines settled: the package of the dispute round checks the item, and carries no
confirmation of its own. Without two such exports of the challenge, or without an export of its own, its confirmation is
`unavailable`, and so is that of every item whose proof rests on a native evaluation, which the comparator
does not take: such a row is never `verified`, and the report says it.

A confirmation the comparator refused leaves the item as it was: accepted, `unverified`, with the alarm
`accepted_confirmation_refused`. Nobody is called a liar for it, since the comparator judged an export and not the
item, and an item can fail it by a matter of its own. A refusal at the pre-check is another thing: the checker ran the
same pre-check over the same bytes before it returned them, so no honest checker returns an export it refuses. Where
two machines of one round of the confirmations, each bound to its package, refused an export so and the confirmation
settled as that refusal, every item that returned that export goes to three more machines once the confirmations are
in: the last fan-out, the **reviews** (`ProofPlanReviews`). In a run without such a refusal it sends nothing. Their
round settles the row as the round of three does, and is the row's last word, also over a round of three before it:
two equal answers with no tie settle it, the answers against theirs are lies (the checker's acceptance among them,
also where they accept the item with another export: the checker's was none an honest machine makes), and the
integrity document lists the row among its disputes, with the cause `precheck_differs` and the verdict it stood on
before. Three that do not agree leave it `disputed`, never accepted. Too few answers settle it as they do in the round
of three: `disputed` where one contradicts the acceptance; where none came, or none that does, the acceptance stays as
its confirmation left it, refused and `unverified`, with its alarm, and the dispute is listed with `too_few_copies`.

Where the three accept the item, it is a true one whose checker returned an export no honest machine makes. The row is
accepted with their answer and their export, and that export is not confirmed: the confirmations were before them, and
a run sends nothing twice. So the row's confirmation is `unavailable` and it is `unverified`; the integrity document
raises `machines_below_two` beside `lies`, and its dispute of the row, `precheck_differs`, says why. Such an item costs
its verification, and every item reviewed costs three more checks.

Under `confirm: sample` the reviews send nothing: the documents hold the rows whose confirmation was asked to the
sample the run's seed draws of the accepted rows as the results state them, and a row the reviews settled to another
verdict would leave the rows that sample was drawn from. There an acceptance whose export was refused at the pre-check
stays refused and `unverified`, with its alarm.

### A challenge's export: two machines, then three

A challenge's export is the same bytes on every platform, so two equal digests of two machines settle it
(`ProofChallengeRuling`). Two machines are asked. A challenge whose two exports differ, or that one machine or both gave
none for, or that more answers came back for than were asked, goes out once more, to three, and two equal exports of those with
no tie settle it. There is no round after that: what three machines leave open has no export, and the confirmations
of its items are `unavailable`.

The second round asks three machines and not one. A fan-out is dealt to machines of its own, which may be those of the
fan-out before, and nothing says which they are. A single further copy could be the second one of the machine that
lied, and its lie would then have two equal answers. Three copies of one fan-out are on three machines, so each round is
settled by its own answers alone, as the items' and the confirmations' second rounds are.

Before there was a second round, three machines were asked at once. What that guaranteed holds, for the same reason: no
export is settled without two machines that made it, each bound to its package. Case by case:

| What the machines do | Three at once, as it was | Two, then three where they leave it open |
|---|---|---|
| all are honest | three equal exports settle it | two do |
| one gives another export | outvoted two to one; the lie is counted, and `challenge_export_disagree` raised | where it is one of the two: the two differ, and it is outvoted among the three, or is none of them; every lie it told is counted and the alarm raised. Where it was not asked there is nothing to find |
| one gives none | the two others settle it | three more are asked, and settle it |
| one gives another and one gives none | one against one: nothing is settled, and the items stay unverified | three more are asked, and two honest ones settle it |
| all give another | nothing is settled | the same, after the second round |
| two give the same false export | it is settled, two to one, with the alarm, which an honest third machine's export raises | where the two asked are those two it is settled and nothing is said; where one of them is, the three are asked, and it ends as before, with the alarm |
| more answers come than were asked for | none of them counts: nothing is settled | three more are asked; more again, and none counts |
| the pool has two machines | their two exports settle it when they are equal | the same |
| the pool has one | nothing is settled | the same, after a second round that cannot help |

In two cases the new shape settles what the old one could not. In one it says less: **two machines that lie together
about one challenge**, and are the two that were asked, are believed in silence, where a third machine's export would
have raised an alarm over theirs, which was settled all the same. Alone that costs true proofs their verification: two
honest machines refuse their confirmations, with the alarm `accepted_confirmation_refused`. With a lie about an item
beside it, it verifies a false proof: one of the two accepts the item with a proof of another statement, and both
return that statement as the challenge's. Two such machines could do as much before, as silently: the two that are asked
for a confirmation and both give it are believed. So what a run rests on is what it was, that no two machines given
one package lie together.

A machine returns an export by its digest and a blob, and a blob can be broken where the digest is right. A
confirmation that could not take its two blobs is asked with every other pair of the first two blobs of either export
(`ProofPlanConfirmations.Pairs`), so one machine that returned a broken one of each spoils no confirmation.

### The documents

`Proof.Settle` reads the set once more beside the ledger, writes the four documents, reads them back and holds
them to each other with the model's validator, and stores them only when they hold. Documents that do not are a
failure in words. A document is one blob, which can be 2 GB at the most; a set whose results are larger fails by
name, and is checked in two parts. What each document says is in
[`docs/application.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/application.md).

Between the fan-outs the person who started the run reads which step it is at, what is sent and how many items have
an answer, and at the end what the run came to and the alarms its integrity document raises.

## A replay on the host

`ProofReplay(Blob:manifest, Blob:challenge, Blob:project, ProofReplayOptions:opts)` certifies one submission (a
`proof-replay-manifest/1`, a `proof-challenge/1` of the job's owner, and the export or the archive of compiled files
the manifest names) and gives four documents: `certificate`, `report`, `integrity` and `provenance`, each a `Blob`.
`ProofReplayPreflight(Blob:manifest, Blob:challenge, Blob:project, ProofReplayOptions:opts)` says what they come to
and asks no machine (`Proof.Preflight` in its replay form): the manifest and the challenge read within their bounds
(16 MiB and 8 MiB), the challenge's modules held to the rules of a challenge, the blob's size and SHA-256 in one pass,
an export's first line, the profile it needs and the caps its copies will run under. It refuses `allow_native`,
`stages` other than `full` for the export form, a solution module the compiled form does not list, theorems that are
not the manifest's, a blob that is not the one named, and a cap past the ceilings of 24 GiB and 8 hours
(`cap_over_ceiling`); `Proof.Begin` refuses the same before the ledger is written.

The script is five steps, each planned once from the ledger and sent once to two machines (`Grid.Replicas(2)`); the
packages whose answers were short or differ go once more, in the step's second fan-out, to three. A step with
nothing to send is empty and costs nothing.

| | Step | Sent | When |
|---|---|---|---|
| 1 | `profile` | `Proof.MakeProfile` | the revision is not the `check` profile's: the profile made with Mathlib's own tool; the host settles it when two manifests are equal and writes its `proof-profile/1` document, which every later package names |
| 2 | `challenge` | `Proof.ChallengeExport` | always: the challenge elaborated and exported on the revision's profile |
| 3 | `export` | `Proof.ExportCompiled` | the compiled form: the export made from the files and the comparator's statement check alone on it; its settled refusal ends the run here, whatever `stages` |
| 4 | `modules` | `Proof.ReplayModules` | `stages` `fast` or `both`: the modules in batches across the group's width |
| 5 | `full` | `Proof.Verify` (`Proof.Compare` or `Proof.Kernel` by the package) | `stages` `full` or `both`: the comparator and nanoda on the export, in one fan-out, under caps from the verified sizes |

The fast stage's batches (`ProofReplayBatches`) are as many as the machines the host's planner counts for
`Proof.ReplayModules` (never which machines), each a run of the manifest's modules in its order, every module in
exactly one, the sizes within one of each other: 794 modules over ten machines are ten batches of 80 and 79. When the
host cannot count, a batch holds 64 modules; there are never more batches than modules nor than 1,024.

The activities between them run on the host: `Proof.Begin(manifest, challenge, project, options)` (the ledger),
`Proof.PlanReplay(run, round)` (a round's packages, none when there is nothing to send),
`Proof.SettleReplay(run, round, packages, results)` (the ledger with the round's answers),
`Proof.Certify(run)` (the documents, held to their schemas' validator), `Proof.Collect(run, document)` and
`Proof.Forget(results)`. A round called out of order, or a package that is not one its plan makes, ends the job.

### What settles a verification

`Proof.SettleReplay` holds every answer to its package (the ticket, the digests the package named, the rows of a batch
to its modules) and keys it (`ProofReplayKeys`): a profile by its manifest's SHA-256, its document and its counts; a
challenge's export by its refusal, its pre-check's verdict and counts and its SHA-256 and size; the compiled form's
export by the same and the challenge's export it read; its statement check by the outcome, the normalised message
and `axioms_used`; a batch by every module's outcome and refusal; `compare` and `kernel` by the outcome, the refusal,
the pre-check, the input digests and the axioms used. Two equal keys of the first round settle a package
(`ProofReplayRuling`). Keys that differ, or answers short, send it once more to three; the answer two of those give,
leading the next by more than a tie on two machines, settles it, or the dispute stands. A completed copy against the
settled answer is a lie, counted once a copy. A copy that did not complete is never a lie nor a rejection; two of
the first round that ended alike (the same execution, the same normalised message) are the package's fault: it is
not sent again and ends without an answer. A package no machine can hold (`memory_insufficient` on every copy, the
second round's too) gives a certificate whose execution is `unavailable`, its outcome `undetermined`, a sentence that
names the verification and the memory no machine had free (the cap its packages ran under, or, where they had none,
what its work needs of a machine), and the faults counted in the integrity document. An
archive the nodes refuse is the certificate's refusal `compiled_invalid`; `load_error` is Lean failing to load a file
the nodes took.

The certificate combines the steps by the model's one settlement: a kernel's acceptance stands only beside the
comparator's settled acceptance; Lean's kernel rejecting (in `compare`) where nanoda accepts is `kernels_disagree` and
the kernel verification `disagree`, never a rejection; the fast and the full stages settling opposite answers is
`stages_disagree`; copies that made the same export and disagree on its statement check are
`statement_checks_disagree`; two machines that made a profile or a challenge's export that differ are
`profile_disagree` and `challenge_export_disagree`. A fast-only run accepts only with the statement check's pass;
under `full` and `both` a pass claims nothing, the comparator checks the statement again. Answers the platform bound
to no package (a Grid before 1.4.0) settle, and the certificate claims no two machines (`unbound`). No document names
a machine.

## Tests

The tests of `OutWit.Controller.AI.Proof.Tests` hold the classifier, the report's form, the
reader of Lean's output, the normalisation of messages, the process runner and its file of
standard output, the pool, the degree, the page files' growth and the admission on Linux, macOS
and Windows without Lean: the pool with a stand-in of the loop (`Pool/fake_repl.py`, run by
Python), every way a pooled process can fail among it, and the loop's forms with its answers as it
writes them (`Pool/Fixtures`); the export with a stand-in of the exporter (`Lean/fake_export.py`);
the admission over a machine whose figures a test sets; the challenge key against an encoding
made apart from it; the table of the comparator's endings against its real endings
(`Confirm/Fixtures`) and against every shape it does not name; a confirmation with a stand-in of
the comparator (`Confirm/fake_comparator.py`), every refusal of its inputs among it;
the cut of a run into packages, for every number of items up to 70,000, the packages of a set read as
a node reads them, and the preflight of a set; the capabilities document against its schema and the
activities; the preparation of a profile made of small archives. The activities run through the engine's
real plugin loader and a node of its own, with stand-ins for Lean: from items to confirmations, every
refusal of a package, a cancel in the middle, a machine with no room, the benchmark, and what machines
of three sizes are offered. The benchmark's rates are held to the seconds an entry of a measured run on four machines of
degrees 14, 7, 2 and 1, with stand-ins that take what those machines' programs took. The module is loaded, in a process of its own, by a host whose engine has the
cache storage and by one whose engine has not. On the build server, on Linux, Windows and macOS, the model, the
controller and the scripts are packed from the build into a local feed, and a project that takes the controller and
the scripts, as a server does, is built against it: its output holds the six scripts and one module, byte for byte
the one the build staged, which the same host loads and lists the activities of. The scripts run from their files through the same loader
with Grid's fan-out, a preparation reaching each of one and of five machines once; and a set goes through the
host's packages to the machines and back.

Whenever a job the engine runs in these tests ends, every variable of it is held to what a server does with it once
the job is done: its value written with MemoryPack by the type it has, the engine's formatters registered, and read back
the same by the type its key names. And every call of the controller that sets a variable is read from the compiled
assembly: a collection is set only through the one place that copies it to a list, and every other value, and every
item of such a list, is of a sealed type of the model or a value of the system, never an interface or an object.

A run is held in three ways. Its rules are tables of short words, an item's answers round by round beside what its
row says, each with the case beside it that goes the other way; and forty random runs, in which no item is in two
packages of one fan-out, nothing settled is sent again, every accepted item ends with a word on its confirmation,
and the same answers in another order give the same documents, byte for byte. `ProofRun` runs from its file on one, two, three and
seven in-process machines with stand-ins for Lean: an answer lost, a machine that leaves and a cancel in each
fan-out, and one lie at a time, each test saying what a lab reads afterwards, the lies a run cannot see among them.
And its cost: every activity of the server over ten thousand items, with its time and its memory in the log, and in
a job of its own over the largest set there can be, a million items and four gigabytes.

On the build server the tests of the category `Lean` run Lean 4.36.0 with
Mathlib v4.36.0 on Linux and Windows, in four parts on each, each a job of its own: the 646 items
of the golden set through this code on the fresh path, each held to its verdict and every accepted
item exported and its export held to the pre-check, and a message that names the machine's folders
kept without them; the same items through the pool, each held to its verdict, the accepted ones
exported as the pool path exports them, after a measurement of what one, two and three pooled
processes hold of the machine; the challenge of every key of the set elaborated alone and
exported once; every item the list holds to `accepted` checked, exported and confirmed against its
challenge's export, after the drills of a confirmation: sixteen endings provoked from the comparator
alone and held to the fixtures, and the same kinds of pairs confirmed (a changed statement, another
definition under a primitive's name, an axiom outside the policy, a native evaluation the job allows,
a proof of another type, a cut export, a challenge's export of another policy, a constant missing,
another valid proof in place of an item's); no kept message of any of them naming the machine. The rows of every part are
compared afterwards: the pool against the fresh path, Linux against Windows, every export's
digest on both paths and both platforms, any difference a failure. Beside them: a pooled process
ended from outside in the middle of a part of the set; items of one pooled process that must not
see each other; the loop's answers held to the fixtures; items written for the report's form;
what Lean does with the constructs the language layer refuses; the lexer of the language layer
against Lean's own reading of texts, with no spelling the layer refuses read by Lean as a token
where the lexer read something else; the layer's tables against the profile's token table, with no
gap; and the pinned axioms against the profile's.

Beside these, the module as it is shipped runs in the engine on a profile it prepared itself, with Lean:
on Linux and Windows a package of 40 items of the golden set through `Proof.CheckBatch`, held to the
list's verdicts and to the digests of the exports the parts above make; its challenges through
`Proof.ChallengeExport`, held to theirs; every accepted item's export confirmed through
`Proof.ConfirmBatch`; a package cancelled while Lean runs; the benchmark, each of its rates beside what packages of those items take. On Linux nine of those items go
through `ProofRun` on three nodes of the machine, every ending of an item among them but a cap's, and the four
documents, held to the same lists, are kept as the artifact `proof-run-documents`. On the first two and on macOS: a
confirmation with nothing on the machine's path, the same one without the controller's `which`, the
confirmations' rate, and a machine too small for the library.

The making of a replay profile is held without Lean by what is asked of a machine before it, and in which order: each
lack with its word, and what the server was asked for until then; which git is taken, Apple's stub never started where it
would open a window; the portable git as a part of the store, its archive taken as a stranger's; and the full disk, in the
words of each program. The compiled form is held without Lean by the archive's rules, each with its refusal; the endings of the exporter,
of `leanchecker` and of the statement check; a replay with a stand-in of `leanchecker` (`Compiled/fake_checker.py`)
that replays a module's whole prefix as the real one does, every module still once; the store's keeping of replay
profiles; a replay profile's document and a Lean release's description; and the rules of a compiled form's package.
With Lean, the workflow `ai-proof-compiled.yml` builds two public projects from their pinned commits, their
compiled forms and their challenges' exports kept in the workflow's cache by their pins: one on the `check`
profile's revision, the other on another, whose replay profile `Proof.MakeProfile` makes on Linux, on Windows and on
Windows with every git hidden (the three documents must be equal) and every other job takes by that document. A
making is watched for the disk it takes, which must be within what is asked for. A Linux machine whose git is put away, a
macOS one without Apple's developer tools, and a volume of 4.2 GB refuse it in moments. On Linux, Windows and macOS each
project goes through `Proof.ExportCompiled` and `Proof.ReplayModules`: the export's bytes the pinned ones, the same
on the three platforms, the statement check `passed` with the standard axioms, every module accepted, once.
Doctored copies of the projects (a statement's wording, a shadowing constant, a changed definition, an axiom outside
the policy, `sorry` in a lemma, the theorem removed) are accepted by the replay and refused by the statement check
as `lake comparator`, run beside it on the same exports, refuses them; an `.olean` cut short is never a rejection
(`load_error` when it is cut in its header, `crashed` when it is cut in its data); a capped export and a capped
replay end `memory_cap` or `timeout` with nothing left running. A small project of core Lean
(`Compiled/Real/probe.py`) goes through both on the three platforms with two copies whose proof only Lean's kernel
rejects, a lemma added without the kernel, once in the root module (replayed under a name of its own) and once in a
leaf: the replay rejects exactly that module, under its own name, and accepts every other; the pre-check and the
statement check, which run no kernel, pass the export; `lake comparator`'s kernel rejects it. A manifest that names
a module of the library or of the toolchain is refused by both activities before any program runs. By dispatch
alone, a large project built in the job goes through both on a Linux runner of 16 GB.

A replay on the host is held without Lean through its activities with machines a test answers for: each form and
each `stages` to its certificate, a revision's profile made and settled first, the batches across the width, a lying
copy of each verification outvoted and counted, a copy short of an answer sent again, copies that crashed alike,
packages no machine can hold, the kernels and the stages that disagree, the statement check's refusal ending the
compiled form before any kernel, the unbound path, and the preflight's refusals; every document held to its schema
and to the validator. The same machines answer `ProofReplay` as it ships, run from its file through the engine's
loader and the real Grid on three in-process machines, the packages and the answers written as they travel: each form
to its certificate with every package on two machines, a copy of either verification that disagrees sent once more to
three and settled, a refusal at the profile, at the challenge and at the compiled files with nothing sent after it, an
export whose caps pass the ceilings, an answer lost in each step, and a cancel in four of them, after which nothing is
sent and nothing is left on the host's disk. With Lean, the workflow `ai-proof-certify.yml` runs `ProofReplay` as it ships on three nodes in
one process with the real Grid: a public project in the export form and in the compiled form with each `stages` on
Linux, Windows and macOS; on Linux another revision, whose profile two nodes make and the host settles first: a small
project of core Lean built on that revision's Lean is certified, Carleson's export is certified against Carleson's own
challenge file as the project wrote it (Lean's module system, its structures, classes, instances, attributes, options
and notation, its three theorems: accepted, complete, two kernels; the certificate says the challenge defines notation
of its own), and the same file with one definition changed ends `statement_mismatch`; on Linux every copy of a
challenge's export ran its programs in our bubblewrap;
and on Linux the doctored set (a statement replaced by `True`, another wording, a changed definition, an axiom outside the
policy, `sorry`, the theorem removed, the export cut short, a proof only the kernel rejects) to the certificates the
documents' contract gives, and the pre-check's `axioms_used` held equal to the statement check's on the projects and
their doctored copies. Then, on Linux, a reader re-checks the run's certificates alone (`Certify/Real/reader.py`, with
the certificate, the challenge and the project's blob and nothing of the controller): it holds the certificate's
commands to the lines derived from its recipe and every digest a step reads to an earlier check, runs the recipe step
by step from an empty folder, and holds its comparator's and nanoda's endings to the certificate's: the public project
in both forms, the proof only the kernel rejects, and Carleson on another revision's Lean, each with its seconds and
disk.
