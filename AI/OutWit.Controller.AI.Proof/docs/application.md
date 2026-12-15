# Proof in an application

This page is for the author of an application that reads what the Proof controller writes: a
lab's own tool, a command line, an MCP server, a page of results. Proof checks Lean 4 proofs on
the machines of a group that trusts them, in two modes: `check` elaborates many short candidate
proofs against a pinned Mathlib, and `replay` certifies a built Lean project by replaying its
export in two kernels. This page says what each document of a run means, what a lab can rely on
and where the guarantees end; [`capabilities.md`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof/docs/capabilities.md)
states the limits and the words, and the schemas beside it are the contract of the documents.

A `check` run exists: the script `ProofRun` gives the documents of section 3, and the scripts
`ProofPreflight`, `ProofPrepareProfile` and `ProofRuntimeDiagnostics` stand around it, the last of which gives
the capabilities document. A `replay` run exists too: the script `ProofReplay` gives the documents of section 4,
and `ProofReplayPreflight` says before it what a submission comes to. The examples under [`examples/`](https://github.com/OmnibusCloud/Controllers/tree/main/AI/OutWit.Controller.AI.Proof/docs/examples)
are written by the controller's own writers from the model's data, and a test holds the files to
what the writers write.

## Contents

1. What a lab can rely on
2. The documents
3. Reading a check run
4. Reading a certificate
5. When a run is alarming
6. The job documents
7. The examples
8. What is promised

## 1. What a lab can rely on

**Trusted machines only.** Proof is off by default. It runs only on machines whose platform admin
or own user accepted it, and it runs there the code it is given: a candidate, a challenge, compiled
files. Lean elaborates what it is given with the client's rights; the controller's sanitizer
refuses the commands that run code or reach a process, but it is no sandbox. Accept Proof only on
machines you would let run your team's Lean code. The capabilities document says so in its first
sentence (`trusted_machines`).

**No machine is named, and no platform per copy.** No document names a machine, a user, a folder,
a node or a ticket, and none gives the platform a copy ran on (a platform and a time narrow a
machine down in a small group). Machines are counts: how many copies answered and how many agreed,
never which.

**A confirmation judges the returned export, not its making.** In a `check` run every accepted
item is confirmed by a package of two copies, which the platform keeps on two different machines:
at least one of them is a machine other than the one that checked the item, not necessarily two.
They judge the export the checker returned against the challenge's export under the axiom policy.
They do not elaborate the submitted text again, so a confirmation binds the verdict to the export,
not the export to the source: every row says so in `confirmation.scope`, `artifact`. A checker
that returned another valid proof of the same statement is not caught by this version's
confirmation.

**What a metric counts is `counted`.** A row's `verdict` is the elaborators': the machine's that
checked the item, or that of the machines that checked it again. `counted` is `verified` only for an
accepted row whose confirmation is `confirmed`, `unverified` for an accepted row whose confirmation
is anything else (`refused`, `disputed`, `unavailable`, `not_asked`), and `none` for a row that is
not accepted. A refused confirmation is never a verified acceptance.

**A refused confirmation.** One the comparator refused leaves the row as its checker left it:
accepted, `unverified`, with the alarm `accepted_confirmation_refused`. Nobody is called a liar for
it: the comparator judged an export and not the item, and an item can fail it by a matter of its
own. One that two machines refused at the structural pre-check is another thing. The checker ran the
same pre-check over the same bytes before it returned them, so no honest checker returns an export
the pre-check refuses (one of another challenge's theorem, say). Such an item goes to three more
machines once the confirmations are in, the reviews, and their answer settles the row as three
machines settle a dispute: `settled_by: dispute`, the checker's acceptance among `lies` where they do
not repeat it, and the row among the integrity document's `disputes`, with the cause
`precheck_differs`. Three that do not agree leave it `disputed`, never accepted; too few answers leave
it `disputed` where one contradicts the acceptance, and as its confirmation left it where none came.
Where the three accept the item, with an export of theirs, that export is confirmed by no one: the
confirmations were before them, and nothing is sent twice. The row is then accepted, `unverified`,
with its confirmation `unavailable` and the alarm `machines_below_two`, and its dispute says why. Under
`confirm: sample` there are no reviews, and such a row stays accepted with its refused confirmation.

**The source is declared.** A certificate prints the project's name, URL, commit and sources as
the submitter declared them (`source_provenance`: `declared`, the only word of this version). They
are never fetched or checked: the controller never builds a project. A third party who checks a
claim takes the claimant's manifest as it is.

**A kernel's verdict never stands alone.** `compare` runs the comparator: the statement check, the
axiom audit, and the replay in Lean's kernel. `kernel` replays the same export in nanoda. Every
kernel accepts a truncated export, and a statement redefined as `True`, so a certificate's outcome
needs `compare`'s answer; `two_kernels` means both settled acceptance, `one_kernel` that only
Lean's kernel did (the second did not complete, or was disputed), and the certificate is then
`partial`. Lean's kernel inside `compare` rejecting what nanoda accepted is no rejection of the
proof: Lean gives up on a deep unfolding with the words of a rejection, so the outcome is
`undetermined` with the alarm `kernels_disagree`.

**What is not claimed.** That a statement means what its author intended (it is the job owner's,
and printed); that Lean's logic is consistent; that statement matching was implemented twice (one
matcher, `lake comparator`, `independent_matchers` 0); that the project's URL and commit are the
source of the export; that a compiled form's fast verdict holds if Mathlib's official build is
wrong; that a native computation is right (a proof that uses native-evaluation axioms trusts the
compiler, and the certificate says so); that the copies ran on machines of independent owners, or
that two verifications ran on different machines (the platform keeps one package's copies apart,
nothing more); that a certificate proves remote execution (digests bind content; a reader
re-checks).

## 2. The documents

Every document names its format in `schema`; the rows of a check run's results are those of the
report they came with. Each schema is closed.

| Document | Schema | Mode | What it is |
|---|---|---|---|
| `proof-results/1` | [`proof-results.schema.json`](proof-results.schema.json) | `check` | one JSON line an item, in the set's order, refused items included |
| `proof-certificate/1` | [`proof-certificate.schema.json`](proof-certificate.schema.json) | `replay` | the certificate a lab can publish |
| `proof-report/1` | [`proof-report.schema.json`](proof-report.schema.json) | both | counts and distributions |
| `proof-integrity/1` | [`proof-integrity.schema.json`](proof-integrity.schema.json) | both | copies asked and agreed, disputes, lies, failures, the binding, the alarms |
| `proof-provenance/1` | [`proof-provenance.schema.json`](proof-provenance.schema.json) | both | profile, toolchain, kernels, options as resolved, inputs by digest |
| `proof-profile/1` | [`proof-profile.schema.json`](proof-profile.schema.json) | either | a trusted environment of a Mathlib revision |
| `proof-capabilities/1` | [`proof-capabilities.schema.json`](proof-capabilities.schema.json) | none | what a form needs without a run |

What a lab writes has its schema in the model package's `docs/`: a line of a check item set
([`proof-items.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof.Model/docs/proof-items.schema.json)),
a replay's manifest ([`proof-replay-manifest.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof.Model/docs/proof-replay-manifest.schema.json),
the submitter's declaration) and its challenge ([`proof-challenge.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/AI/OutWit.Controller.AI.Proof.Model/docs/proof-challenge.schema.json),
the trusted statement, the job owner's). The axiom policy is not in the manifest: it is the job
owner's trust, in the options.

Numbers are written as numbers: sizes and memory in bytes, times in seconds with at most three
decimals, an option as the number the run used (never the word "default"). Digests are SHA-256,
64 lower-case hexadecimal digits. Every message is normalised before it is written: a known
folder of the machine becomes a token (`<item>`, `<profile>`, `<toolchain>`, `<home>`), any other
absolute path is cut to its last part, and the text is cut to 1,024 characters; a writer that
still finds an absolute path in a message writes a fixed sentence in its place.

## 3. Reading a check run

A row says three things that must be read apart:

- **`status`**: `ok` (a settled answer), `refused` (the set's reader or the sanitizer refused the
  item; no node saw it), `no_result` (no node answered, after the repair round either), `disputed`
  (the machines' answers contradict each other and three more did not settle it). Only an `ok` row
  has a verdict, an execution, a path, an error and axioms.
- **`verdict`**, the elaborator's: `accepted`, `rejected`, `incomplete` (`sorryAx`),
  `axioms_refused`, `statement_mismatch`, `challenge_error` (the challenge does not elaborate on the
  profile), `budget` (`maxHeartbeats` reached: deterministic, within a few counts), `undetermined`
  (the process did not complete). A cap or a crash is never a rejection.
- **`counted`**, what a metric reads (section 1).

**`assurance`** is `complete` for an accepted item confirmed by two bound copies, a non-accepted
item whose verdict two machines gave, or a refused row (complete means the refusal policy ran
in full, not that a proof was verified); `partial` for a verdict on one machine's word; `disputed`.

**Re-checks.** Of the rows that stand on one machine's word, two samples are checked again on two
more machines, each its share of `recheckRate` (2 % by default, at least 50 a job of each, every such
row when there are fewer; none when `recheckRate` is 0): one among the accepted rows, which the report
lists in `sampled_accepted`, and one among the others, in `sampled`. An accepted row whose export
another row's settled answer has as well is checked again whatever the samples take, unless those
rows have one challenge key and one solution, byte for byte (`shared_exports`). A re-checked row says why in
`recheck.reason`. Where two machines of a re-check do not repeat an acceptance, or find one the first
answer was not, three more machines are asked. Where a re-check finds a lie, every other row of the
same package of the first fan-out that rests on that machine's word goes to three more machines as
well: the integrity document counts them as `lie_in_package`, and names no package and no machine. A
row three more machines were asked about has in the integrity document's `disputes` what it stood on
before (`before`), so the samples can be made again from the documents. So by default most rows that
are no acceptance are `partial`, while an accepted one is `complete` once two machines confirmed it;
with fewer than 50 of either kind every row of that kind is checked again.

**`sample_seed`** is what the samples were drawn with: 32 random bytes the server makes when every
item has its answer, so that no machine can tell beforehand which of its answers will be looked at
again. Anybody can make the samples again from it: a row's rank is the SHA-256 of one byte of 1, the
sample's purpose (`proof.plan.recheck`, `proof.plan.recheck.accepted`, or `proof.plan.confirm` with
`confirm: sample`) and the
seed's 64 digits, each as its length in four bytes, big-endian, and its bytes, and the row's index in
eight bytes, big-endian; a sample is the rows of the lowest ranks among those it can choose.

**An accepted row nobody could confirm** has the confirmation `unavailable` and is counted
`unverified`: two machines did not say the same of it, its export could not be made, the machines did
not agree on the challenge's export, or the proof rests on a native evaluation. The last kind
(`allow_native`) is never verified: no kernel checks those steps, so no machine is asked, and the
report says so in its `messages`.

**What `verified` says, and what it does not.** Two machines, at least one of them another than the
one that checked the item, had Lean's kernel check the export that came back for the item against the
export of its challenge: the challenge's statement is proved, on the permitted axioms, as surely as
two machines say it. That the export was made from the item's own text is the word of the machine that
checked it, but for the rows two more machines elaborated again and made the same export of: those the
sample of the accepted rows took, and every accepted row whose export another row has as well, which is
what a machine returns when it gives a false proof the export of another attempt at the same
challenge. Such a lie is found where those re-checks are: the row goes to three more machines and ends
`rejected` or `disputed`, `lies` counts it and the alarm of that name is raised. A machine that returns
for a false proof an export the pre-check refuses, of another challenge's theorem say, is found whatever
the rate: two machines refuse it at its confirmation, and the reviews check the item again. One that
returns the export of another statement is refused by the comparator, and the row is never verified.
A machine that returns for a false proof the export of a proof it made itself, which no other row has,
is found only where the sample takes the row; outside the sample the row stays `verified`. Two machines that were given
one confirmation and lie together are believed. A lab that needs every link checked sets
`recheckRate: 1`, which asks two more machines about every row on one machine's word, accepted or
not.

**What a rejection says.** One on one machine's word (`settled_by: one_copy`, `partial`) is that
machine's alone. A machine that rejects true proofs is found out by the rows of it the sample takes:
the others contradict it, the rows become what they should be, `lies` counts it and the alarm of that
name is raised, and the other rows of the package it answered go to three more machines too. Its
rejections in packages where the sample took none of them stand, so where that alarm is raised the
`partial` rows of the run deserve another run with `recheckRate: 1`, which asks two machines about
every row on one machine's word.

**At `recheckRate: 0`** nothing is looked at again by chance; the report states the rate in
`run.options`. A false rejection then stands, and so does any other verdict but an acceptance that an
honest item was given on one machine's word, with no alarm. A false acceptance does not pass that way
unseen: an export another row has as well is checked again whatever the rate, an export the pre-check
refuses meets two refusals at its confirmation and then the reviews, and one of another statement is
refused by the comparator. What passes is the export of another valid proof of the same statement that
no other row has, the checker's own, which only a sample finds.

**`heartbeats`** are in the unit of the option `maxHeartbeats` and comparable only between rows of
one `path` (`pool` or `fresh`); the report gives each path's least, median, 90th percentile and
largest by the nearest rank, with the budget. A row of which some answers reached the budget and
others did not is a flip: the machines that said the same settle it, the report lists it under
`flips`, and it is never counted as a disagreement.

**`bytes_moved`** is what the run moved, as the server knows it: its packages, the machines' answers,
and the exports of accepted items, which are most of it.

**A set cut at a limit** (the item after the 1,000,000th, or the line that passes the set's size)
ends with the refused row that crossed it, and no row follows it; the report says `truncated`, and
`bytes_read` and the provenance's `bytes_read_sha256` cover the bytes read.

**`expected_agreement`** compares a settled mathematical verdict (`accepted`, `rejected`,
`incomplete`, `axioms_refused`, `statement_mismatch`) with the item's label; a missing answer is
`n/a`, never a disagreement.

The report counts the very rows the results carry: the writer of the results counts each row as it
writes it, and the report and the integrity document are written from that count.

## 4. Reading a certificate

A certificate carries three outcomes kept apart:

- **`outcome`**, the mathematical one: `accepted`, `kernel_rejected`, `statement_mismatch`,
  `axioms_refused`, or `undetermined` (the run did not complete, the input was refused before any
  kernel, a dispute stands, or the stages disagree);
- **`execution`**: `completed` when every required step completed, otherwise the execution of the
  earliest required step that did not, in the pipeline's order (`profile`, `challenge_export`,
  `export_compiled`, `fast`, the pre-check, `compare`, `kernel`);
- **`assurance`**: `complete`, `partial` with its `assurance_reasons` (`one_kernel`,
  `copies_short`, `unbound`, `fast_only`, `fast_incomplete`), or `disputed`.

| State | Outcome | Assurance |
|---|---|---|
| Full certificate | `accepted` | `complete`: both kernels on two bound copies, `matched`, `standard` or `extended`, `two_kernels`, `two_machines` |
| Partial certificate | `accepted` | `partial`, with its reasons; never to be shown as a full certificate |
| Refusal (the proof failed) | `kernel_rejected`, `statement_mismatch`, `axioms_refused` | `complete` on two bound copies, else `partial` |
| Disputed | `undetermined` | `disputed` |
| Undetermined | `undetermined` | `complete` or `partial`: the input was refused before any kernel (`refusal`), no required verification completed, the stages disagree, or Lean's kernel rejected what nanoda accepted |

**`refusal`** names the code and where it was found: a code of the structural pre-check
(`meta_invalid`, `index_invalid`, `entry_duplicate`, `line_too_long`, `literal_too_long`,
`term_too_deep`, `json_invalid`, `theorem_missing`, `too_large`, `compression_invalid`), the
export's identity against the manifest (`export_size_mismatch`, `export_digest_mismatch`), a cap
past the ceiling (`cap_over_ceiling`), the profile (`profile_unavailable`), the challenge
(`challenge_error`, `challenge_mismatch`) or the compiled files: `compiled_invalid` when the nodes
refused the archive before any program read it (a name, an entry or a size outside the rules, a
file the manifest does not list or of another digest, a module the library already holds),
`load_error` when Lean could not load a file the nodes took. A refusal is never a rejection.
`profile_unavailable` says in its sentence whether Mathlib's cache lacks the revision (or two machines did not agree on
its manifest), or whether the store's folder is too deep on every machine that tried (Windows): the second says nothing
of the project, and a shorter "Activity temp folder" in the client's settings on those machines is the remedy.

**`kernel_verification`** says which kernels settled what: `two_kernels`, `one_kernel` (only
Lean's kernel inside `compare`), `rejected` (a kernel's rejection stands: `compare`'s, or nanoda's
of what `compare` accepted), `disagree` (Lean's kernel inside `compare` rejected what nanoda
accepted, which is no rejection: the outcome is `undetermined`, with the alarm
`kernels_disagree`), or `not_checked`.

**`claim.theorems[].axioms`** is null: the nodes audit the axioms of the whole export in one pass,
which keeps no theorem's own closure. Their union is `axiom_integrity.used`.

**A run that ends early still writes a valid certificate.** A member a step computes is null when
that step never ran or none of its copies completed: no placeholder digest, no exit code a program
did not give, no measurement nobody made. A stage that never started is its `state` alone
(`not_run`); one that started is `run` with what it settled. The members taken from the job's
inputs (the manifest's declarations, the challenge's text and digests, the options) are always
there.

**`stages`**: the export form's `fast` is always `not_run`. With `stages: both`, a fast stage
that did not complete leaves an accepted full stage standing, `partial` with `fast_incomplete`;
a fast stage that rejected what the full stage accepted makes the outcome `undetermined`; a fast
stage that accepted what the full stage rejected leaves the rejection standing; in both cases the
alarm `stages_disagree` is raised, both stages are kept as they settled, and a sentence says which.

**`recheck`** is how a reader checks the certificate alone: the configurations the verifications
ran with, the toolchains with their digests, the machine-readable `recipe` and the `commands`
derived from it, and what `compare` took on the fleet's slowest copy (a measurement, not an
estimate). The recipe runs from an empty folder into which the reader puts the project's blob,
under the name its first check of it gives; it needs `git`, `curl`, `tar`, `zstd`, `unzip`,
`sha256sum` (`shasum` on macOS) and a POSIX shell (Git Bash on Windows), and on Linux `bwrap` for
Lake's sandbox. In order it:

1. fetches each toolchain of `toolchains` (the revision's, for the challenge and the compiled
   files; the pinned one, for the comparator and nanoda), checks its digest and unpacks it into
   `lean-<version>`;
2. gets the solution's export: the export form's blob checked, unpacked when it is zstd and
   checked again; the compiled form's archive checked and unpacked to the manifest's files only,
   each checked;
3. checks out Mathlib at the revision in `mathlib4` and gets its official cache with the
   revision's `lake`;
4. for the compiled form, exports the files with the revision's `leanexport` as a node does,
   and checks the export against the certificate's digest;
5. writes each module of the challenge under its name, checks it, elaborates the modules in order
   with the challenge's options and thread stack (the challenge's folder on the search path after
   Mathlib's), exports the last into `challenge.ndjson` and checks it;
6. writes `comparator.json` and `nanoda_config.json` as the verifications ran with them, and runs
   `lake comparator` and `nanoda_bin` of the pinned toolchain, each of which should end as the
   certificate's verification did.

Each step names its program and version, its arguments one an entry, the digests it reads and its
resources, and in members of its own what it needs beside them: `platforms` where a platform needs
another archive, flag or program (the comparator runs with `--inadvisably-no-sandbox` on Windows
and macOS), `folder`, `environment`, `output` (the file its standard output goes to; a file
written from the certificate is `printf`'s output), `checks` (the files it holds to their
digests) and `verification` (`compare` or `kernel` for the step that repeats it). Each line of
`commands` is its step for a POSIX shell, run from the reader's folder as printed: every value that
is not a plain word between single quotes, a step's folder in a subshell, a step for some platforms
inside a `case` on `uname`. The commands run Lean on files the reader did not make: run them in a
virtual machine or a container that can be lost, as the certificate's warning says. A fast-only
certificate, and one whose `compare` did not complete, has no recipe.

**`messages`** are fixed sentences, each when it applies: always that the source is declared;
then one for each reason, one for each required verification no machine of the group could hold
(every copy, in both rounds, refused for want of memory: the verification is `unavailable`, and the
sentence names it and, in GiB, the memory cap its packages ran under or, where they had none, the
memory its work needs of a machine), one for native-evaluation axioms, and one for each alarm the
certificate states.

## 5. When a run is alarming

The integrity document lists in `alarms` what a person must look at, and an application shows each
loudly:

| Alarm | When |
|---|---|
| `lies` | a completed copy answered against the settled answer |
| `disputed` | a dispute stands |
| `kernels_disagree` | two kernels disagree on an export that passed the pre-check |
| `stages_disagree` | the fast stage and the full stage settled opposite answers |
| `profile_disagree`, `challenge_export_disagree` | two machines made a profile, or a challenge's export, that differ |
| `cap_on_passed_export` | a verification hit a cap or crashed on an export that passed the pre-check |
| `machines_below_two` | a required verification settled on fewer than two machines |
| `not_bound` | the platform did not say which package each result came back for |
| `accepted_confirmation_refused` | a check row is accepted and its confirmation refused |
| `counts_mismatch` | the report does not count the rows or the verifications it was written from |
| `statement_checks_disagree` | compiled form: the statement check without a kernel and `compare` settled differently on one export, or the copies that made the same export differed on the check |

Worth showing and no alarm: flips, copies without a sandbox (trusted machines), a refusal of the
pre-check (it did its work), a compiled form's fast stage that trusts Mathlib's build, a partial
certificate whose second kernel had no machine with its cap free.

## 6. The job documents

An application that is not .NET sends the options and reads the preflights and the diagnostics as
documents of the platform's job document vocabulary. The model package publishes these types, with
the vocabulary's schema and its bindings for Python and C++ under `documents/` in the package
(`proof.schema.json`, `proof_documents.py`, `proof_documents.hpp`):

| Type (model type) | Carried as |
|---|---|
| `proof.checkOptions@1` (`ProofCheckOptionsData`) | the options of a check run and of its preflight |
| `proof.replayOptions@1` (`ProofReplayOptionsData`) | the options of a replay and of its preflight |
| `proof.checkPreflight@1` (`ProofCheckPreflightData`) | what a check run's set and options come to before anything is sent |
| `proof.replayPreflight@1` (`ProofReplayPreflightData`) | what a replay's manifest, blob, challenge and options come to before anything is sent |
| `proof.diagnostics@1` (`ProofRuntimeDiagnosticsData`) | what the controller of the process that answers carries and can do |
| `proof.count@1` (`ProofCountData`) | a count of a preflight's table |
| `proof.refusal@1` (`ProofRefusalData`) | a refusal of a preflight |
| `proof.cap@1` (`ProofCapData`) | a verification's cap at a replay's preflight |

A check run's preflight reads the item set as the run will and asks no machine. `runnable` says
whether a run would start: every option in its range, the controller's profile, no permitted axiom
that the profile lacks (no challenge could be exported under such a policy, so nothing could be
confirmed), and a row in the set, be it refused. `packages` and `itemsPerPackage` are the packages the
run would send: the cut depends on how many items were taken and on nothing else. `nominalCheckBoundSeconds` is the taken items and,
twice each, the most items the two samples check again, times the hard cap: a bound of the items' own
budgets and never an estimate of the job's time. What a run
moves is in the `messages`, in typical figures: nearly all of it is the exports of accepted items,
and how many are accepted is not known before the run.

Members are written in camel case, enums by their words, and a member left out is its default:
`confirm` is `all` or `sample`; `stages` is `full`, `fast` or `both`; a replay preflight's `form` is
`export` or `compiled` and its `profileState` `to_make` or `pinned`, both left out when the manifest
does not say them in a way that can be read; a cap's `verification` is `challenge_export`, `profile`,
`export_compiled`, `fast`, `compare` or `kernel`, and its `state` `pending_artifacts`, without
figures, or `resolved`. A member the options do not have (a document's
snake-case name, a misspelt one) is refused, never passed over: passed over, it would leave its
option at the default, and the run would run under other options than its lab asked for. The
documents a lab reads (section 2) state the options by the documents' snake-case names, as the run
resolved them.

## 7. The examples

| File | What it is |
|---|---|
| [`items.jsonl`](examples/items.jsonl) | a small check item set of five items |
| [`preflight-check.json`](examples/preflight-check.json) | its preflight, as a document of the platform carries it (`proof.checkPreflight@1`) |
| [`results.jsonl`](examples/results.jsonl) | its results: an accepted, confirmed item, which the sample of the accepted re-checked; a refused one; a rejection, a budget reached and an axiom refused, which their re-checks agreed with |
| [`report-check.json`](examples/report-check.json) | its report |
| [`certificate-pfr.json`](examples/certificate-pfr.json) | the certificate of the PFR kit (its main theorem, the export form, the full stage) in short |
| [`profile.json`](examples/profile.json) | the check profile, its cache in short |

Values a kit or the profile pins in this repository are theirs: PFR's export (its size, its
SHA-256 after decompression, its Lean build, the project's commit, the pre-check's counts but the
largest literal's digits), Lean 4.36.0's Linux archive, Mathlib's commit. The other digests are
the SHA-256 of a label, and the other sizes and times are made for the example.

## 8. What is promised

Each document names its format in its `schema` field (the results' rows by the report they came
with). Every schema is closed: no field beside the ones it lists, and every list of words an enum.
Under one name nothing is added, removed or renamed, and no word is added to a list: a document
that changes any of them is written under the next name (`/2`); a schema's descriptions alone may
be made clearer under the same name. An application reads the `schema` field first and says
plainly when it meets a name it does not know. The schemas' `$id` is a name, not an address: the
files are under `docs/` in the repository and in the packages. The job document types keep their
members under their ids, and a type whose members change is published under the next major
(`@2`). `confirmation.scope` has a second word, `source`, that this version never writes: it is
defined now so that a later policy that elaborates a candidate again needs no `/2`.
