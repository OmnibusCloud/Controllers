# Proof: what the controller can do

A reference for building on the Proof controller: what goes into a run and what comes out, the
bounds of every input, the options with their defaults and ceilings, and every closed list of
words the documents are written with. An application starts from
[application.md](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof/docs/application.md):
what each document means, what a lab can rely on, and when a run is alarming. The schemas beside
this page are the contract of the documents; the capabilities document (`proof-capabilities/1`)
states the same figures and words for a form that has no run.

A `check` run exists: the script `ProofRun`, and `ProofPreflight`, `ProofPrepareProfile` and
`ProofRuntimeDiagnostics` around it, the last of which gives the capabilities document. A `replay` run exists too:
the script `ProofReplay`, which gives the certificate, the report, the integrity document and the provenance, and
`ProofReplayPreflight` before it; the fast stage's batches are as many as the machines that can take one (64
modules a batch when the host cannot count them, 1,024 batches at the most).

## Contents

1. What Proof is for
2. At a glance
3. The options
4. The limits
5. The caps of a replay
6. The words
7. The capabilities document

## 1. What Proof is for

Checking Lean 4 proofs on the machines of a group that trusts them. In `check`, many short
candidate proofs (a dataset's, an agent's) are elaborated against a pinned Mathlib, each verdict
measured in heartbeats, and every accepted proof's export confirmed on two more copies, at least
one of them on a machine other than the one that checked it. In `replay`, a built Lean project is
certified: its export is held to a structural pre-check, its theorems to the job owner's
challenge by the comparator, and its whole closure replayed from the axioms in two kernels, Lean's
and nanoda, each on two machines. A certificate states three outcomes and five dimensions and how
a reader checks it alone.

Proof runs the code it is given. It is off by default and runs only on machines whose platform
admin or own user accepted it.

## 2. At a glance

| | `check` | `replay` |
|---|---|---|
| Input | an item set: JSON lines, a challenge and a solution an item | a manifest, a challenge, and the project as an export or compiled files |
| Output | `proof-results/1` (a row an item), `proof-report/1`, `proof-integrity/1`, `proof-provenance/1` | `proof-certificate/1`, `proof-report/1`, `proof-integrity/1`, `proof-provenance/1` |
| Profile | the pinned check profile | the revision's, made on two machines |
| Kernels | Lean's, in the elaboration and in the comparator that confirms | Lean's in `compare`, nanoda in `kernel` |
| Settled by | one copy, a confirmation of two, a re-check of two (sampled, or for an export two rows share), a dispute round of three | two copies a verification, a dispute round of three |
| Platforms | `win-x64`, `linux-x64`, `osx-arm64` | the same |

## 3. The options

`proof.checkOptions@1` (`ProofCheckOptionsData`):

| Option | Name in the documents | Least | Default | Greatest |
|---|---|---|---|---|
| `Profile` | `profile` | | `lean-4.36.0-mathlib-fc4f59e5` | |
| `MaxHeartbeats` | `max_heartbeats` | 1 | 200,000 | 2,000,000 |
| `HardCapSeconds` | `hard_cap_s` | 1 | 60 | 600 |
| `PermittedAxioms` | `permitted_axioms` | none | `Classical.choice`, `Quot.sound`, `propext` | 64 names |
| `AllowNative` | `allow_native` | | false | |
| `Confirm` | `confirm` | | `all` | |
| `ConfirmRate` | `confirm_rate` | 0 | 1 | 1 |
| `RecheckRate` | `recheck_rate` | 0 | 0.02 | 1 |

`proof.replayOptions@1` (`ProofReplayOptionsData`):

| Option | Name in the documents | Least | Default | Greatest |
|---|---|---|---|---|
| `Stages` | `stages` | | `full` | |
| `PermittedAxioms` | `permitted_axioms` | none | `Classical.choice`, `Quot.sound`, `propext` | 64 names |
| `AllowNative` | `allow_native` | | false | |
| `MemoryCapMb` | `memory_cap_mb` | 0 | 0 | 24,576 |
| `WallCapMinutes` | `wall_cap_min` | 0 | 0 | 480 |

An empty list of permitted axioms permits none; `sorryAx` is refused whatever the list names, and
a native-evaluation axiom is permitted only by `allow_native`. A share of 0 is a value of its own:
`recheck_rate` 0 samples nothing; any other rate samples at least 50 rows a job of the accepted
rows on one machine's word and as many of the others (all, when fewer are eligible); 1 checks every
such row again. An accepted row whose export another row has as well is checked again at any rate. A replay's caps at 0 are computed from the export's size, per verification (section 5).
The export form takes `stages: full` only; the compiled form any. No option chooses a kernel or a
sandbox.

## 4. The limits

| What | Limit |
|---|---|
| Items of a check set | 1,000,000 |
| A check set | 4 GiB |
| A line of a check set | 16 MiB |
| An item's id | 1 to 64 of `A-Z a-z 0-9 . _ -` |
| An item's challenge | 16 KiB of UTF-8 |
| An item's solution | 64 KiB of UTF-8 |
| An item's open entries | 16, each 1,024 bytes |
| An item's tags | 256 characters |
| A replay's export | 16 GiB of NDJSON, 300,000,000 lines |
| A line of an export | 16 MiB |
| A number literal of an export | 100,000 digits |
| A term of an export | 16,384 deep |
| JSON nesting of an export's line | 16 |
| Entries the repeated-entry rule covers | 128,000,000 |
| A compiled form | 20,000 modules, 16 GiB |
| A replay's challenge | 16 modules of 64 KiB each |
| A replay's main theorems | 64, each name 1,000 bytes |
| A challenge's `maxHeartbeats` | 10,000,000 |
| A challenge's thread stack | 1,048,576 KB |

An item past a set's limit, or the line that passes its size, is written as a refused row, and the
rest of the set is not read. An export past the pre-check's limits is refused before any kernel
reads it, with the code of the rule (`line_too_long`, `literal_too_long`, `term_too_deep`,
`json_invalid`, `too_large`); past 128,000,000 entries, when its table fills, or when its looks
cost too much, the repeated-entry rule is left out and the export is still read
(`duplicates_checked` false, with why). A challenge may set only the Lean options
`autoImplicit`, `relaxedAutoImplicit`, `maxHeartbeats`, `maxSynthPendingDepth`, `maxRecDepth` and
`synthInstance.maxHeartbeats`.

## 5. The caps of a replay

Each verification of a replay runs under a memory cap and a wall cap on its whole process tree.
With the options at 0 the host computes them from the verified artifacts' sizes before it sends a
verification: the memory cap the larger of a floor and a share a gigabyte of export (`compare`
reads the two exports, `kernel` the solution's), the wall cap a base and a part a gigabyte; a
Windows node keeps a share of the machine's commit free beside it. The capabilities document
states the figures (`caps`), and every certificate states the caps each verification ran under. A
cap past the ceiling (24,576 MiB, 480 minutes) is the refusal `cap_over_ceiling`, never a
rejection; a cap or a crash is never a rejection.

A node takes a verification only when the memory it has available holds the whole memory cap now
(and on Windows its commit, beside the floor it keeps free); one that does not refuses the package
with `memory_insufficient` before it fetches anything. The `large` class of cap is an export of the
largest size taken: the shorter RH/GRH formalization, 5.17 GB and its challenge's 0.35 GB, is capped
at 13.54 GiB for `compare` and 11.90 GiB for `kernel`. Its `compare` needs a machine above 16 GB: the
memory a 16 GB machine has available (13.5-13.6 GiB on the hosted build runners) is on the edge of
that cap, so such a machine takes the package one day and refuses it the next. Its `kernel` runs on a
16 GB machine.

A Windows node takes a profile only when the paths of its files are short enough for Lean's programs: the folder the
controller keeps its profiles in may have up to 98 characters, which the client's default place has for a user's name
of 32. A machine with a deeper one answers `toolchain_unavailable` or `profile_unavailable`.

## 6. The words

Every closed list of words the documents are written with is in the capabilities document's
`words`, by these names, in the documents' order:

| List | Words of |
|---|---|
| `outcomes` | a certificate's, a stage's and a verification's mathematical outcome |
| `executions` | how a copy, a verification or a certificate ended |
| `assurances`, `assurance_reasons` | how completely the policy was met, and why not |
| `statement_integrity`, `axiom_integrity`, `kernel_verification`, `kernel_scopes`, `execution_integrity`, `source_provenance` | a certificate's dimensions |
| `challenge_sources` | who the job says wrote a challenge |
| `statuses`, `verdicts`, `row_executions`, `paths` | a check row |
| `confirmations`, `confirmation_codes`, `confirmation_scopes`, `counted` | a check row's confirmation and what a metric counts |
| `rechecks`, `recheck_reasons`, `expected`, `expected_agreements` | a check row's re-check, why it was re-checked, and its label |
| `settled_by` | how an answer was settled |
| `error_kinds` | the class of a check row's first error |
| `export_refused` | the structural pre-check's refusals |
| `sanitizer_codes` | the refusals of an item and of a challenge |
| `certificate_refusals`, `refusal_places` | the other refusals a certificate states, and where each is found |
| `bindings` | whether the platform said which package a result came back for |
| `dispute_causes`, `dispute_outcomes` | why a dispute went to three more machines, and how it ended |
| `results_refused`, `node_faults`, `no_result_codes` | results the host refused, the faults of a node, and why a row has no result |
| `rounds` | the fan-outs of a run |
| `verifications`, `pipeline` | the verifications, and the order a replay runs its steps in |
| `sandboxes` | the sandbox a copy ran in |
| `stage_states`, `stages`, `forms`, `confirm`, `compressions` | the options' and the stages' words |
| `profile_states`, `cap_states` | a profile and a cap at preflight |
| `duplicates_skipped_reasons` | why the repeated-entry rule was left out |
| `alarms` | what a person must look at |
| `degree_reasons` | why a node runs as many Lean processes as it does |

## 7. The capabilities document

`proof-capabilities/1` ([`proof-capabilities.schema.json`](proof-capabilities.schema.json)) holds
everything a form needs without a run: the sentence on trusted machines; the check profile (its id,
Lean version, Mathlib commit, and its release asset's SHA-256 and size) and the least Lean a
replay takes (4.35.0, its profile made on demand); the kernels with the verification each runs in
and its threads; the defaults and the ceilings of both options as numbers; the limits of section
4; the caps' figures; every list of section 6; per activity the least memory a node must report,
and the priority the controller's processes run at (below normal); the unit of a node's benchmark;
the platforms; and, when the server can say, the pool in totals (`pool`, null otherwise): the nodes that
run Proof, which are those that can confirm; those that hold each profile, which are those that measured
themselves on it; and those with each class of cap free, null when the server does not know how much of
them is free. Never a node.

`Proof.Capabilities` writes it on the host, for the script `ProofRuntimeDiagnostics`. In this version
`kernels` names Lean's, in `compare` on one thread, and nanoda, in `kernel` on four; `with_cap_free` is null.
