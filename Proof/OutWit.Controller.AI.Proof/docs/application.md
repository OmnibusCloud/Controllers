# Proof in an application

This page is for the author of an application that runs Lean 4 proofs through the Proof
controller: a lab's own tool, a command line, an MCP server, a page of results. Proof checks
proofs on the machines of a group that trusts them, in two modes: `check` elaborates many short
candidate proofs against a pinned Mathlib and has every accepted one confirmed on other machines,
and `replay` certifies a built Lean project by replaying its export in two kernels. The page goes
in the order an application is built: what a lab can rely on, submitting a job, what can be known
before a run, reading what a run gives, and what is promised; its last part says what a WitLab
module consumes. [`capabilities.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/capabilities.md)
states what Proof is for, the machines and the times it needs, the limits and every list of words;
the schemas beside it are the contract of the documents; the model package's
[README](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Model/README.md)
is the reader of an export, the language layer, the item set and the model of a run.

Written for **Proof 1.0.11** (with Proof.Model 1.1.0 and Proof.Scripts 1.0.2). Every JSON example
on this page is written or read by the controller's own code in a test, which holds the page to
what the code writes.

## Contents

1. What a lab can rely on
2. Submitting a job
3. Before a run
4. Reading a check run
5. Reading a certificate
6. When a run is alarming
7. What is promised
8. What a WitLab module consumes

## 1. What a lab can rely on

### Trusted machines only

Proof is off by default. It runs only on machines whose platform admin or own user accepted it,
and it runs there the code it is given: a `check` candidate and a challenge are elaborated by Lean
with the client's rights, and a compiled form's files are loaded by Lean (a crafted file can take
over the machine that loads it). An export is data, read by the structural pre-check and the
kernels. **A `check` has no sandbox on any system**: the candidates, the challenges, the exporter
and the comparator of a confirmation run under caps on their process trees and nothing else. The
programs of a `replay` (the challenge's elaboration and export, the compiled files' exporter and
checker, the comparator and nanoda) run on Linux inside the controller's own bubblewrap (no
network, the toolchain read-only, one job folder), where the machine has one; on Windows and macOS
under caps alone. The language layer refuses the
commands and words that run code while Lean reads a text, but it is defence in depth, not a
sandbox. Accept Proof only on machines you would let run your team's own Lean code: an office, a
team's computers. Proof does not check who owns a machine or where a job came from: the accept is
the trust decision, made per machine. The capabilities document says so in its first sentence
(`trusted_machines`), and an application shows that sentence wherever a user accepts Proof or
starts a run.

### No machine is named

No document names a machine, a user, a folder, a node or a ticket, and none gives the platform a
copy ran on (a platform and a time narrow a machine down in a small group). Machines are counts:
how many copies answered and how many agreed, never which. The provenance names the sandboxes the
run's copies ran in (a check's always `none`), and a certificate the sandbox of each verification's
copies (`bwrap` or `none`). A machine is a client of the platform: two clients on one computer are
two machines to a run, and a copy on each counts as two machines' word. A team that wants two
computers behind every answer runs one client on each.

### What a confirmation judges

A confirmation judges the returned export, not its making from the submitted text. In a `check`
run every accepted item is confirmed by a package of two copies, which the platform keeps on two
different machines: at least one of them is a machine other than the one that checked the item,
not necessarily two. They judge the export the checker returned against the challenge's export
under the axiom policy; they do not elaborate the submitted text again, so a confirmation binds
the verdict to the export, not the export to the source. Every row says so in
`confirmation.scope`, `artifact`. A checker that returned another valid proof of the same
statement is not caught by this version's confirmation (*What a lie can and cannot do*, below).

### What a metric counts is `counted`

A row's `verdict` is the elaborators': the machine's that checked the item, or that of the
machines that checked it again. `counted` is `verified` only for an accepted row whose
confirmation is `confirmed`, `unverified` for an accepted row whose confirmation is anything else
(`refused`, `disputed`, `unavailable`, `not_asked`), and `none` for a row that is not accepted. A
refused confirmation is never a verified acceptance.

### A kernel's verdict never stands alone

In a `replay`, `compare` runs the comparator: the statement check, the axiom audit, and the replay
in Lean's kernel. `kernel` replays the same export in nanoda. Every kernel accepts a truncated
export, and a statement redefined as `True`, so a certificate's outcome needs `compare`'s answer;
`two_kernels` means both settled acceptance, `one_kernel` that only Lean's kernel did (the second
did not complete, or was disputed), and the certificate is then `partial`. Lean's kernel inside
`compare` rejecting what nanoda accepted is no rejection of the proof: Lean gives up on a deep
unfolding with the words of a rejection, so the outcome is `undetermined` with the alarm
`kernels_disagree`.

### The source is declared

A certificate prints the project's name, URL, commit and sources as the submitter declared them
(`source_provenance`: `declared`, the only word of this version). They are never fetched or
checked: the controller never builds a project. A third party who checks a claim takes the
claimant's manifest as it is.

### What a lie can and cannot do

A machine's answer is a claim. Every answer is held to its package (the ticket, the digests, the
entries); copies are compared; what two copies do not settle goes to three more machines; a
completed copy against the settled answer is a lie, counted in the integrity document and raising
the alarm `lies`. A cap or a crash is never counted as a lie nor as a rejection. This is what
becomes of a machine that lies, by what it does, as a real group with a machine that lied on purpose
or the controller's own tests showed it:

| A machine | Caught? |
|---|---|
| accepts a false item, returning the export of another row's true proof | yes, at any `recheck_rate`: an export another row has as well is checked again on two more machines, and three more settle it |
| accepts a false item, returning an export of another challenge | yes, at any rate: two machines refuse that export at the pre-check of its confirmation, which counts as an answer against the checker; three more machines check the item again (the reviews) and settle it: the item is not accepted, and the checker's acceptance is counted among the lies |
| accepts a false item, returning an export of another statement that passes the pre-check | the comparator refuses it: the row stays accepted, never `verified`, with the alarm `accepted_confirmation_refused` |
| accepts a false item, returning the export of a valid proof of the same statement that no other row has | only where the sample of the accepted rows takes the row; at `recheck_rate` 0 never |
| rejects a true proof | where a re-check takes the row: outvoted two to one, and the rest of that machine's package goes to three more machines; at `recheck_rate` 0 never, and with no alarm |
| rejects an item the honest machines cannot decide (their programs run out of time) | no, at any rate: their timeouts are no answer, so its rejection stands on one copy (`one_copy`, `partial`), where the row would say `undetermined` |
| gives another export of a challenge than the statement's | yes, where it is one of the two that are asked: the two differ, three more are asked and outvote it, its lie is counted and the alarm `challenge_export_disagree` raised |
| flips a confirmation | yes: the confirmations whose copies differ go to three more machines |
| answers a package with an answer it gave for another, or with nothing | yes: refused when taken in (`unknown_ticket`), or no answer; the honest machines' answers settle it |
| answers a `compare` or `kernel` copy against the honest copies | yes: a dispute of three, the lie counted in the integrity document and in the certificate's `execution_integrity.lies` |

**Two machines that lie together are believed.** A run rests on this: no two machines given one
package lie together. Two that were given one confirmation and both call it confirmed are believed,
with no alarm. So are the two that were asked for one challenge's export, when both return the
export of another statement: no third machine is asked, and nothing says that they lied. By
itself that costs true proofs their verification, since honest machines then refuse those proofs'
confirmations (`accepted_confirmation_refused`). With a lie about an item beside it, it verifies a
false proof: one of the two accepts the item with a proof of another statement, both return that
statement as the challenge's, and the row says `verified` unless a re-check takes the item.

On a group with only two machines that can check, a lie can end `disputed`, never outvoted.

Once the reviews settle an item, the documents keep no word of the confirmation that refused its
export: the row says what the reviews settled, and the integrity document lists its dispute with the
cause `precheck_differs`.

A machine that lies can write its own name into the messages it returns: the messages' normalisation
cuts paths, not names a machine chooses to write, and that reveals only the liar.

### What is not claimed

That a statement means what its author intended (it is the job owner's, and printed); that Lean's
logic is consistent; that statement matching was implemented twice (one matcher,
`lake comparator`, `independent_matchers` 0); that the project's URL and commit are the source of the
export; that a compiled form's fast verdict holds if Mathlib's official build is wrong; that a
native computation is right (a proof that uses native-evaluation axioms trusts the compiler, and
the certificate says so); that the copies ran on machines of independent owners, or that two
verifications ran on different machines (the platform keeps one package's copies apart, nothing
more); that a certificate proves remote execution (digests bind content; a reader re-checks).

## 2. Submitting a job

### The scripts

The controller's scripts come in the package `OutWit.Controller.AI.Proof.Scripts` and run on a
server that has the controller and the Grid module (1.4.0 or later binds copies to packages:
*Copies need Grid 1.4.0*):

| Script | Takes | Gives |
|---|---|---|
| `ProofRuntimeDiagnostics` | nothing | `result`: a `proof.diagnostics@1`; `capabilities`: a blob, `proof-capabilities/1` |
| `ProofPrepareProfile` | `String:profile`: the profile's id, or an empty text for the controller's own | `result`: one preparation a machine the server counted |
| `ProofPreflight` | `Blob:items`, `ProofCheckOptions:opts` | `result`: a `proof.checkPreflight@1` |
| `ProofRun` | `Blob:items`, `ProofCheckOptions:opts` | `results`, `report`, `integrity`, `provenance`: a blob each |
| `ProofReplayPreflight` | `Blob:manifest`, `Blob:challenge`, `Blob:project`, `ProofReplayOptions:opts` | `result`: a `proof.replayPreflight@1` |
| `ProofReplay` | `Blob:manifest`, `Blob:challenge`, `Blob:project`, `ProofReplayOptions:opts` | `certificate`, `report`, `integrity`, `provenance`: a blob each |

### The call

An application uploads the item set as a blob, submits the script `ProofRun` with the blob's id and
the options, follows the job, reads the four variables that name the documents, and downloads
them. Through the platform's SDK (`OutWit.Cloud.SDK`):

<!-- example: sdk -->
```csharp
using OutWit.Cloud.Data.Processing;
using OutWit.Cloud.SDK;
using OutWit.Controller.AI.Proof.Model;

await using var client = new WitCloudClient(serverUrl, identityUrl, apiKey);   // a wit_sk_ application key
await client.ConnectAsync();

// The item set goes up as a blob, in chunks; a break is resumed.
var items = await client.Blobs.UploadBlobFromFileAsync("items.jsonl");
var options = new ProofCheckOptionsData { MaxHeartbeats = 400_000, HardCapSeconds = 120 };

var job = await client.Scripts.SubmitAsync("ProofRun", [items, options]);

// Follow the job until it ends; the progress is a number from 0 to 1.
var end = await job.WaitAsync<Guid?>("report", new Progress<double>(fraction => Console.WriteLine($"{fraction:P0}")), TimeSpan.FromSeconds(10));
if (end.Status != ProcessingJobStatus.Completed)
    throw new InvalidOperationException($"{end.Status}: {end.ErrorMessage}");

// The four documents are blobs, named by the job's variables.
foreach (var (variable, file) in new[] { ("results", "results.jsonl"), ("report", "report.json"), ("integrity", "integrity.json"), ("provenance", "provenance.json") })
{
    var blob = await client.Jobs.GetResultAsync<Guid?>(job.JobId, variable);
    await client.Blobs.DownloadBlobToFileAsync(blob!.Value, Path.Combine(folder, file));
}
```

A replay is the same with three blobs (the manifest, the challenge and the project) and a
`ProofReplayOptionsData`, and gives `certificate` in place of `results`. The job's id is all an
application has to keep: the documents of a finished job are read again by it while the platform
keeps the job (*Limits of a job*).

### What the application references

- **`OutWit.Controller.AI.Proof.Model`, of the controller's version.** The options travel as its
  types, and the preflights and the diagnostics come back as its types. They are MemoryPack
  objects: a reader takes a payload of fewer members than it knows and throws on one of more, so
  the application's model package is the one the server's controller was built with (the
  documents name it: `model`). The package is built for `net10.0` and depends on `OutWit.Common`
  1.3.2, `OutWit.Common.MemoryPack` 1.1.4 and `ZstdSharp.Port` 0.8.8. The same package reads an
  item set, sanitizes a text and pre-checks an export in the application with the server's own
  code (part 3).
- **`OutWit.Cloud.SDK`**, the platform's SDK, for the connection, the blobs and the jobs.

An application that is not .NET needs neither: it sends documents (*The request as a document*).

### The options of a check

| `ProofCheckOptionsData` | In the documents | Least | 0 or empty | Default | Greatest | Refused with |
|---|---|---|---|---|---|---|
| `Profile` | `profile` | | the controller's profile | `lean-4.36.0-mathlib-fc4f59e5` | | `'profile' names a profile this controller does not have; it has 'lean-4.36.0-mathlib-fc4f59e5'` |
| `MaxHeartbeats` | `max_heartbeats` | 1 | the default | 200,000 | 2,000,000 | `'max_heartbeats' must be between 1 and 2000000` |
| `HardCapSeconds` | `hard_cap_s` | 1 | the default | 60 | 600 | `'hard_cap_s' must be between 1 and 600` |
| `PermittedAxioms` | `permitted_axioms` | | no axiom permitted | `Classical.choice`, `Quot.sound`, `propext` | 64 names | `'permitted_axioms' must be a list of at most 64 Lean names` |
| `AllowNative` | `allow_native` | | | false | | |
| `Confirm` | `confirm` | | `All` (the enum's 0) | `all` | | `'confirm' must be all or sample` |
| `ConfirmRate` | `confirm_rate` | 0 | no acceptance confirmed under `sample`: a rate of its own | 1 | 1 | `'confirm_rate' must be between 0 and 1` |
| `RecheckRate` | `recheck_rate` | 0 | nothing checked again by chance: a rate of its own | 0.02 | 1 | `'recheck_rate' must be between 0 and 1` |

`max_heartbeats` is Lean's own budget of an item, deterministic within a few counts; `hard_cap_s` is
the seconds an item may take once its Lean process has imported the profile, after which, and five
seconds more, the process's tree is ended (`timeout`). The import is the machine's, not the item's,
and has a cap of its own, 10 minutes: a machine that does not import the profile within it has no
answer for the item, nor for any other item of the package it has not begun, and they go to another
machine; it is never a `timeout`. The axiom policy is the job owner's trust, never the submitter's:
`sorryAx` is refused whatever the list names, and a native-evaluation axiom is permitted by
`allow_native` alone. `confirm: sample` confirms a share of the acceptances (`confirm_rate`), the
others `not_asked`. `recheck_rate` is the share of the rows that stand on one machine's word checked
again on two more machines (part 4).

A policy that names an axiom the profile lacks keeps a run from starting too: `'permitted_axioms'
names '<the axiom>': the profile has no such axiom, so no challenge could be exported under this
policy and no accepted item confirmed`.

### The options of a replay

| `ProofReplayOptionsData` | In the documents | Least | 0 or empty | Default | Greatest | Refused with |
|---|---|---|---|---|---|---|
| `Stages` | `stages` | | `Full` (the enum's 0) | `full` | | `'stages' must be full, fast or both` |
| `PermittedAxioms` | `permitted_axioms` | | no axiom permitted | `Classical.choice`, `Quot.sound`, `propext` | 64 names | `'permitted_axioms' must be a list of at most 64 Lean names` |
| `AllowNative` | `allow_native` | | | false | | `'allow_native' cannot be true for a replay: the comparator needs every permitted axiom in the challenge's export, and a project's native-evaluation axioms never are.` |
| `MemoryCapMb` | `memory_cap_mb` | 0 | computed from the export's size, per verification | 0 | 24,576 | `'memory_cap_mb' must be between 0 and 24576` |
| `WallCapMinutes` | `wall_cap_min` | 0 | computed from the export's size, per verification | 0 | 480 | `'wall_cap_min' must be between 0 and 480` |

The export form takes `stages: full` only (`'stages' must be full for the export form: it has no
fast stage.`); the compiled form takes `full`, `fast` or `both`. No option chooses a kernel or a
sandbox. How the caps are computed is capabilities.md's *The caps of a replay*.

The sentences of the last columns are fixed: one an option, each starting with the option's name
between quotes. A run's refusal joins them (part 2, *How a job ends*); they carry no code, so an
application that maps a refusal to a field maps it by the name between the first quotes.
`ProofCheckOptionsRules.Check` and `ProofReplayOptionsRules.Check` of the model package give the
range sentences in the application before anything is sent.

### The request as a document

A host that is not .NET submits through the platform's job request document: the script by name
and its parameters by kind. A blob is its id, and the options a document of their type. A check
run, every option at its default but the two named:

<!-- example: request-check -->
```json
{
  "schemaVersion": 1,
  "script": "ProofRun",
  "parameters": [
    { "kind": "uuid", "value": "7b0c0f2d-5d3e-4c7a-9f1e-2a6b8c4d0e13" },
    { "kind": "document", "type": "proof.checkOptions@1", "value": { "maxHeartbeats": 400000, "hardCapSeconds": 120 } }
  ]
}
```

A replay of the full stage with its caps computed:

<!-- example: request-replay -->
```json
{
  "schemaVersion": 1,
  "script": "ProofReplay",
  "parameters": [
    { "kind": "uuid", "value": "3f1e7a52-8c0d-4b6e-a917-5d2c4e8b1f60" },
    { "kind": "uuid", "value": "c6a2d9e4-1b7f-4e3a-8d50-9f4b2c7e6a18" },
    { "kind": "uuid", "value": "0e9b4c71-6d2a-4f85-b3c9-7a1e5d8f2b04" },
    { "kind": "document", "type": "proof.replayOptions@1", "value": { "stages": "full" } }
  ]
}
```

The model package publishes eight types into the platform's document vocabulary:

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

A document names a member by the type's name for it in camel case (`maxHeartbeats`,
`hardCapSeconds`, `permittedAxioms`, `allowNative`, `confirm`, `confirmRate`, `recheckRate`;
`stages`, `memoryCapMb`, `wallCapMinutes`), not by the documents' snake-case names; enums by their
words: `confirm` is `all` or `sample`, `stages` `full`, `fast` or `both`. A member left out is its
default, and `{ "kind": "null" }` in place of the document is the defaults all. A member the
options do not have (a document's snake-case name, a misspelt one) is refused, never passed over:
passed over, it would leave its option at the default, and the run would run under other options
than its lab asked for. A number out of its range passes the door, and the job fails with the
sentence of the option table.

The documents' variables (`results`, `certificate`, `report`, `integrity`, `provenance`, and
`capabilities` of the diagnostics) are blob ids and read as `uuid` values. The `result` of the
preflights and of the diagnostics reads as a value document of its type, its members named as
above. The model package carries the vocabulary for a host without .NET under `documents/`:
`proof.schema.json`, a JSON Schema of the eight types, and `proof_documents.py` and
`proof_documents.hpp`, bindings for Python and C++ that write a request's document and read a
value document.

### What a lab writes for a check

The item set: JSON lines, one item a line, blank lines skipped and not counted
([`proof-items.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Model/docs/proof-items.schema.json)).
`id` names the item, unique in its set; `challenge` is the trusted statement, exactly one
`theorem … := sorry` (or `:= by sorry`); `solution` is the candidate, a proof body or a full declaration of
the challenge's name; `open` the namespaces opened for the item after the profile's own, one open
line an entry; `expected` the dataset's label (`accepted` or `not_accepted`), for a re-validation
run; `tags` are passed through to the item's row. Five items, one of which the language layer
refuses (a command of a hash sign runs while Lean reads the text):

<!-- example: items -->
```json
{"id":"numina-04217","challenge":"theorem numina_04217 (x : \u211d) (h : 2 * x + 3 = 7) : x = 2 := by sorry","solution":"by linarith","open":["Real"]}
{"id":"evil-eval","challenge":"theorem evil (n : \u2115) : n = n := by sorry","solution":"#eval 1"}
{"id":"minif2f-amc12a-2002-p6","challenge":"theorem amc12a_2002_p6 (n : \u2115) (h\u2080 : 0 < n) : \u2203 m, m > n \u2227 \u2203 p, m * p \u2264 m + p := by sorry","solution":"by\n  linarith","tags":"minif2f/test"}
{"id":"numina-11208","challenge":"theorem numina_11208 : (2 : \u2115) ^ 4096 % 7 = 2 := by sorry","solution":"by decide"}
{"id":"native-gcd","challenge":"theorem native_gcd : Nat.gcd 1071 462 = 21 := by sorry","solution":"by native_decide"}
```

The texts reach Lean only through the language layer of the model package: the words that run code
while Lean reads a text, the commands a text may not hold, the attributes off its list, the options
it may not set and the tactic parameters that take code are refused before Lean sees the text,
each with its code (*Every code of a row*). The model package's README lists them.

### What a lab writes for a replay

Three blobs. The manifest is the submitter's declaration of what was built
([`proof-replay-manifest.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Model/docs/proof-replay-manifest.schema.json)):
the form, the Lean version and build, the Mathlib commit that selects the profile, the project as
declared, the main theorems, and the export or the compiled files by their digests. The challenge
is the trusted statement, the job owner's, apart from the manifest because its author may not be
the submitter
([`proof-challenge.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof.Model/docs/proof-challenge.schema.json)):
its modules in elaboration order, the theorems it declares with `sorry`, and the Lean options and
thread stack it is elaborated with. It may be the project's own challenge file, verbatim, Lean's
module system included. The project is the export (NDJSON, plain or compressed with zstd) or the
archive of compiled files the manifest names. The axiom policy is in the options, never in the
manifest.

A small submission of the export form on the `check` profile's revision, its project a tiny
export of one theorem: the manifest,

<!-- example: manifest -->
```json
{
  "schema": "proof-replay-manifest/1",
  "form": "export",
  "lean": "4.36.0",
  "lean_githash": "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9",
  "mathlib": "fc4f59e577feb1a4956671bc04ac18aaaf8cd842",
  "project": {
    "name": "Sample",
    "url": "https://example.org/sample",
    "commit": "0123456789abcdef0123456789abcdef01234567"
  },
  "theorems": ["sum_true"],
  "export": {
    "blob_sha256": "1be7c677b999b2dbba13cf20f8e3cabf6aee7dd9f828e2d41d398052484ef162",
    "blob_bytes": 4372,
    "compression": "none",
    "sha256": "1be7c677b999b2dbba13cf20f8e3cabf6aee7dd9f828e2d41d398052484ef162",
    "bytes": 4372,
    "command": "lake env leanexport Sample -- sum_true"
  },
  "compiled": null,
  "sources": null
}
```

and the challenge:

<!-- example: challenge -->
```json
{
  "schema": "proof-challenge/1",
  "source": "job_owner",
  "catalogue": null,
  "modules": [
    {"name": "Sample.Challenge", "text": "import Mathlib\n\ntheorem sum_true : True := sorry\n"}
  ],
  "theorems": ["sum_true"],
  "options": {"autoImplicit": false}
}
```

The manifest's `lean` is 4.35.0 or later; the export's first line must name `lean4export` of
format 3.1.x with the manifest's Lean version and build. A compiled form's manifest lists every
module with the SHA-256 of each of its files and names the module whose environment holds the main
theorems (`solution_module`).

### Limits of a job

| | |
|---|---|
| An item set | 1,000,000 items and 4 GiB; the item after the last one a set may hold, or the line that passes its size, is written as a refused row (`too_many_items`, `set_too_large`), and the rest is not read |
| A line of a set | 16 MiB (`row_too_long`) |
| A challenge, a solution | 16 KiB and 64 KiB of UTF-8 (`text_too_long`) |
| A replay's export | 16 GiB of NDJSON, refused before any kernel past the pre-check's limits (capabilities.md, *The limits*) |
| A replay's caps | 24,576 MiB and 480 minutes a verification at the most (`cap_over_ceiling`) |
| A document | one blob of the server's store, at most 2,147,483,591 bytes; a set whose results are larger fails by name, and is checked in two parts |
| A deadline | none of the controller's: every item has its budget and its hard cap, every verification its caps |
| The documents | blobs of the server's store, named by the job's variables; read again by the job's id for as long as the platform keeps the job and its blobs. The controller sets no retention of its own and states none |

### Progress

A job's progress (0 to 1) is the platform's number. It moves with the statements of the script
(nine fan-outs of a check run; five steps of a replay, each with its second round of three) and,
inside each fan-out, with what the machines report of their share. The platform also carries the
text of the activity that reported last, for people and never to be parsed: on a machine the
preparation of the profile, in bytes, then the work ("51/256 proofs checked, 12/40 exported"); on
the server the step and what was sent ("step 3 of 9, checking a sample of the items again: 126
items in 15 packages, to 2 machines each"), how many have an answer, and at the end what the run
came to and its alarms ("settled 128 rows: 65 accepted, 65 of them verified, 63 with another
verdict; no alarm"). A fan-out with nothing to send passes at once. A copied package takes as long as its slowest machine,
so the number can stand still for minutes while one machine works. It is no estimate of the time
left.

### How a job ends

A run that cannot start, or cannot be settled, fails as a job; the job's error carries the
controller's sentence:

| When | The job's error carries |
|---|---|
| the set has no row | `The item set has no row.` |
| an option of a check is out of range | `The run's options are refused: 'hard_cap_s' must be between 1 and 600.` (every sentence of the option table that applies, separated by `; `) |
| the profile is not the controller's | `The run's options are refused: 'profile' names a profile this controller does not have; it has 'lean-4.36.0-mathlib-fc4f59e5'.` |
| no machine could work on any item: every package of the items and of the repairs came back with a node's fault | `No machine could work on this run: ` and the faults by code, with whose matter it is |
| a document passes one blob | `The run's document 'results' is larger than the platform can keep as one blob (2147483591 bytes): check the set in two parts or more.` |
| a replay's preflight refuses the submission | `The replay is not run: ` and the first eight of its sentences (the manifest's problems, the options' and the challenge's refusals) |
| `ProofPrepareProfile` names another profile | `This controller does not have the profile that was named; it has 'lean-4.36.0-mathlib-fc4f59e5'.` |
| `ProofPrepareProfile` finds no machine | `No machine of the pool can make the profile ready now: none runs Proof with the memory it needs, is there and is free to take work. Nothing was sent.` |
| `ProofPrepareProfile` on a host that cannot count its machines | `This host cannot say how many machines could make the profile ready, so nothing was sent. A machine that does not hold the profile makes it ready with its first package.` |

A set whose every row is refused is no failure: the run sends nothing to a machine and its results
say why for each row. An item that fails on its own (a refusal, a rejection, a timeout, a crash) is
a row of the results, never a failed job; a replay that ends early still writes a valid
certificate. A fan-out that no machine takes fails the job by the platform's own words (Grid's).
The documents the controller writes are held to each other by the model's validator before they
are stored; documents that do not hold are a failure in words that say it is a fault of the
controller, not of the set.

**Cancel.** A cancelled job has no documents, unless the cancel came after they were written: the
server's activities stop at their next package or row and write nothing, their working files going
with them; machines end every process of their packages.

### How long a run may take

Two things end a run that is only long. **A restart of the server ends it**: nothing takes a run up
again from where it stood, and what its machines had done is lost; it is started again whole. And
**the server keeps what a machine made for 7 days from the machine's answer** (a server's admin can
set another time; up to 1.0.10 it was 24 hours): the exports of a `check` are made in its first
fan-outs and fetched again in its last, so a run that takes longer than that finds the first ones
gone, and their rows end accepted and `unverified` with the alarm `machines_below_two`, though no
machine did anything wrong. A set that the group would work on for more than a day is better sent
as several sets, for the first of the two, and one of more than some days has to be, for the
second; what a set takes, in numbers, is in capabilities.md, *The times it takes*. A `replay` is
not touched by the second.

## 3. Before a run

### What an application knows without the server

The model package reads an item set with the server's own reader before anybody signs in
(`ProofItemSetReader`: every row taken or refused, with its code), sanitizes a text
(`ProofLangSanitizer`), pre-checks an export (`ProofExportPrecheck`, plain or zstd, in a fixed
memory), and checks the options (`ProofCheckOptionsRules`, `ProofReplayOptionsRules`). The
capabilities document gives the rest a form needs. What only the server says is the controller's
own word on a set or a submission: the packages a run would send, whether the profile is the
controller's, the caps a replay's copies would run under. That is the preflight, and it costs the
upload.

### The preflight of a check

`ProofPreflight` reads the set as a run reads it, asks no machine, and gives a
`ProofCheckPreflightData`:

| Field | |
|---|---|
| `Runnable` | whether a run would start: every option in its range, the controller's profile, no permitted axiom the profile lacks, and a row in the set, be it refused |
| `Rows`, `Accepted`, `Refused` | the rows (blank lines are none), taken and refused |
| `BytesRead`, `BytesReadSha256` | the bytes of the set read, and their SHA-256 (the provenance's `inputs.bytes_read_sha256`) |
| `Challenges` | the distinct challenge keys, each elaborated and exported once |
| `RefusalCodes`, `Refusals` | the refused rows by code, and the first 100 refusals in full |
| `OptionProblems` | what keeps the options from a run: the sentences of the option table; the set is still read, each such option at its default |
| `Profile`, `MaxHeartbeats`, `HardCapSeconds`, `PermittedAxioms`, `AllowNative`, `Confirm`, `ConfirmRate`, `RecheckRate` | the options as the run would use them, as numbers and words |
| `NominalCheckBoundSeconds` | the taken items and, twice each, the most items the two samples check again, times the hard cap: a bound of the items' own budgets, never an estimate of the job's time |
| `Packages`, `ItemsPerPackage` | the packages the run would send of the taken items, and the most items of one |
| `Messages` | fixed sentences (below) |

**How a run cuts its work.** The taken items go out once a package, each package to one machine:
with `F` the taken items divided by 128, rounded up, but 64 at the least and 256 at the most, `n`
items make `n / F` packages, rounded down, and never fewer than it takes to have 256 at the most in
each; item `i` goes into package `i mod P`, so the packages differ by one item at the most. Every
other fan-out of a run sends each package to two or three machines, and is cut by its entries times
its copies: the same rule with `F` the entries times the copies divided by 128, rounded up, and 8 at
the least; the confirmations keep a challenge's together, at most as many a package as that cut's
largest and never more than 64. A copied fan-out waits for every copy, and a machine holds one copy
of a package at the most: cut small, the copies spread over the machines by their rates, where one
large package would hold the slowest machine given a copy for the whole of it. The cut reads no
pool: the same set gives the same packages whatever machines there are, and the platform deals the
packages, or their copies, by the machines' rates.

A refusal (`ProofRefusalData`) names the row by `Row`, the line of the set from 1, blank lines
counted; `Id` is the item's id (empty when it could not be read); `Field` the text refused
(`challenge` or `solution`; empty for a refusal of the line, the id, the fields or an open entry,
whose sentence says which entry it is); `Line` the line inside the text; `Construct` what was refused, never more of the text; `Code` a fixed word; `Reason` a
sentence a person can act on. The messages are these sentences and no other: the nominal bound's,
always; what a run would move if every taken item were accepted, and the typical sizes behind it,
where at least one item is taken; and, when they apply, `The item set has no row: a run would be refused.`, `Every row of the
item set is refused: a run would send nothing to a machine, and its results would say why for each
row.`, `The set is larger than a run reads: the row that crosses the limit is refused with its
code, and nothing behind it is read.`, and one for naming `sorryAx`, for naming a native-evaluation
axiom, and for `allow_native` being on.

The preflight of the example set of part 2, under the default options, as a value document of the
platform carries it:

<details><summary>The preflight of the example set</summary>

<!-- example: preflight-check -->
```json
{
  "schemaVersion": 1,
  "kind": "document",
  "type": "proof.checkPreflight@1",
  "value": {
    "runnable": true,
    "rows": 5,
    "accepted": 4,
    "refused": 1,
    "bytesRead": 708,
    "bytesReadSha256": "0983988a1be1b112c4c24324aad2b6f7d54c13c5cc736f9bb687bb3307c15bb7",
    "challenges": 4,
    "refusalCodes": [
      {"name": "command_not_allowed", "count": 1}
    ],
    "refusals": [
      {
        "row": 2,
        "id": "evil-eval",
        "field": "solution",
        "line": 1,
        "construct": "#eval",
        "code": "command_not_allowed",
        "reason": "This is a command of a hash sign, which runs while Lean reads the text. A text holds none."
      }
    ],
    "optionProblems": [],
    "profile": "lean-4.36.0-mathlib-fc4f59e5",
    "maxHeartbeats": 200000,
    "hardCapSeconds": 60,
    "permittedAxioms": ["Classical.choice", "Quot.sound", "propext"],
    "allowNative": false,
    "confirm": "all",
    "confirmRate": 1,
    "recheckRate": 0.02,
    "nominalCheckBoundSeconds": 720,
    "packages": 1,
    "itemsPerPackage": 4,
    "messages": ["The nominal bound is the taken items and, twice each, the most items the samples check again, times the hard cap: the items' own budgets, not an estimate of the job's time. It leaves out making the profile ready, its import by each process, the challenges' exports, the accepted items checked again for an export another item shares, other work that is sent again, and the confirmations.", "If every taken item were accepted, the run would move about 107 MB of exports to the server, which keeps them until the job's files expire, and about 80 MB from it to the machines that confirm. How many items are accepted is not known before the run.", "The sizes are typical figures and not a bound: an accepted item's export is 44 MB at the median (the largest measured 255 MB) and travels as 6.8 MB, a challenge's is 20 MB and travels as 3.2 MB; work that is sent again adds to them."]
  }
}
```

</details>

### The preflight of a replay

`ProofReplayPreflight` reads the submission within bounds and asks no machine: the manifest and the
challenge (16 MiB and 8 MiB), the challenge's modules through the challenge's rules, the project
blob's size and SHA-256 in one pass, an export's first line, the options, the profile the revision
takes and the caps its copies would run under. It refuses `allow_native`, `stages` other than
`full` for the export form, a solution module the compiled form does not list, theorems that are
not the manifest's, a blob that is not the one named, and a cap past the ceilings
(`cap_over_ceiling`); `ProofReplay` refuses the same before it sends anything. The full pre-check
of an export runs on the machines, before any kernel. It gives a `ProofReplayPreflightData`:

| Field | |
|---|---|
| `Runnable` | whether a replay would start |
| `Form`, `Stages` | the manifest's form (`export`, `compiled`; left out when the manifest says none that can be read) and the stages the run would take |
| `ManifestProblems` | fixed sentences, one a broken rule of the manifest, of the blob or of the caps |
| `BlobBytes`, `BlobSha256Matches` | the project blob's size, and whether its size and SHA-256 are the manifest's |
| `MetaLine` | the export's first line as read: the exporter and the versions |
| `ChallengeRefusals` | the sanitizer's refusals of the challenge's modules (`Row` is the module's place) |
| `OptionProblems` | the option table's sentences |
| `Theorems`, `PermittedAxioms`, `AllowNative` | the main theorems and the axiom policy |
| `ProfileId`, `ProfileState` | the revision's profile, `pinned` (the `check` profile's revision) or `to_make` (made by two machines from Mathlib's cache) |
| `Caps` | per verification its cap (`ProofCapData`: `Verification`, `State` `resolved` with `MemoryBytes`, `WallSeconds` and `Machines`, or `pending_artifacts` until the export it depends on exists) |
| `Messages` | fixed sentences |

The preflight of the submission of part 2, under the default options:

<details><summary>The preflight of the example submission</summary>

<!-- example: preflight-replay -->
```json
{
  "schemaVersion": 1,
  "kind": "document",
  "type": "proof.replayPreflight@1",
  "value": {
    "runnable": true,
    "form": "export",
    "stages": "full",
    "manifestProblems": [],
    "blobBytes": 4372,
    "blobSha256Matches": true,
    "metaLine": "lean4export 3.1.0, format 3.1.0, Lean 4.36.0 (611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9)",
    "challengeRefusals": [],
    "optionProblems": [],
    "theorems": ["sum_true"],
    "permittedAxioms": ["Classical.choice", "Quot.sound", "propext"],
    "allowNative": false,
    "profileId": "lean-4.36.0-mathlib-fc4f59e5",
    "profileState": "pinned",
    "caps": [
      {"verification": "compare", "state": "pending_artifacts"},
      {"verification": "kernel", "state": "resolved", "memoryBytes": 1610612736, "wallSeconds": 301}
    ],
    "messages": ["The full pre-check runs on the nodes, before any kernel; this preflight read the blob's size and digest, the first line and the manifest only."]
  }
}
```

</details>

### The diagnostics

`ProofRuntimeDiagnostics` says what the controller of the server's process carries and can do, in
a `ProofRuntimeDiagnosticsData`. It describes the server's process, not the machines, and names
none:

| Field | |
|---|---|
| `ControllerVersion`, `Platform` | the controller, and `win-x64`, `linux-x64` or `osx-arm64` |
| `ToolchainsHeld`, `ProfilesHeld` | the Lean versions and the profiles this process holds |
| `FreeDiskBytes`, `MemoryBytes`, `AvailableMemoryBytes`, `CommitLimitBytes`, `CommitChargedBytes` | the client's folders' free disk, the memory, and on Windows the commit (0 elsewhere) |
| `Sandbox`, `SandboxProblem` | `bwrap` or `none`, and why there is none, in fixed words without a path |
| `CheckDegree`, `DegreeReason` | the Lean processes a `check` runs at once here, and why: `cores`, `cap`, `memory`, `commit` or `no_memory` |

### The capabilities document

`ProofRuntimeDiagnostics` gives beside it the capabilities document (`capabilities`, a JSON blob,
[`proof-capabilities.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-capabilities.schema.json)):
the sentence on trusted machines, the profiles, the kernels, the defaults and the ceilings of both
options, the limits, the caps' rule, every list of words, per activity the least memory a machine
must report, the benchmark's unit, the platforms, and, when the server can say, the pool in totals.
`pool.with_profile` counts the machines that measured themselves on the profile, not those that hold
it: a machine that has prepared the profile and was not measured is not counted, and one that was
measured may have lost its files since. An application must not read it as "has Lean and Mathlib in
place"; what is in place on each machine asked is what `ProofPrepareProfile` gives back.
Every list of words is the list the controller writes the documents with: a legend or a filter
built from it meets no word it does not list. A few fields have words of their own that `words`
does not hold, and their schemas do: the outcome of a certificate's statement check (`passed`,
`statement_mismatch`, `axioms_refused`), what a statement was checked by, the mode of a document,
the names and the programs of the kernels, and the field an input's refusal is about. The document of this version, without a pool:

<details><summary>The capabilities document</summary>

<!-- example: capabilities -->
```json
{
  "schema": "proof-capabilities/1",
  "controller": "1.0.11",
  "model": "1.1.0",
  "trusted_machines": "Proof is off by default. It runs only on machines whose platform admin or own user accepted it, and runs there the code it is given: a candidate, a challenge, compiled files. Accept it only on machines you would let run your team's Lean code.",
  "profiles": {
    "check": {
      "id": "lean-4.36.0-mathlib-fc4f59e5",
      "lean": "4.36.0",
      "mathlib": "fc4f59e577feb1a4956671bc04ac18aaaf8cd842",
      "asset_sha256": "e8cdabdc9cbedc4143a05a3f0fa89e0eac840cd5ab2f70cce60a4d1537bf24e5",
      "asset_bytes": 474778624
    },
    "replay": {"lean_min": "4.35.0", "made_on_demand": true}
  },
  "kernels": [
    {"name": "lean", "version": "4.36.0", "verification": "compare", "threads": 1},
    {"name": "nanoda", "version": "0.4.17", "verification": "kernel", "threads": 4}
  ],
  "defaults": {
    "check": {
      "profile": "lean-4.36.0-mathlib-fc4f59e5",
      "max_heartbeats": 200000,
      "hard_cap_s": 60,
      "permitted_axioms": ["Classical.choice", "Quot.sound", "propext"],
      "allow_native": false,
      "confirm": "all",
      "confirm_rate": 1,
      "recheck_rate": 0.02
    },
    "replay": {
      "stages": "full",
      "permitted_axioms": ["Classical.choice", "Quot.sound", "propext"],
      "allow_native": false,
      "memory_cap_mb": 0,
      "wall_cap_min": 0
    }
  },
  "ceilings": {
    "check": {
      "max_heartbeats": 2000000,
      "hard_cap_s": 600,
      "permitted_axioms": 64,
      "confirm_rate": 1,
      "recheck_rate": 1
    },
    "replay": {"permitted_axioms": 64, "memory_cap_mb": 24576, "wall_cap_min": 480}
  },
  "limits": {
    "items": {
      "rows": 1000000,
      "set_bytes": 4294967296,
      "line_bytes": 16777216,
      "id_characters": 64,
      "challenge_bytes": 16384,
      "solution_bytes": 65536,
      "open_entries": 16,
      "open_bytes": 1024,
      "tags_characters": 256
    },
    "export": {"bytes": 17179869184, "lines": 300000000},
    "precheck": {
      "line_bytes": 16777216,
      "literal_digits": 100000,
      "term_depth": 16384,
      "json_depth": 16,
      "duplicate_entries": 128000000
    },
    "compiled": {"modules": 20000, "bytes": 17179869184},
    "challenge": {
      "modules": 16,
      "module_bytes": 65536,
      "theorems": 64,
      "theorem_name_bytes": 1000,
      "max_heartbeats": 10000000,
      "thread_stack_kb": 1048576,
      "options": ["autoImplicit", "relaxedAutoImplicit", "maxHeartbeats", "maxSynthPendingDepth", "maxRecDepth", "synthInstance.maxHeartbeats"]
    }
  },
  "caps": {
    "compare": {"floor_bytes": 3221225472, "bytes_per_gb": 2630667469},
    "kernel": {"floor_bytes": 1610612736, "bytes_per_gb": 3049426781},
    "wall_base_s": 300,
    "wall_per_gb_s": 900,
    "windows_free_commit_floor_bytes": 8589934592
  },
  "words": {
    "outcomes": ["accepted", "kernel_rejected", "statement_mismatch", "axioms_refused", "undetermined"],
    "executions": ["completed", "unsupported", "timeout", "memory_cap", "crashed", "cancelled", "unavailable"],
    "assurances": ["complete", "partial", "disputed"],
    "assurance_reasons": ["one_kernel", "copies_short", "unbound", "fast_only", "fast_incomplete"],
    "statement_integrity": ["matched", "mismatch", "not_checked"],
    "axiom_integrity": ["standard", "extended", "refused", "not_checked"],
    "kernel_verification": ["two_kernels", "one_kernel", "rejected", "disagree", "not_checked"],
    "kernel_scopes": ["closure", "project"],
    "execution_integrity": ["two_machines", "one_machine", "disputed", "none"],
    "source_provenance": ["declared"],
    "challenge_sources": ["job_owner", "submitter", "catalogue"],
    "statuses": ["ok", "refused", "no_result", "disputed"],
    "verdicts": ["accepted", "rejected", "incomplete", "axioms_refused", "statement_mismatch", "challenge_error", "budget", "undetermined", "none"],
    "row_executions": ["completed", "timeout", "memory_cap", "crashed", "cancelled", "none"],
    "paths": ["pool", "fresh", "none"],
    "confirmations": ["confirmed", "refused", "disputed", "unavailable", "not_asked", "none"],
    "confirmation_codes": ["statement_mismatch", "axioms_refused", "kernel_rejected"],
    "confirmation_scopes": ["artifact", "source"],
    "counted": ["verified", "unverified", "none"],
    "rechecks": ["agree", "disagree", "disputed"],
    "recheck_reasons": ["sample", "shared_export"],
    "expected": ["accepted", "not_accepted", "none"],
    "expected_agreements": ["agree", "disagree", "n/a"],
    "settled_by": ["one_copy", "copies", "dispute"],
    "error_kinds": ["unknown_identifier", "type_mismatch", "unsolved_goals", "tactic_failed", "syntax", "other"],
    "export_refused": ["meta_invalid", "index_invalid", "entry_duplicate", "line_too_long", "literal_too_long", "term_too_deep", "json_invalid", "theorem_missing", "too_large", "compression_invalid"],
    "sanitizer_codes": ["row_malformed", "row_too_long", "id_invalid", "id_duplicate", "field_missing", "field_invalid", "field_not_allowed", "text_too_long", "character_not_allowed", "syntax_error", "command_not_allowed", "attribute_not_allowed", "option_not_allowed", "declaration_count", "name_mismatch", "challenge_invalid", "too_many_items", "set_too_large"],
    "certificate_refusals": ["export_size_mismatch", "export_digest_mismatch", "cap_over_ceiling", "profile_unavailable", "challenge_error", "challenge_mismatch", "compiled_invalid", "load_error"],
    "refusal_places": ["precheck", "caps", "profile", "challenge", "files"],
    "bindings": ["bound", "unbound", "mixed", "none"],
    "dispute_causes": ["outcomes_differ", "precheck_differs", "digests_differ", "audit_differs", "surplus", "copies_short", "lie_in_package"],
    "dispute_outcomes": ["resolved", "no_majority", "too_few_copies", "surplus_copies"],
    "results_refused": ["unknown_ticket", "duplicate", "unreadable", "content", "surplus", "other_package"],
    "node_faults": ["version_mismatch", "package_invalid", "ticket_invalid", "package_too_large", "package_hash_mismatch", "package_unreadable", "package_mismatch", "memory_insufficient", "disk_insufficient", "toolchain_unavailable", "profile_unavailable", "download_failed", "upload_failed"],
    "no_result_codes": ["version_mismatch", "package_invalid", "ticket_invalid", "package_too_large", "package_hash_mismatch", "package_unreadable", "package_mismatch", "memory_insufficient", "disk_insufficient", "toolchain_unavailable", "profile_unavailable", "download_failed", "upload_failed", "node_refused", "cancelled", "host_fault", "unknown_ticket", "duplicate", "unreadable", "content", "surplus", "other_package", "no_answer"],
    "rounds": ["main", "repair", "dispute"],
    "verifications": ["check", "confirm", "recheck", "challenge_export", "profile", "export_compiled", "fast", "compare", "kernel"],
    "pipeline": ["profile", "challenge_export", "export_compiled", "fast", "precheck", "compare", "kernel"],
    "sandboxes": ["bwrap", "none"],
    "stage_states": ["run", "not_run"],
    "stages": ["full", "fast", "both"],
    "forms": ["export", "compiled"],
    "confirm": ["all", "sample"],
    "compressions": ["zstd", "none"],
    "profile_states": ["to_make", "pinned"],
    "cap_states": ["resolved", "pending_artifacts"],
    "duplicates_skipped_reasons": ["entries_over_limit", "table_full", "probe_limit"],
    "alarms": ["lies", "disputed", "kernels_disagree", "stages_disagree", "profile_disagree", "challenge_export_disagree", "cap_on_passed_export", "machines_below_two", "not_bound", "accepted_confirmation_refused", "counts_mismatch", "statement_checks_disagree"],
    "degree_reasons": ["cores", "cap", "memory", "commit", "no_memory"]
  },
  "node": {
    "activities": [
      {"activity": "Proof.CheckBatch", "memory_bytes": 16106127360},
      {"activity": "Proof.ChallengeExport", "memory_bytes": 16106127360},
      {"activity": "Proof.ConfirmBatch", "memory_bytes": 4294967296},
      {"activity": "Proof.PrepareProfile", "memory_bytes": 4294967296},
      {"activity": "Proof.Compare", "memory_bytes": 4294967296},
      {"activity": "Proof.Kernel", "memory_bytes": 4294967296},
      {"activity": "Proof.Verify", "memory_bytes": 4294967296},
      {"activity": "Proof.MakeProfile", "memory_bytes": 4294967296},
      {"activity": "Proof.ExportCompiled", "memory_bytes": 16106127360},
      {"activity": "Proof.ReplayModules", "memory_bytes": 16106127360}
    ],
    "priority": "below_normal"
  },
  "benchmark_unit": "proof-bench@v1",
  "platforms": ["win-x64", "linux-x64", "osx-arm64"],
  "pool": null
}
```

</details>

### Making the machines ready

A machine makes the `check` profile ready with the first package it is given: Lean 4.36.0 from its
official release and Mathlib from one archive of this repository's releases, about 1.1 GB fetched
once and 9 GiB on disk, every file checked before Lean reads it. `ProofPrepareProfile` does it
ahead of a run: the server counts the machines that can take the preparation and sends one to each.
It names no machine, so it is a plan and not a promise: a machine that comes or goes meanwhile may
be given two, the second of which finds everything there, and another none, which then prepares
with its first package. A machine too small for the library is given the toolchain alone, with
which it confirms. `result` has one entry a preparation: what is held, what it took, or why it is
not held. Its type is the controller's own and not one of the model package, so an application
reads it on the server's side or by the job's variables there; as a document
(`GetVariableDocument`) it is refused in this version.

## 4. Reading a check run

### The documents

| Variable | Document | Schema |
|---|---|---|
| `results` | one JSON line an item, in the set's order, refused items included | [`proof-results.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-results.schema.json), named by the report |
| `report` | what the run ran with, and the counts of its rows | [`proof-report.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-report.schema.json), `proof-report/1` |
| `integrity` | what the server did with what the machines returned: copies, disputes, lies, failures, the binding, the alarms | [`proof-integrity.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-integrity.schema.json), `proof-integrity/1` |
| `provenance` | what the run ran with: the profile, the toolchain, the kernels, the options as resolved, the inputs by digest, the sandboxes | [`proof-provenance.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-provenance.schema.json), `proof-provenance/1` |

A `proof-profile/1` ([`proof-profile.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-profile.schema.json))
is a trusted environment of a Mathlib revision: its Lean, its Mathlib commit, its files by digest,
and how many machines agreed on it
([`profile.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/profile.json)
is the `check` profile, its cache in short).

Numbers are written as numbers: sizes and memory in bytes, times in seconds with at most three
decimals, an option as the number the run used (never the word "default"). Digests are SHA-256, 64
lower-case hexadecimal digits. Every message is normalised before it is written: a known folder of
the machine becomes a token (`<item>`, `<profile>`, `<toolchain>`, `<home>`), any other absolute
path is cut to its last part, and the text is cut to 1,024 characters; a writer that still finds an
absolute path in a message writes a fixed sentence in its place.

### A row of the results

A row is tied to the item by `index`: the items of the set counted from 0, taken and refused, blank
lines not. A refusal of the preflight names the line of the set instead (`Row`, from 1, blank lines
counted).

| Field | |
|---|---|
| `index`, `id`, `tags`, `expected` | the item: its place, its id (empty for a refused row whose id could not be read), its tags, its label (`accepted`, `not_accepted`, `none`) |
| `status` | `ok` (a settled answer), `refused` (the set's reader or the sanitizer refused the item; no machine saw it), `no_result` (no machine answered, after the repair round either), `disputed` (the machines' answers contradict each other and three more did not settle it) |
| `code`, `message`, `field`, `line` | for `refused` the sanitizer's or the reader's code, its sentence and where; for `no_result` what the machines said last; for `disputed` the outcome of the dispute that stands; for `ok` empty |
| `verdict` | the elaborator's: `accepted`, `rejected` (Lean reported an error), `incomplete` (`sorryAx`), `axioms_refused`, `statement_mismatch`, `challenge_error` (the challenge does not elaborate on the profile), `budget` (`maxHeartbeats` reached: deterministic, within a few counts), `undetermined` (the process did not complete), or `none` for a row that is not `ok` |
| `execution` | how the settled answer's process ended: `completed`, `timeout`, `memory_cap`, `crashed`, `cancelled`, or `none`. A cap or a crash is never a rejection |
| `error`, `error_kind`, `errors` | Lean's first error (its line, column and message, normalised), its class (`unknown_identifier`, `type_mismatch`, `unsolved_goals`, `tactic_failed`, `syntax`, `other`), and how many errors there were |
| `axioms` | the axioms the declaration rests on, sorted. Show them as the proof's axioms for an `accepted` row alone: a `rejected` row can list `sorryAx`, Lean's stand-in for the proof that failed, which means nothing there, and an `axioms_refused` row lists what was refused |
| `heartbeats`, `path` | Lean's count of work, in the unit of `maxHeartbeats`, and the path that gave the answer (`pool` or `fresh`); null and `none` where no process completed |
| `export_sha256` | the SHA-256 of an accepted item's export |
| `confirmation` | `result` (`confirmed`, `refused`, `disputed`, `unavailable`, `not_asked`, or `none` for a row that is not accepted), `scope` (`artifact`), `code` (for `refused`: `statement_mismatch`, `axioms_refused` or `kernel_rejected`), `copies`, `machines`, `settled_by` |
| `counted` | what a metric reads: `verified`, `unverified`, `none` |
| `recheck` | null, or the re-check: `reason` (`sample`, `shared_export`), `result` (`agree`, `disagree`, `disputed`), `verdict`, `copies`, `machines` |
| `copies`, `settled_by` | the copies that gave the settled answer, and how it was settled: `one_copy` (one machine's word, nothing contradicting it), `copies` (two that agreed), `dispute` (three more machines) |
| `assurance` | `complete` for an accepted item confirmed by two bound copies, a non-accepted item whose verdict two machines gave, or a refused row (the refusal policy ran in full, not that a proof was verified); `partial` for a verdict on one machine's word; `disputed` |
| `expected_agreement` | a settled mathematical verdict (`accepted`, `rejected`, `incomplete`, `axioms_refused`, `statement_mismatch`) against the label: `agree`, `disagree`, or `n/a` (no label, or no such verdict: a missing answer is never a disagreement) |

### The re-checks

Of the rows that stand on one machine's word, two samples are checked again on two more machines,
each its share of `recheck_rate` (2 % by default, at least 50 a job of each, every such row when
there are fewer; none when `recheck_rate` is 0): one among the accepted rows, which the report lists
in `sampled_accepted`, and one among the others, in `sampled`. An accepted row whose export another
row's settled answer has as well is checked again whatever the samples take, unless those rows have
one challenge key and one solution, byte for byte (`shared_exports`). A re-checked row says why in
`recheck.reason`. Where two machines of a re-check do not repeat an acceptance, or find one the
first answer was not, three more machines are asked. Where a re-check finds a lie, every other row
of the same package of the first fan-out that rests on that machine's word goes to three more
machines as well: the integrity document counts them as `lie_in_package`, and names no package and
no machine. A row three more machines were asked about has in the integrity document's `disputes`
what it stood on before (`before`), so the samples can be made again from the documents. So by
default most rows that are no acceptance are `partial`, while an accepted one is `complete` once two
machines confirmed it; with fewer than 50 of either kind every row of that kind is checked again.

**`sample_seed`** is what the samples were drawn with: 32 random bytes the server makes when every
item has its answer, so that no machine can tell beforehand which of its answers will be looked at
again. Anybody can make the samples again from it: a row's rank is the SHA-256 of one byte of 1, the
sample's purpose (`proof.plan.recheck`, `proof.plan.recheck.accepted`, or `proof.plan.confirm` with
`confirm: sample`) and the seed's 64 digits, each as its length in four bytes, big-endian, and its
bytes, and the row's index in eight bytes, big-endian; a sample is the rows of the lowest ranks among
those it can choose.

**At `recheck_rate` 0** nothing is looked at again by chance; the report states the rate in
`run.options`. A false rejection then stands, and so does any other verdict but an acceptance that
an honest item was given on one machine's word, with no alarm. A false acceptance does not pass
that way unseen: an export another row has as well is checked again whatever the rate, an export
the pre-check refuses meets two refusals at its confirmation and then the reviews, and one of
another statement is refused by the comparator. What passes is the export of another valid proof of
the same statement that no other row has, the checker's own, which only a sample finds. A lab that
needs every link checked sets `recheck_rate: 1`, which asks two more machines about every row on one
machine's word, accepted or not.

### The confirmations

Every acceptance is confirmed in the run's one fan-out of confirmations, against the export of its
challenge that two machines made alike. A challenge's export is the same bytes on every platform, so
two machines are asked for it, and two equal exports settle it. Where the two differ, where one or
both gave none, or where more answers came back than were asked for, three more machines are asked,
in a fan-out of its own, and two equal exports of those three settle it; there is no round after
that. Each round is settled by its own answers alone, since a machine of the second may be one of
the first. A confirmation goes the same way: to two machines, and to three more where the two differ
or are too few. Without two such exports of the challenge, or without an export of its own,
its confirmation is `unavailable`, and so is that of every item whose proof rests on a native
evaluation (`allow_native`), which no kernel checks: such a row is never `verified`, no machine is
asked, and the report says so in its `messages`.

A confirmation the comparator refused leaves the row as its checker left it: accepted,
`unverified`, with the alarm `accepted_confirmation_refused`. Nobody is called a liar for it: the
comparator judged an export and not the item, and an item can fail it by a matter of its own. One
that two machines refused at the structural pre-check is another thing. The checker ran the same
pre-check over the same bytes before it returned them, so no honest checker returns an export the
pre-check refuses (one of another challenge's theorem, say). Such an item goes to three more machines
once the confirmations are in, the reviews, and their answer settles the row as three machines settle
a dispute: `settled_by: dispute`, the checker's acceptance among `lies` where they do not repeat it,
and the row among the integrity document's `disputes`, with the cause `precheck_differs`; the
confirmation's own words (the pre-check's code) are then in no document, the row's `confirmation`
being that of the verdict the reviews settled. Three that do not agree leave it
`disputed`, never accepted; too few answers leave it `disputed` where one contradicts the acceptance, and as its confirmation left it where none came. Where the three accept
the item, with an export of theirs, that export is confirmed by no one: the confirmations were before
them, and nothing is sent twice. The row is then accepted, `unverified`, with its confirmation
`unavailable` and the alarm `machines_below_two`, and its dispute says why. Under `confirm: sample`
there are no reviews, and such a row stays accepted with its refused confirmation.

**What `verified` says, and what it does not.** Two machines, at least one of them another than the
one that checked the item, had Lean's kernel check the export that came back for the item against
the export of its challenge: the challenge's statement is proved, on the permitted axioms, as surely
as two machines say it. That this export is the challenge's own is the word of the two machines that
made it alike. That the item's export was made from its own text is the word of the machine that
checked it, but for the rows two more machines elaborated again and made the same export of:
those the sample of the accepted rows took, and every accepted row whose export another row has as
well.

### Heartbeats, flips and the rest

**`heartbeats`** are comparable only between rows of one `path`: a pooled process has initialised
what earlier items touched; the report gives each path's least, median, 90th percentile and largest
by the nearest rank, with the budget. A row of which some answers reached the budget and others did
not is a flip: the machines that said the same settle it, the report lists it under `flips`, and it
is never counted as a disagreement.

**`bytes_moved`** is what the run moved, as the server knows it: its packages, the machines'
answers, and the exports of accepted items, which are most of it.

**A program the machine ended is run once more.** Where Lean or its exporter ended because of the
machine and not of its input (a compiled file of the profile it could not read while memory was
short, an exit or a signal nothing in the text explains), the machine reads its memory again and runs
the program a second time, and that ending is the answer. A verdict, a cap, a refusal of the
pre-check and a cancel are never run again. An item accepted in the pool is run once more to write
its export, under the bounds every item has: the profile's import has 10 minutes, the item its
`hard_cap_s` from the import's end, so a slow machine's import costs no item its verdict and no
accepted item its export. A machine whose import does not end within the 10 minutes begins no other
for that package: an item it had accepted by then and not yet run again keeps its verdict and has no
export.

**A set cut at a limit** ends with the refused row that crossed it, and no row follows it; the report
says `truncated`, and `bytes_read` and the provenance's digest cover the bytes read.

The report counts the very rows the results carry: the writer of the results counts each row as it
writes it, and the report and the integrity document are written from that count.

### Every code of a row

`code` is a fixed word; which words a status has is the capabilities' `words` (`sanitizer_codes`,
`no_result_codes`, `dispute_outcomes`).

| Status | Code | |
|---|---|---|
| `refused` | `row_malformed` | the line is not one JSON object of valid UTF-8, or gives a field twice |
| `refused` | `row_too_long` | the line is longer than 16 MiB |
| `refused` | `id_invalid` | the id is not 1 to 64 of `A-Z a-z 0-9 . _ -` |
| `refused` | `id_duplicate` | an earlier item has the id |
| `refused` | `field_missing` | a field the item needs is absent |
| `refused` | `field_invalid` | a field of another type, or out of range |
| `refused` | `field_not_allowed` | a name that is no field |
| `refused` | `text_too_long` | a text has more bytes of UTF-8 than a text of its kind may have |
| `refused` | `character_not_allowed` | a text is no UTF-8, or holds a character a reader cannot see or that changes what a reader sees |
| `refused` | `syntax_error` | a comment, a string or a name left open, a construct that cannot be read with certainty, a text that cannot be cut into commands |
| `refused` | `command_not_allowed` | a command the text may not hold, or a word that runs code or changes what later text means |
| `refused` | `attribute_not_allowed` | an attribute off the list |
| `refused` | `option_not_allowed` | an option the text may not set |
| `refused` | `declaration_count` | a solution with more than one declaration |
| `refused` | `name_mismatch` | a solution that declares another name than its challenge's |
| `refused` | `challenge_invalid` | a challenge that is not exactly one `theorem … := sorry` |
| `refused` | `too_many_items` | the item after the 1,000,000th: it and the rest were not read |
| `refused` | `set_too_large` | the line that passes 4 GiB: it and the rest were not read |
| `no_result` | `version_mismatch` | the last machine runs another controller version than the package asks for |
| `no_result` | `package_invalid` | the last machine took the package for none |
| `no_result` | `ticket_invalid` | the package carried no ticket in the form of one |
| `no_result` | `package_too_large` | the package held more than a machine takes |
| `no_result` | `package_hash_mismatch` | the package's blob reached the last machine with other bytes |
| `no_result` | `package_unreadable` | the last machine could not read the package, or (Windows) its job's folder is too deep for the paths of the package's files |
| `no_result` | `package_mismatch` | the package held other items than its reference names |
| `no_result` | `memory_insufficient` | the last machine could not hold the work's memory now |
| `no_result` | `disk_insufficient` | the last machine had not the disk the work needs |
| `no_result` | `toolchain_unavailable` | the toolchain could not be had and verified on the last machine, or (Windows) the folder it is kept in is too deep |
| `no_result` | `profile_unavailable` | the profile could not be had on the last machine, or (Windows) the folder it is kept in is too deep |
| `no_result` | `download_failed` | the last machine could not download a blob |
| `no_result` | `upload_failed` | the last machine could not upload its rows |
| `no_result` | `node_refused` | every machine given the item refused it, which an honest machine never does |
| `no_result` | `cancelled` | the job was cancelled |
| `no_result` | `host_fault` | the server could not settle the item. Reserved: this version ends a run it cannot settle, and writes it nowhere |
| `no_result` | `unknown_ticket` | the last result came under a ticket the server never gave out |
| `no_result` | `duplicate` | the last result was one the server had already |
| `no_result` | `unreadable` | the last result could not be read |
| `no_result` | `content` | the last result held a row no machine could have written, or other digests than its package's, or named other exports than its rows |
| `no_result` | `surplus` | more results came for the package than were asked for |
| `no_result` | `other_package` | the last result came back for another package than the one it was bound to |
| `no_result` | `no_answer` | no answer came back for the item at all |
| `disputed` | `no_majority` | no answer was given by more machines than any other, and by two at least |
| `disputed` | `too_few_copies` | fewer than two of the three more machines answered |
| `disputed` | `surplus_copies` | the leading answer does not lead by two machines once a machine's possible second answers are left out |

A refused confirmation has a code of its own: `statement_mismatch` (the export proves another
statement), `axioms_refused` (it rests on an axiom outside the policy) or `kernel_rejected` (Lean's
kernel rejected its terms, a constant its proof uses missing from it among them).

### What the user can do

| A row says | What the user can do |
|---|---|
| `budget` | raise `max_heartbeats`: the proof used Lean's budget up |
| `undetermined` with `timeout` | raise `hard_cap_s`: the item ran out of its own time, which the profile's import is not counted in |
| `undetermined` with `memory_cap` | nothing in the options: the item needs more memory than a Lean process may take; another proof |
| `undetermined` with `crashed` | run the item again, and report it if it crashes again |
| `rejected` | read `error` and `error_kind`: Lean's own first error |
| `incomplete` | the proof rests on `sorry` |
| `axioms_refused` | read `axioms`: an axiom outside `permitted_axioms`; a native evaluation is permitted by `allow_native` alone, and such a row is never `verified` |
| `statement_mismatch` | the solution's declaration is not the challenge's |
| `challenge_error` | fix the challenge: it does not elaborate on the profile |
| `refused` | fix the item: `code`, `message`, `field` and `line` say what is wrong |
| `no_result` | run the item again; `code` says what the machines said last |
| `disputed` | run the item again, and report it: machines answered otherwise |
| `unverified` | read `confirmation`: refused (its `code`), disputed, unavailable, or not asked under `confirm: sample` |
| `partial` | the verdict rests on one machine: raise `recheck_rate` (1 checks every such row again) |
| `disagree` | the verdict is the other one than the label expects: check the label |

### The example

The example set of part 2, run with the default options on machines that answered alike: an
accepted item, confirmed, which the sample of the accepted re-checked; a refused one; two rejections
(a tactic that failed, and a `decide` that went past Lean's recursion depth long before its budget)
and an axiom refused, which their re-checks agreed with.

<details><summary>The results</summary>

<!-- example: results -->
```json
{"index":0,"id":"numina-04217","status":"ok","code":"","message":"","field":"","line":0,"verdict":"accepted","execution":"completed","error":null,"error_kind":"","errors":0,"axioms":["Classical.choice","Quot.sound","propext"],"heartbeats":48213,"path":"pool","export_sha256":"094459481dadd85973b4e278903ad8a2bb42f4938cdce0c5972e1c3b2dd76f1b","confirmation":{"result":"confirmed","scope":"artifact","code":"","copies":2,"machines":2,"settled_by":"copies"},"counted":"verified","recheck":{"reason":"sample","result":"agree","verdict":"accepted","copies":2,"machines":2},"copies":3,"settled_by":"copies","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
{"index":1,"id":"evil-eval","status":"refused","code":"command_not_allowed","message":"This is a command of a hash sign, which runs while Lean reads the text. A text holds none.","field":"solution","line":1,"verdict":"none","execution":"none","error":null,"error_kind":"","errors":0,"axioms":[],"heartbeats":null,"path":"none","export_sha256":null,"confirmation":{"result":"none","scope":"artifact","code":"","copies":0,"machines":0,"settled_by":""},"counted":"none","recheck":null,"copies":0,"settled_by":"","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
{"index":2,"id":"minif2f-amc12a-2002-p6","status":"ok","code":"","message":"","field":"","line":0,"verdict":"rejected","execution":"completed","error":{"line":2,"column":2,"message":"linarith failed to find a contradiction"},"error_kind":"tactic_failed","errors":1,"axioms":[],"heartbeats":121044,"path":"fresh","export_sha256":null,"confirmation":{"result":"none","scope":"artifact","code":"","copies":0,"machines":0,"settled_by":""},"counted":"none","recheck":{"reason":"sample","result":"agree","verdict":"rejected","copies":2,"machines":2},"copies":3,"settled_by":"copies","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":"minif2f/test"}
{"index":3,"id":"numina-11208","status":"ok","code":"","message":"","field":"","line":0,"verdict":"rejected","execution":"completed","error":{"line":1,"column":3,"message":"maximum recursion depth has been reached"},"error_kind":"other","errors":1,"axioms":[],"heartbeats":115,"path":"pool","export_sha256":null,"confirmation":{"result":"none","scope":"artifact","code":"","copies":0,"machines":0,"settled_by":""},"counted":"none","recheck":{"reason":"sample","result":"agree","verdict":"rejected","copies":2,"machines":2},"copies":3,"settled_by":"copies","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
{"index":4,"id":"native-gcd","status":"ok","code":"","message":"","field":"","line":0,"verdict":"axioms_refused","execution":"completed","error":null,"error_kind":"","errors":0,"axioms":["Classical.choice","Lean.ofReduceBool","Lean.trustCompiler","Quot.sound","propext"],"heartbeats":1204,"path":"pool","export_sha256":null,"confirmation":{"result":"none","scope":"artifact","code":"","copies":0,"machines":0,"settled_by":""},"counted":"none","recheck":{"reason":"sample","result":"agree","verdict":"axioms_refused","copies":2,"machines":2},"copies":3,"settled_by":"copies","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
```

</details>

<details><summary>The report</summary>

<!-- example: report -->
```json
{
  "schema": "proof-report/1",
  "run": {
    "mode": "check",
    "controller": "1.0.11",
    "model": "1.1.0",
    "profile": "lean-4.36.0-mathlib-fc4f59e5",
    "options": {
      "profile": "lean-4.36.0-mathlib-fc4f59e5",
      "max_heartbeats": 200000,
      "hard_cap_s": 60,
      "permitted_axioms": ["Classical.choice", "Quot.sound", "propext"],
      "allow_native": false,
      "confirm": "all",
      "confirm_rate": 1,
      "recheck_rate": 0.02
    },
    "binding": "bound",
    "confirm": {"mode": "all", "fully_confirmed": true}
  },
  "check": {
    "items": {
      "rows": 5,
      "accepted": 4,
      "refused": 1,
      "refused_by_code": {
        "row_malformed": 0,
        "row_too_long": 0,
        "id_invalid": 0,
        "id_duplicate": 0,
        "field_missing": 0,
        "field_invalid": 0,
        "field_not_allowed": 0,
        "text_too_long": 0,
        "character_not_allowed": 0,
        "syntax_error": 0,
        "command_not_allowed": 1,
        "attribute_not_allowed": 0,
        "option_not_allowed": 0,
        "declaration_count": 0,
        "name_mismatch": 0,
        "challenge_invalid": 0,
        "too_many_items": 0,
        "set_too_large": 0
      }
    },
    "truncated": false,
    "bytes_read": 708,
    "statuses": {"ok": 4, "refused": 1, "no_result": 0, "disputed": 0},
    "verdicts": {
      "accepted": 1,
      "rejected": 2,
      "incomplete": 0,
      "axioms_refused": 1,
      "statement_mismatch": 0,
      "challenge_error": 0,
      "budget": 0,
      "undetermined": 0,
      "none": 1
    },
    "executions": {"completed": 4, "timeout": 0, "memory_cap": 0, "crashed": 0, "cancelled": 0, "none": 1},
    "counted": {"verified": 1, "unverified": 0, "none": 4},
    "confirmations": {"confirmed": 1, "refused": 0, "disputed": 0, "unavailable": 0, "not_asked": 0, "none": 4},
    "rechecks": {"agree": 4, "disagree": 0, "disputed": 0},
    "sampled": [2, 3, 4],
    "sampled_accepted": [0],
    "shared_exports": [],
    "sample_seed": "20de8ba33b63115e0f6afb9639832b4bd6a4b9dcd89ce3e49ad6eab34324b3c2",
    "assurance": {"complete": 5, "partial": 0, "disputed": 0},
    "axiom_sets": [
      {
        "axioms": ["Classical.choice", "Quot.sound", "propext"],
        "count": 1
      }
    ],
    "heartbeats": {
      "budget": 200000,
      "pool": {"rows": 3, "min": 115, "median": 1204, "p90": 48213, "max": 48213},
      "fresh": {"rows": 1, "min": 121044, "median": 121044, "p90": 121044, "max": 121044}
    },
    "flips": {
      "count": 0,
      "indices": []
    },
    "error_kinds": {
      "unknown_identifier": 0,
      "type_mismatch": 0,
      "unsolved_goals": 0,
      "tactic_failed": 1,
      "syntax": 0,
      "other": 1
    },
    "expected": {"agree": 0, "disagree": 0, "n/a": 5},
    "bytes_moved": {
      "packages": 3712,
      "results": 4981,
      "exports_uploaded": 26800000,
      "exports_downloaded": 20000000
    }
  },
  "replay": null,
  "messages": ["A confirmation judged the returned export against the challenge's export on two machines, at least one of them another than the one that checked the item; it did not elaborate the submitted text again, so it does not show that the export was made from that text."]
}
```

</details>

<details><summary>The integrity document</summary>

<!-- example: integrity -->
```json
{
  "schema": "proof-integrity/1",
  "summary": {
    "copies_made": 16,
    "compared": 6,
    "agreements": 6,
    "disagreements": 0,
    "one_copy": 0,
    "disputes": 0,
    "disputes_resolved": 0,
    "disputed": 0,
    "dispute_causes": {
      "outcomes_differ": 0,
      "precheck_differs": 0,
      "digests_differ": 0,
      "audit_differs": 0,
      "surplus": 0,
      "copies_short": 0,
      "lie_in_package": 0
    },
    "dispute_outcomes": {"resolved": 0, "no_majority": 0, "too_few_copies": 0, "surplus_copies": 0},
    "lies": 0,
    "items_with_lies": 0,
    "execution_failures": {
      "unsupported": 0,
      "timeout": 0,
      "memory_cap": 0,
      "crashed": 0,
      "cancelled": 0,
      "unavailable": 0
    },
    "repairs": 0,
    "repairs_by_reason": {
      "version_mismatch": 0,
      "package_invalid": 0,
      "ticket_invalid": 0,
      "package_too_large": 0,
      "package_hash_mismatch": 0,
      "package_unreadable": 0,
      "package_mismatch": 0,
      "memory_insufficient": 0,
      "disk_insufficient": 0,
      "toolchain_unavailable": 0,
      "profile_unavailable": 0,
      "download_failed": 0,
      "upload_failed": 0,
      "node_refused": 0,
      "cancelled": 0,
      "host_fault": 0,
      "unknown_ticket": 0,
      "duplicate": 0,
      "unreadable": 0,
      "content": 0,
      "surplus": 0,
      "other_package": 0,
      "no_answer": 0
    },
    "no_result": 0,
    "no_result_by_reason": {
      "version_mismatch": 0,
      "package_invalid": 0,
      "ticket_invalid": 0,
      "package_too_large": 0,
      "package_hash_mismatch": 0,
      "package_unreadable": 0,
      "package_mismatch": 0,
      "memory_insufficient": 0,
      "disk_insufficient": 0,
      "toolchain_unavailable": 0,
      "profile_unavailable": 0,
      "download_failed": 0,
      "upload_failed": 0,
      "node_refused": 0,
      "cancelled": 0,
      "host_fault": 0,
      "unknown_ticket": 0,
      "duplicate": 0,
      "unreadable": 0,
      "content": 0,
      "surplus": 0,
      "other_package": 0,
      "no_answer": 0
    },
    "rejected_results": 0,
    "rejected": {
      "unknown_ticket": 0,
      "duplicate": 0,
      "unreadable": 0,
      "content": 0,
      "surplus": 0,
      "other_package": 0
    },
    "node_faults": 0,
    "node_faults_by_code": {
      "version_mismatch": 0,
      "package_invalid": 0,
      "ticket_invalid": 0,
      "package_too_large": 0,
      "package_hash_mismatch": 0,
      "package_unreadable": 0,
      "package_mismatch": 0,
      "memory_insufficient": 0,
      "disk_insufficient": 0,
      "toolchain_unavailable": 0,
      "profile_unavailable": 0,
      "download_failed": 0,
      "upload_failed": 0
    },
    "binding": "bound",
    "results_bound": 7,
    "results_unbound": 0
  },
  "replay": null,
  "fan_outs": [
    {"round": "main", "packages": 1, "copies": 1, "selected": 1, "complete": 1, "unanswered": 0},
    {"round": "repair", "packages": 0, "copies": 2, "selected": 0, "complete": 0, "unanswered": 0},
    {"round": "main", "packages": 1, "copies": 2, "selected": 1, "complete": 1, "unanswered": 0},
    {"round": "dispute", "packages": 0, "copies": 3, "selected": 0, "complete": 0, "unanswered": 0},
    {"round": "main", "packages": 1, "copies": 2, "selected": 1, "complete": 1, "unanswered": 0},
    {"round": "dispute", "packages": 0, "copies": 3, "selected": 0, "complete": 0, "unanswered": 0},
    {"round": "main", "packages": 1, "copies": 2, "selected": 1, "complete": 1, "unanswered": 0},
    {"round": "dispute", "packages": 0, "copies": 3, "selected": 0, "complete": 0, "unanswered": 0},
    {"round": "dispute", "packages": 0, "copies": 3, "selected": 0, "complete": 0, "unanswered": 0}
  ],
  "disputes": [],
  "alarms": []
}
```

</details>

<details><summary>The provenance</summary>

<!-- example: provenance -->
```json
{
  "schema": "proof-provenance/1",
  "controller": "1.0.11",
  "model": "1.1.0",
  "profile": {
    "id": "lean-4.36.0-mathlib-fc4f59e5",
    "lean": "4.36.0",
    "mathlib": "fc4f59e577feb1a4956671bc04ac18aaaf8cd842",
    "asset_sha256": "e8cdabdc9cbedc4143a05a3f0fa89e0eac840cd5ab2f70cce60a4d1537bf24e5",
    "asset_bytes": 474778624,
    "manifest_sha256": "e51aee6f95830d74f1a247f177812caff9813077f5767735f6b67142eacfdf96",
    "reproduced_from_source": true
  },
  "toolchain": {
    "lean": "4.36.0",
    "archives": {
      "win-x64": "8b910f5395fe13b70f2f662831e3fdbd523686e4ec999919927b1c18b505b696",
      "linux-x64": "2b7ab1ed8b92d2e6abfaf41344823b510064dbc9c0260cac73eb496ab2dea6eb",
      "osx-arm64": "49acada8749ad1343eff1224a3d2510ac61ed53363d37b5e738e8c587e7deabd"
    }
  },
  "kernels": [
    {"name": "lean", "version": "4.36.0", "program": "lake comparator"}
  ],
  "options": {
    "profile": "lean-4.36.0-mathlib-fc4f59e5",
    "max_heartbeats": 200000,
    "hard_cap_s": 60,
    "permitted_axioms": ["Classical.choice", "Quot.sound", "propext"],
    "allow_native": false,
    "confirm": "all",
    "confirm_rate": 1,
    "recheck_rate": 0.02
  },
  "inputs": {
    "bytes_read": 708,
    "bytes_read_sha256": "0983988a1be1b112c4c24324aad2b6f7d54c13c5cc736f9bb687bb3307c15bb7",
    "rows": 5
  },
  "sandboxes": ["none"]
}
```

</details>

### The example files

The same examples are files under
[`examples/`](https://github.com/OmnibusCloud/Controllers/tree/main/Proof/OutWit.Controller.AI.Proof/docs/examples),
which the packages carry too; a test holds each file to what the writers write:

| File | What it is |
|---|---|
| [`items.jsonl`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/items.jsonl) | the item set of part 2 |
| [`preflight-check.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/preflight-check.json) | its preflight, as a document of the platform carries it (`proof.checkPreflight@1`) |
| [`results.jsonl`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/results.jsonl) | its results |
| [`report-check.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/report-check.json) | its report |
| [`certificate-pfr.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/certificate-pfr.json) | the certificate of the PFR kit (its main theorem, the export form, the full stage) in short |
| [`profile.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/profile.json) | the check profile, its cache in short |

Values a kit or the profile pins in this repository are theirs: PFR's export (its size, its SHA-256
after decompression, its Lean build, the project's commit, the pre-check's counts but the largest
literal's digits), Lean 4.36.0's release archives, the check profile's asset, Mathlib's commit. The
other digests are the SHA-256 of a label, and the other sizes and times are made for the example.

## 5. Reading a certificate

### The documents of a replay

A replay gives four documents: `certificate`
([`proof-certificate.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/proof-certificate.schema.json),
`proof-certificate/1`), the one a lab can publish; and `report`, `integrity` and `provenance`, of the
schemas of part 4, with their replay members filled and their check members null.
[`certificate-pfr.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/examples/certificate-pfr.json)
is the certificate of the PFR kit (its main theorem, the export form, the full stage), written by the
controller's writer.

| Field | |
|---|---|
| `schema` | `proof-certificate/1` |
| `outcome`, `execution`, `assurance`, `assurance_reasons` | the three outcomes kept apart (below) |
| `refusal` | the input refused before any kernel: `code`, `where`, `message`; null otherwise |
| `claim` | what was claimed: the main theorems, the challenge (its source, its modules, its options, its digests and its export's), the permitted axioms, `allow_native` |
| `dimensions` | the five dimensions (below) |
| `inputs` | the form, the manifest's digest, the export (the blob, its compression, the NDJSON's size and digest, whether the nodes verified them, its first line, the pre-check's counts) or the compiled form |
| `versions` | Lean, Mathlib, the profile (its id, its manifest's digest, how many machines agreed, whether the build server reproduced it from source), the toolchain, the controller and its model package |
| `stages` | `fast` and `full`, each `not_run` or `run` with what it settled; the full stage's verifications with their copies, programs, endings, times, peaks, caps and sandboxes |
| `recheck` | how a reader checks the certificate alone (below) |
| `messages` | fixed sentences (below) |

### Outcome, execution, assurance

- **`outcome`**, the mathematical one: `accepted`, `kernel_rejected`, `statement_mismatch`,
  `axioms_refused`, or `undetermined` (the run did not complete, the input was refused before any
  kernel, a dispute stands, or the stages disagree);
- **`execution`**: `completed` when every required step completed, otherwise the execution of the
  earliest required step that did not, in the pipeline's order (`profile`, `challenge_export`,
  `export_compiled`, `fast`, the pre-check, `compare`, `kernel`): `unsupported`, `timeout`,
  `memory_cap`, `crashed`, `cancelled` or `unavailable`;
- **`assurance`**: `complete`, `partial` with its `assurance_reasons` (`one_kernel`,
  `copies_short`, `unbound`, `fast_only`, `fast_incomplete`), or `disputed`.

| State | Outcome | Assurance |
|---|---|---|
| Full certificate | `accepted` | `complete`: both kernels on two bound copies, `matched`, `standard` or `extended`, `two_kernels`, `two_machines` |
| Partial certificate | `accepted` | `partial`, with its reasons; never to be shown as a full certificate |
| Refusal (the proof failed) | `kernel_rejected`, `statement_mismatch`, `axioms_refused` | `complete` on two bound copies, else `partial` |
| Disputed | `undetermined` | `disputed` |
| Undetermined | `undetermined` | `complete` or `partial`: the input was refused before any kernel (`refusal`), no required verification completed, the stages disagree, or Lean's kernel rejected what nanoda accepted |

**A run that ends early still writes a valid certificate.** A member a step computes is null when
that step never ran or none of its copies completed: no placeholder digest, no exit code a program
did not give, no measurement nobody made. A stage that never started is its `state` alone
(`not_run`); one that started is `run` with what it settled. The members taken from the job's inputs
(the manifest's declarations, the challenge's text and digests, the options) are always there.

### The five dimensions

| Dimension | Words | What it says |
|---|---|---|
| `statement_integrity` | `matched`, `mismatch`, `not_checked` | whether the project's theorems are the challenge's: the matcher (`lake comparator`) and its version, `independent_matchers` (0 in this version), and which verification checked it (`compare`, or the compiled form's `statement_check`) |
| `axiom_integrity` | `standard`, `extended`, `refused`, `not_checked` | whether the closure rests on the standard three axioms only, or on more that the policy permits (each named), or on one outside it; `used` lists them and `native` counts native-evaluation axioms |
| `kernel_verification` | `two_kernels`, `one_kernel`, `rejected`, `disagree`, `not_checked` | which kernels settled what, and on which `scope` (`closure`: the whole closure from the axioms, the full stage; `project`: the project's own modules on top of Mathlib's official build, the fast stage); the kernels by name and version |
| `execution_integrity` | `two_machines`, `one_machine`, `disputed`, `none` | how many machines settled every required verification, the `binding`, the disputes and the lies counted |
| `source_provenance` | `declared` | the project's name, URL and commit and the sources' digest, as the submitter declared them: never checked |

`claim.challenge.source` says who the job says wrote the challenge: `job_owner`, `submitter`, or
`catalogue` (taken verbatim from a catalogue entry, which the claim names). `claim.theorems[].axioms`
is null: the nodes audit the axioms of the whole export in one pass, which keeps no theorem's own
closure; their union is `axiom_integrity.used`. `versions.profile.machines_agreed` is how many machines
made the revision's profile alike in this run; it is 0 for the `check` profile's revision, which the
controller pins and nobody makes in a run.

### Every refusal of a certificate

A refusal is never a rejection: the outcome is `undetermined`, and `refusal.where` names where it
was found.

| Code | Where | |
|---|---|---|
| `meta_invalid` | `precheck` | the export's first line is not `lean4export` of format 3.1.x with the manifest's Lean version and build |
| `index_invalid` | `precheck` | a name, a level or an expression bound out of order or twice, or used before it is bound |
| `entry_duplicate` | `precheck` | an entry repeats an earlier one, or a constant is declared twice |
| `line_too_long` | `precheck` | a line longer than 16 MiB |
| `literal_too_long` | `precheck` | a number literal of more than 100,000 digits |
| `term_too_deep` | `precheck` | a term deeper than 16,384 |
| `json_invalid` | `precheck` | a line that is not one JSON object of the format's kinds, keys and order, or nests too deep |
| `theorem_missing` | `precheck` | a main theorem not declared in the export as a theorem |
| `too_large` | `precheck` | more bytes or lines than an export may have, or a compressed form larger than stated |
| `compression_invalid` | `precheck` | a compressed form that cannot be decompressed to its end |
| `export_size_mismatch` | `precheck` | the export's length after decompression is not the manifest's |
| `export_digest_mismatch` | `precheck` | the export's SHA-256 after decompression is not the manifest's |
| `cap_over_ceiling` | `caps` | a cap computed from the verified artifacts' sizes passes the ceiling |
| `profile_unavailable` | `profile` | Mathlib's cache lacks the revision, two machines did not agree on its profile's manifest, or every machine that tried lacked something of its own: `git` or `curl`, with which a profile is made, or (Windows) a folder for profiles that is not too deep. `refusal.message` says which |
| `challenge_error` | `challenge` | the challenge does not elaborate on the revision's profile |
| `challenge_mismatch` | `challenge` | the copies of the challenge's export differ, and three more did not settle it |
| `compiled_invalid` | `files` | the nodes refused the compiled form's archive before any program read it: a name, an entry or a size outside the rules, a file the manifest does not list or of another digest, a module the library already holds |
| `load_error` | `files` | Lean could not load a compiled file the nodes took |

### The stages

The export form's `fast` is always `not_run`. With `stages: both`, a fast stage that did not complete
leaves an accepted full stage standing, `partial` with `fast_incomplete`; a fast stage that rejected
what the full stage accepted makes the outcome `undetermined`; a fast stage that accepted what the
full stage rejected leaves the rejection standing; in both cases the alarm `stages_disagree` is
raised, both stages are kept as they settled, and a sentence says which. A fast-only certificate
(`stages: fast`) is `partial` with `fast_only`: no kernel replayed the closure from the axioms, and
the fast stage trusts Mathlib's official build of the revision.

### Re-checking a certificate alone

`recheck` is how a reader checks the certificate alone: the configurations the verifications ran
with, the toolchains with their digests, the machine-readable `recipe` and the `commands` derived
from it, and what `compare` took on the fleet's slowest copy (a measurement, not an estimate). The
recipe runs from an empty folder into which the reader puts the project's blob, under the name its
first check of it gives; it needs `git`, `curl`, `tar`, `zstd`, `unzip`, `sha256sum` (`shasum` on
macOS) and a POSIX shell (Git Bash on Windows), and on Linux `bwrap` for Lake's sandbox, and 11-16 GB
of disk. In order it:

1. fetches each toolchain of `toolchains` (the revision's, for the challenge and the compiled files;
   the pinned one, for the comparator and nanoda), checks its digest and unpacks it into
   `lean-<version>`;
2. gets the solution's export: the export form's blob checked, unpacked when it is zstd and checked
   again; the compiled form's archive checked and unpacked to the manifest's files only, each
   checked;
3. checks out Mathlib at the revision in `mathlib4` and gets its official cache with the revision's
   `lake`;
4. for the compiled form, exports the files with the revision's `leanexport` as a node does, and
   checks the export against the certificate's digest;
5. writes each module of the challenge under its name, checks it, elaborates the modules in order
   with the challenge's options and thread stack (the challenge's folder on the search path after
   Mathlib's), exports the last into `challenge.ndjson` and checks it;
6. writes `comparator.json` and `nanoda_config.json` as the verifications ran with them, and runs
   `lake comparator` and `nanoda_bin` of the pinned toolchain, each of which should end as the
   certificate's verification did.

Each step names its program and version, its arguments one an entry, the digests it reads and its
resources, and in members of its own what it needs beside them: `platforms` where a platform needs
another archive, flag or program (the comparator runs with `--inadvisably-no-sandbox` on Windows and
macOS), `folder`, `environment`, `output` (the file its standard output goes to; a file written from
the certificate is `printf`'s output), `checks` (the files it holds to their digests) and
`verification` (`compare` or `kernel` for the step that repeats it). Each line of `commands` is its
step for a POSIX shell, run from the reader's folder as printed: every value that is not a plain word
between single quotes, a step's folder in a subshell, a step for some platforms inside a `case` on
`uname`. The commands run Lean on files the reader did not make: run them in a virtual machine or a
container that can be lost, as the certificate's `warning` says. A fast-only certificate, and one
whose `compare` did not complete, has no recipe.

### The messages

`messages` are fixed sentences, each when it applies: always that the source is declared; then one
for each reason, one for each required verification no machine of the group could hold (every copy,
in both rounds, refused for want of memory: the verification is `unavailable`, and the sentence names
it and, in GiB, the memory cap its packages ran under or, where they had none, the memory its work
needs of a machine), one for native-evaluation axioms, one when the challenge defines notation of its
own (`The challenge defines notation of its own: read its statements with it.`), and one for each
alarm the certificate states.

### What the user can do with a certificate

| A certificate says | What the user can do |
|---|---|
| `refusal` with a code of `precheck` | export again with the toolchain's `leanexport` as the manifest says (no `--export-mdata`), and check the manifest's digests and sizes |
| `cap_over_ceiling` | nothing in the options: the export is past what this version holds |
| `profile_unavailable` | a revision Mathlib's cache no longer serves, or machines that made different profiles: run again; report a repeat. Where the message says that the store's folder is too deep: a shorter "Activity temp folder" in the client's settings on the group's Windows machines. Where it says that git is not on this machine: `git` on the group's Linux machines, or Apple's developer tools on its macOS ones (a Windows machine fetches its own) |
| `challenge_error` | fix the challenge: it does not elaborate on the revision's profile |
| `compiled_invalid`, `load_error` | build again with the manifest's Lean, and list every file of the archive with its digest |
| `statement_mismatch` | the project's theorem is not the challenge's: read the challenge and the project's statement |
| `axioms_refused` | read `axiom_integrity.used`: widen `permitted_axioms` if the job owner trusts the axiom |
| `kernel_rejected` | the proof terms do not check |
| `partial` with `one_kernel` | the second kernel did not complete: read its verification's ending; raise `memory_cap_mb` or `wall_cap_min`, or accept Proof on a machine with the memory the sentence names |
| `partial` with `copies_short` | a verification rests on one machine: accept Proof on more machines of the group, and run again |
| `partial` with `unbound` | the server's Grid is older than 1.4.0: ask its admin |
| execution `unavailable` | a required step never ran: no machine took it or could hold it (a sentence then names the memory), or its toolchain or profile could not be had. `node_faults` in the integrity document counts why: with `disk_insufficient`, about 14 GB of free disk on two machines of the group make a revision's profile |
| execution `timeout` or `memory_cap` | raise `wall_cap_min` or `memory_cap_mb` within their ceilings |
| `disputed` | run again, and report it: machines answered otherwise |

## 6. When a run is alarming

The integrity document lists in `alarms` what a person must look at, in this order, and an
application shows each loudly:

| Alarm | When | What a person does |
|---|---|---|
| `lies` | a completed copy answered against the settled answer | trust the settled answers, which outvoted it, and read the integrity document's `disputes` for the rows or verifications it touched; the group's admin decides whether the group still trusts its machines (Proof is accepted per machine). Where it is a rejection, run the `partial` rows again with `recheck_rate: 1` |
| `disputed` | a dispute stands | the disputed rows or the certificate have no answer: run them again, and report it if it repeats |
| `kernels_disagree` | two kernels disagree on an export that passed the pre-check | report it, with the certificate: a kernel bug, or an input the pre-check should refuse. Where Lean's kernel rejects what nanoda accepts the outcome is `undetermined`, neither an acceptance nor a rejection; where nanoda rejects what Lean's kernel accepts it is `kernel_rejected` |
| `stages_disagree` | the fast stage and the full stage settled opposite answers | report it; the full stage's rejection stands, an acceptance beside a fast rejection is `undetermined`; run `stages: full` |
| `profile_disagree`, `challenge_export_disagree` | two machines made a profile, or a challenge's export, that differ | read `lies` beside it: a check whose three more machines settled the challenge counts the other export as a lie, and its rows stand; where nothing settled it, the rows of that challenge are `unverified`, or the certificate is `undetermined`: run again, and report it if it repeats, since honest machines make the same bytes |
| `cap_on_passed_export` | a verification hit a cap or crashed on an export that passed the pre-check | raise `memory_cap_mb` or `wall_cap_min` within their ceilings, or accept Proof on machines with more memory; report a crash |
| `machines_below_two` | a required verification settled on fewer than two machines | accept Proof on more machines of the group, so that two can take each package, and run again; nothing it settled stands on two machines |
| `not_bound` | the platform did not say which package each result came back for | the server's Grid is older than 1.4.0: nothing rests on two machines; ask the server's admin, and never show such a run as verified |
| `accepted_confirmation_refused` | a check row is accepted and its confirmation refused | the row is not `verified`: read its confirmation's `code` and the item's text; the export does not prove the challenge under the policy |
| `counts_mismatch` | the report does not count the rows or the verifications it was written from | report it: a fault of the controller; count from the results, not the report |
| `statement_checks_disagree` | compiled form: the statement check without a kernel and `compare` settled differently on one export, or the copies that made the same export differed on the check | report it; `compare`'s answer is the certificate's |

Worth showing and no alarm: flips, copies without a sandbox (trusted machines), a refusal of the
pre-check (it did its work), a compiled form's fast stage that trusts Mathlib's build, a partial
certificate whose second kernel had no machine with its cap free, and rows on one machine's word.

## 7. What is promised

### The versions of the documents

Each document names its format in its `schema` field: `proof-certificate/1`, `proof-report/1`,
`proof-integrity/1`, `proof-provenance/1`, `proof-profile/1` and `proof-capabilities/1`; the rows of
the results are those of the report they came with (`proof-results/1`). Every schema is closed: no
field beside the ones it lists, and every list of words an enum. Under one name nothing is added,
removed or renamed, and no word is added to a list: a document that changes any of them is written
under the next name (`/2`); a schema's descriptions alone may be made clearer under the same name. An
application reads the `schema` field first and says plainly when it meets a name it does not know.
The schemas' `$id` is a name, not an address: the files are under `docs/` in the repository and in
the packages. The job document types keep their members under their ids, and a type whose members
change is published under the next major (`@2`). `confirmation.scope` has a second word, `source`,
that this version never writes: it is defined now so that a later policy that elaborates a candidate
again needs no `/2`.

### Copies need Grid 1.4.0

Two answers count as two machines only when the platform told the server that they came back for two
tasks of one package in one fan-out: Grid 1.4.0 and later tells it, and the controller's manifest
names Grid 1.4.0 as the scripts' dependency. On a server whose Grid tells nothing, a run still
completes and settles its copies, but no answer rests on two machines: no row is `complete` or
`verified`, no copy is counted as a lie, the documents say `binding: unbound` (`mixed` when some
results were told and some not, `none` when no result came back), and the integrity document raises
`not_bound` and `machines_below_two`. Nothing says before a run which Grid the server has: an
application reads `binding` after it, expects `bound`, and shows anything else as a weaker guarantee.

### Determinism

A `check` verdict is a function of the item's text, its `open` entries, the options and the profile:
the same on every honest machine, but for heartbeats within a few counts, a flip at the budget's
edge, and an item near its hard cap, which is seconds and so depends on the machine's speed. An
accepted item's export is the same bytes on every platform, and so is a challenge's export. A
replay's verifications read one export and end the same on every honest machine, within their caps.
Not an input: the machine's platform, how many processes it ran at once, which machines and how
many, the ticket. So two runs whose provenance agrees give the same verdicts, digests and outcomes,
but where a cap of time or memory decided.

## 8. What a WitLab module consumes

A WitLab module of Proof is the platform's owner's; this part states what the controller gives it.

### The scripts and their parameters

The six scripts of part 2, by name, with the parameters of *The scripts*. Inputs go up as blobs: the
item set; the manifest, the challenge and the project. Options go as job documents
(`proof.checkOptions@1`, `proof.replayOptions@1`), camel-case members, each refused when the options
do not have it. A module that offers fewer options leaves the others out and gets their defaults. The
preflights cost an upload and nothing on a machine: a form calls `ProofPreflight` or
`ProofReplayPreflight` before it offers to run, shows `OptionProblems`, `ManifestProblems`,
`Refusals` and `ChallengeRefusals`, and offers the run only when `Runnable` is true.
`ProofRuntimeDiagnostics` fills the module's start page (versions, the profile, the limits, the
words); `ProofPrepareProfile` is an admin's button.

### The documents and their schemas

A module reads the documents of part 4 and part 5 by their schemas under the controller's `docs/`,
and what a lab writes by the model package's `docs/`; the job documents by the vocabulary under the
model package's `documents/`. It reads each document's `schema` first and refuses a name it does not
know. For a metric it reads `counted`, never `verdict`; for a certificate the three outcomes apart,
and `assurance` before it shows `accepted` as a full certificate. It can offer "download the
certificate" and "re-check it yourself" with the `commands`, and their `warning` beside them.

### The progress

The platform's job progress, 0 to 1, and the text of the activity that reported last (*Progress*):
the module shows the text as it is and parses neither. When the job ends it reads the documents; the
job's error, when it failed, is one of the sentences of *How a job ends*, shown as it is.

### The words to show

Every word a document is written with is in the capabilities document's `words`, by list, but for the
few its section names (*The capabilities document*), which the schemas hold; a module
gives each its own words for people, and a word it meets that it has no words for is shown as it is.
Shown as they are, and loudly where this page says so:

- the capabilities' `trusted_machines`, wherever a user accepts Proof or starts a run;
- one sentence that a confirmation judges the returned export, not its making from the text (the
  report's `messages` carry it);
- the integrity document's `alarms`, each with what a person does (part 6);
- a certificate's `messages`, its `assurance_reasons` and its `refusal`, and its `recheck.warning`
  beside the commands;
- the preflights' `Messages`, `OptionProblems`, `ManifestProblems` and the refusals' `Reason`.

Never shown, because no document has it: which machine did what. Machines are counts.
