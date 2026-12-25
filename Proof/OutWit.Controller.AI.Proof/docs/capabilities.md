# Proof: what the controller can do

A reference for building on the Proof controller: what it is for and what it is not, the machines
and the times it needs, the bounds of every input, the options with their defaults and ceilings,
and every closed list of words the documents are written with. An application starts from
[application.md](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/application.md):
what a lab sends and what comes back, what each document means, what a lab can rely on, and when a
run is alarming. The schemas beside this page are the contract of the documents; the capabilities
document (`proof-capabilities/1`) states the same figures and words for a form that has no run.

Six scripts: `ProofRun` (a `check` run), `ProofReplay` (a `replay`, which gives the certificate),
the preflight of each (`ProofPreflight`, `ProofReplayPreflight`), `ProofPrepareProfile`, and
`ProofRuntimeDiagnostics`, which gives the capabilities document.

A `check` run cuts its work by a rule that never reads the pool: the items once a package, at least
64 a package, and every fan-out whose packages go to two or three machines by its entries times its
copies, at least 8 a package (application.md, *The preflight of a check*). A replay's fast stage is
cut by the machines the host counts for it: as many batches as machines, 64 modules a batch when the
host cannot count them, 1,024 batches at the most.

## Contents

1. What Proof is for, and what it is not
2. At a glance
3. The machines it needs
4. The times it takes
5. The options
6. The limits
7. The caps of a replay
8. The words
9. The capabilities document

## 1. What Proof is for, and what it is not

Checking Lean 4 proofs on the machines of a group that trusts them. In `check`, many short
candidate proofs (a dataset's, an agent's) are elaborated against a pinned Mathlib, each verdict
measured in heartbeats, and every accepted proof's export confirmed on two more copies, at least
one of them on a machine other than the one that checked it. In `replay`, a built Lean project is
certified: its export is held to a structural pre-check, its theorems to the job owner's challenge
by the comparator, and its whole closure replayed from the axioms in two kernels, Lean's and
nanoda, each on two machines. A certificate states three outcomes and five dimensions and how a
reader checks it alone.

What it is for:

- **A dataset's proofs checked again**: an item set with its labels (`expected`), each row's
  verdict against its label, and what a metric counts (`counted`: `verified` only for an
  acceptance two machines confirmed).
- **An agent's or a trainer's checker**: many candidates at once, each verdict on Lean's own terms
  (an error, `sorry`, an axiom outside the policy, another statement, the budget), the cost of each
  in heartbeats, and no item that can make the run fail.
- **A claimed proof certified**: a project built by its authors (Lean 4.35 or later, any Mathlib
  revision Mathlib's cache serves), its main theorems held to a statement the job owner trusts, a
  certificate a lab can publish, and the commands a reader runs alone.

What it is not for, in this version:

- **Machines you would not let run your team's Lean code.** Proof runs the code it is given (a
  candidate, a challenge, compiled files), a `check` without a sandbox on every system and a
  `replay` in one on Linux alone. It is off by default and
  installs only where a machine's admin or user accepted it. The public pool is a later milestone.
- **Building a project.** The submitter sends what is built: the export, or the compiled files.
  The source's URL and commit are declared, never fetched.
- **Another Lean or Mathlib for `check`**: items are elaborated on Lean 4.36.0 with Mathlib v4.36.0
  only. A replay takes Lean 4.35 or later; nothing older.
- **Saying what a statement means**: that is the job owner's, and printed; statement matching is
  one implementation (`lake comparator`), not two.
- **Native computation**: a `check` acceptance that rests on `native_decide` is never verified, and
  a replay refuses `allow_native`.
- **One proof replayed across machines**: each verification is one machine's work; an export of
  the size of all of Mathlib does not fit this version's caps on 16 GB machines.
- **A proof of another assistant**: Lean 4 only.

## 2. At a glance

| | `check` | `replay` |
|---|---|---|
| Input | an item set: JSON lines, a challenge and a solution an item | a manifest, a challenge, and the project as an export or compiled files |
| Output | `proof-results/1` (a row an item), `proof-report/1`, `proof-integrity/1`, `proof-provenance/1` | `proof-certificate/1`, `proof-report/1`, `proof-integrity/1`, `proof-provenance/1` |
| Profile | the pinned check profile | the revision's, made on two machines |
| Kernels | Lean's, in the elaboration and in the comparator that confirms | Lean's in `compare`, nanoda in `kernel` |
| Settled by | one copy, a re-check of two (sampled, or for an export two rows share), a challenge's export of two, a confirmation of two, a dispute round of three for each | two copies a verification, a dispute round of three |
| Platforms | `win-x64`, `linux-x64`, `osx-arm64` | the same |

## 3. The machines it needs

What a machine must report to be sent each kind of work (the planner reads it from the
activities), and what it holds on disk:

| Work | Memory a machine reports | Disk |
|---|---|---|
| Checking items (`Proof.CheckBatch`: the items, the repairs, the re-checks, the disputes, the reviews) and exporting challenges (`Proof.ChallengeExport`) | 15,360 MiB (what a machine sold as 16 GB reports; one whose graphics take part of it is sent confirmations only) | the check profile: about 1.1 GB fetched once, 9 GiB unpacked |
| Confirming (`Proof.ConfirmBatch`) and preparing (`Proof.PrepareProfile`) | 4,096 MiB | the toolchain alone, about 3.2 GiB unpacked; and the exports it confirms, which the client keeps in its blob cache for some hours after their use: some 10 MB a confirmation, so some tens of GB on a machine that makes several thousand in those hours |
| A replay's `compare` and `kernel` (`Proof.Verify`, `Proof.Compare`, `Proof.Kernel`) | 4,096 MiB, and the verification's memory cap free when the package arrives | the toolchain |
| A replay profile of another revision (`Proof.MakeProfile`) | 4,096 MiB; `curl` on the machine, which Windows has, and `git`: a Windows machine without one fetches a portable one (53 MB) from its publisher, a Linux or macOS machine without one cannot make a profile | about 14 GB free while it is made; 0.46 GB fetched and 6.5 GB kept a revision, and its own toolchain (0.6 GB fetched, 3.4 GB kept) |
| A compiled form's export and fast stage (`Proof.ExportCompiled`, `Proof.ReplayModules`) | 15,360 MiB | the revision's profile; four times the archive free while it is worked on, and for the export 2.25 times the unpacked files beside it, 1 GiB at the least |

The check profile is `lean-4.36.0-mathlib-fc4f59e5`. The SHA-256 of its environment manifest, which
the keys of a `check`'s challenges are made with and which an application gives the model package's
reader of item sets, is
`e51aee6f95830d74f1a247f177812caff9813077f5767735f6b67142eacfdf96`.

A machine keeps the check profile and at most two replay profiles, in the client's own folders. A
machine that cannot hold a package's memory now refuses it (`memory_insufficient`) before it fetches
anything, and the package goes to another; a cap or a refusal is never a verdict. One without the disk for the making of a
replay profile refuses that (`disk_insufficient`) before it fetches anything, and so does one without a `git` or a `curl`
(`profile_unavailable`). A program of the
toolchain that the machine ended, for want of memory while Windows grows its page file say, is run
once more. A process of the pool that could not import the profile never judges an item: each is asked,
after its import, for what only the profile and the controller's own module give, and one that does
not show it is ended.

On Windows Lean's programs open no path past 255 to 259 characters, so the folder profiles are kept
in may have up to 98: the client's default place has that many for a user's name of 32. A machine with
a deeper one refuses the work (`toolchain_unavailable`, `profile_unavailable`) before it fetches a
profile; a shorter "Activity temp folder" in its client's settings makes it fit.

**The degree of a check.** A machine runs as many Lean processes of the profile at once as its
figures allow, at most 16 (`Proof.RuntimeDiagnostics` says how many and why: `cores`, `cap`,
`memory`, `commit` or `no_memory`):

- **Linux**: by its cores, and by the memory available beside the profile's files mapped once
  (7.1 GiB) at 1.6 GiB a process; none below 8.7 GiB.
- **Windows**: by its cores, and by the lower of its commit (every process is charged the whole
  mapping of the profile's files, 8.5 GiB, and 1 GiB more, against the commit limit and what the
  page files may still grow by) and its memory (3.4 GiB held once, 1.6 GiB a process). **On a 16 GB
  Windows machine expect one or two at a time**: two 16 GB Windows mini-PCs came out at 1 each one
  day and at 2 and 1 another; a 64 GB Windows desktop came out at 7. Where the page file may grow,
  two or more processes make Windows grow it by about 8.5 GiB a process. Windows grows it only when the
  commit runs out, and may deny memory meanwhile, so no more processes begin their import of the
  profile at once than the commit free then holds, and always one: on a machine whose page file must
  grow for a package, the processes begin one after another, 2-3 s apart on the hosted build runner.
- **macOS**: from 15 GiB of memory, by its cores and the memory beside the files (4.7 GiB) at
  1.8 GiB a process; an Apple silicon laptop with 48 GiB ran 15 one day and 14 another.

**A replay.** A kit-size export (about 0.5 GB) runs on any 16 GB machine, both verifications. The
largest export taken, the shorter RH/GRH formalization (5.17 GB), has its `compare` capped at
13.54 GiB and its `kernel` at 14.69 GiB: both need a machine above 16 GB. A 16 GB machine has
13.5-13.6 GiB available: it takes the `compare` package one day and refuses it the next, and it
refuses the `kernel` package. Two copies need two such machines, else the certificate is `partial`
(`copies_short`). A reader's re-check needs 11-16 GB of disk.

## 4. The times it takes

Measured, never estimated: no document estimates how long a run takes, since that depends on the
items, the machines and how many of them there are. The hosted build runners have 4 cores and 16 GB.
Two fleets of the test server ran the same honest set: with Proof 1.0.3, an Apple silicon laptop
(degree 14), a 64 GB Windows desktop (degree 7) and two 16 GB Windows mini-PCs (degree 2 and 1);
earlier, with Proof 1.0.1, the laptop (degree 15), the two mini-PCs (degree 1 each) and a Linux
virtual machine of 6 GB that holds the toolchain alone, which also ran the runs with a machine that
lies.

| What | Measured | Where |
|---|---|---|
| The check profile made ready from an empty folder (1.1 GB fetched, 9 GiB unpacked) | 63 s on Linux, 111 s on Windows, 195 s on macOS; the second time 1-3 s | hosted build runners |
| A package of 40 items of the golden set, four processes at once | 347 s on Linux, 422 s on Windows (about 250 s of it one item that ran into its time cap twice); its 19 acceptances confirmed in 55 s and 47 s | hosted build runners |
| Items of the golden set's heavy mix through the pool | 34.5 a minute on Linux at degree 4; 12.7 a minute on Windows at degree 1 | hosted build runners |
| The export of an item accepted in the pool | 15.7 s on Linux, 15.8-23.9 s on Windows at the median | hosted build runners |
| A confirmation | 8.8 s on Linux, 10.2 s on Windows at the median, four at once | hosted build runners |
| A check run of 128 items (`max_heartbeats` 400,000, `hard_cap_s` 60, `recheck_rate` 1), honest | 34 min 59 s: the re-checks 595 s, the challenges' exports 930 s, the confirmations 56 s | the test fleet with Proof 1.0.3 |
| The same run | 1 h 23 min: the items 302 s; the re-check of 126 items, one package, 97 s on the laptop and 35 min on a Windows mini-PC; the challenges' exports 72 s on the laptop and 25-36 min on the mini-PCs; the confirmations about 280 s | the earlier fleet, with Proof 1.0.1, which sent a fan-out of fewer than 128 entries as one package |
| A check run of 23 items with a machine that lies | 8-25 min | the earlier fleet |
| A replay of the PFR kit (a 0.47 GB export, the full stage) | 3 min on the test server; each verification 1-2 min and under 1.9 GiB on the build runners | the earlier fleet, hosted build runners |
| A replay of the shorter RH/GRH formalization (5.17 GB) | `compare` 35-56 min and 10.8-12.25 GiB, `kernel` 9-13 min; both in parallel 42.9 min | a hosted 16 GB Linux runner |
| A compiled form's fast stage at kit size, on one machine | 131 s, against 80 s for the full stage of the same kit: the fast stage pays only spread across machines | hosted build runners |
| A reader's re-check of the shorter RH/GRH formalization | 66 min and the download | a hosted build runner |

A fan-out whose packages go to two or three machines ends when its slowest copy ends, and a package's
copies run on different machines. Cut small, as Proof cuts them from 1.0.3 on, the copies spread over
the machines by their benchmark rates, and the honest run took 35 minutes where one package a fan-out
took 83. In that run the slowest machine given a copy still ended each such fan-out: the benchmark's
rates of 1.0.3 under-rated the gap between a fast machine and a slow one, so the slow ones were given
more than their share.

Two things have changed since, and no figures of a fleet are here for them yet. A challenge's export
is made by two machines, and by three more only where those two leave it open, where the runs above
had every challenge exported by three. And the benchmark measures a machine by what it will be given:
checking items, exporting challenges and confirming have a rate each, the answered entries a second
by the clock on the wall of packages of a fixed set, cut as a run's copied fan-outs are and worked on
by the machine's own code for a run's packages. It runs when a machine installs the controller and at
every new version, after the profile is ready, and none of the three measurements takes more than
10 minutes. A rate leaves out the network and what a set's own items compute, and it is the machine's
at the degree it had when it was measured.

## 5. The options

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

`hard_cap_s` is the item's own time, on every machine: it counts from the moment its process has
imported the profile. The import has a cap of its own, 10 minutes (the slowest seen on a sound machine
took 314 s), and one that passes it is the machine's want, never a `timeout` of the item.

An empty list of permitted axioms permits none; `sorryAx` is refused whatever the list names, and
a native-evaluation axiom is permitted only by `allow_native`. A share of 0 is a value of its own:
`recheck_rate` 0 samples nothing, and then a false rejection on one machine's word stands with no
alarm (application.md, *The re-checks*); any other rate samples at least 50 rows a job of the
accepted rows on one machine's word and as many of the others (all, when fewer are eligible); 1
checks every such row again. An accepted row whose export another row has as well is checked again
at any rate. A replay's caps at 0 are computed from the export's size, per verification (section 7).
The export form takes `stages: full` only; the compiled form any. No option chooses a kernel or a
sandbox.

## 6. The limits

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
| An item's process tree, and a challenge's | 12 GiB of memory |
| An item's or a challenge's export, in a `check` | 1 GiB of NDJSON, 10 minutes |
| A challenge's elaboration, in a `check` | 5 minutes |
| A confirmation | 10 minutes |
| A challenge's elaboration and export, in a `replay` | 1 hour, or the job's own caps |
| A compiled form's export, and a batch of its modules | 4 hours, or the job's own caps |
| What a machine uploads | kept by the server for 7 days from the machine's answer (application.md, *How long a run may take*) |

An item past a set's limit, or the line that passes its size, is written as a refused row, and the
rest of the set is not read. An export past the pre-check's limits is refused before any kernel
reads it, with the code of the rule (`line_too_long`, `literal_too_long`, `term_too_deep`,
`json_invalid`, `too_large`); past 128,000,000 entries, when its table fills, or when its looks
cost too much, the repeated-entry rule is left out and the export is still read
(`duplicates_checked` false, with why). A challenge may set only the Lean options
`autoImplicit`, `relaxedAutoImplicit`, `maxHeartbeats`, `maxSynthPendingDepth`, `maxRecDepth` and
`synthInstance.maxHeartbeats`.

## 7. The caps of a replay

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
at 13.54 GiB for `compare` and 14.69 GiB for `kernel`. Both need a machine above 16 GB: the
memory a 16 GB machine has available (13.5-13.6 GiB on the hosted build runners) is on the edge of
the cap of `compare`, so such a machine takes that package one day and refuses it the next, and it
refuses the `kernel` package. The share of `kernel` rests on macOS, where nanoda takes the most
memory. The wall cap rests on the hosted runners' speed: a machine about 1.7 times slower ends an
export of that size `timeout`.

## 8. The words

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

## 9. The capabilities document

`proof-capabilities/1` ([`proof-capabilities.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-capabilities.schema.json))
holds everything a form needs without a run: the sentence on trusted machines; the check profile
(its id, Lean version, Mathlib commit, and its release asset's SHA-256 and size) and the least Lean
a replay takes (4.35.0, its profile made on demand); the kernels with the verification each runs in
and its threads; the defaults and the ceilings of both options as numbers; the limits of section 6;
the caps' figures; every list of section 8; per activity the least memory a node must report, and
the priority the controller's processes run at (below normal); the unit of a node's benchmark; the
platforms; and, when the server can say, the pool in totals (`pool`, null otherwise): the nodes
that can confirm; those that measured themselves on each profile (`with_profile`), which is not a
count of the machines that have Lean and Mathlib in place and must not be read as one; and those
with each class of cap free, null when the server does not know how much of them is
free. Never a node.

`Proof.Capabilities` writes it on the host, for the script `ProofRuntimeDiagnostics`. In this version
`kernels` names Lean's, in `compare` on one thread, and nanoda, in `kernel` on four; `with_cap_free`
is null. `pool.nodes` counts every machine of the pool with the memory a confirmation needs,
whether it runs Proof or not (the diagnostics' script asks no machine for Proof); the runs' own
planning counts only machines that run Proof.
