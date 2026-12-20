# proof-live

The live client of the Proof controller: a small console that drives the controller's bundled
scripts on a real server through the public SDK (`OutWit.Cloud.SDK`), the way a lab's application
does, and holds what they give to everything it can be held to without the server. A developer
tool: it is never packed or published.

| Verb | Script | What it does |
|---|---|---|
| `diagnostics` | `ProofRuntimeDiagnostics` | prints what the server's controller carries; holds the capabilities document to its schema |
| `prepare` | `ProofPrepareProfile` | prepares the profile on the machines that accepted Proof; prints one line an answer: what is held, what was fetched, the seconds, the degree, the fault; no machine is named |
| `preflight` | `ProofPreflight` | uploads an item set; prints what it comes to; with `--out`, saves it for `expect` |
| `run` | `ProofRun` | uploads an item set, waits with the job's progress, downloads the four documents, holds them, prints the summary |
| `replay-preflight` | `ProofReplayPreflight` | uploads a manifest, a challenge and a project; prints what they come to; with `--out`, saves it for `expect` |
| `replay` | `ProofReplay` | the same uploads; waits, downloads the certificate, the report, the integrity document and the provenance, holds them, prints the outcomes and the dimensions |
| `fetch` | (either) | the documents of a run or a replay submitted earlier, by its job's id |
| `expect` | none | a folder `run`, `replay`, `fetch` or a preflight wrote, against a kit's `EXPECTED.json`: verdict for verdict, outcome for outcome |

## Build

```
dotnet build -c Release
bin/Release/net10.0/proof-live --help
```

The schemas of the controller's documents (`../OutWit.Controller.AI.Proof/docs/proof-*.schema.json`)
are copied beside the tool, into `docs/`, by the build: a document is held to the schema the
controller publishes, not to a copy of the tool's own.

## Environment

| Variable | |
|---|---|
| `WITAI_PROOF_LIVE_SERVER` | the server's URL |
| `WITAI_PROOF_LIVE_IDENTITY` | the identity server's URL |
| `WITAI_VERIFY_LIVE_KEY` | a `wit_sk_` application key: the variable the other live tools read too |
| `WITAI_PROOF_LIVE_NAMES` | may be unset: the fleet's machine names and node ids, parted by commas |

None of the first three has a default; the tool names the ones that are not set. The key goes to
the SDK and nowhere else: it is never printed or written, and it goes only to an `https://`
address, or to `http://` on this machine for a local test. Any other address is refused by the
variable's name, before a connection is made.

## What no line and no document may hold

Every document a job gives, and every line the tool prints, is held to one rule: no machine's name,
no node's id and no path of a machine. A node's id is a GUID, and no document holds one; the names
are those `WITAI_PROOF_LIVE_NAMES` lists and this machine's own, each as a whole word in any case; a
path is any platform's absolute path, by the rule the controller's writers hold their messages to.
The job owner's Lean text a certificate gives back (`claim.challenge.modules[].text`) is held to the
names and the ids, not to the paths: its slashes are Lean's.

- In a document, a finding is printed loudly with its file, its line and its JSON path, and never
  the value (`!!! LEAK: results.jsonl line 3 $.message: holds a path of a machine`).
- A line the tool was to print that holds one is not printed: a loud line says what kind of thing it
  held.
- Either makes the run alarming (exit 3).

What the tool prints of its own (the ids of the jobs and the blobs it made, the files and folders
it was given) is allowed. Of an input file only its name is printed.

## The verbs

### diagnostics

```
proof-live diagnostics [--out <folder>]
```

The controller's version and platform, the toolchains and profiles the server's process holds, its
memory, disk, sandbox and degree; then the capabilities document, held to
`proof-capabilities.schema.json` and to the rule above, and printed in short (the profile, the
kernels, the ceilings, the platforms, the pool in totals). `--out` saves it as `capabilities.json`.

### prepare

```
proof-live prepare [--profile <id>]
```

`ProofPrepareProfile` plans one preparation for each machine that can take it, and each answers
anonymously. One line an answer: `profile`, `toolchain` or `none` held, the MiB fetched, the seconds,
the Lean processes of a check the machine runs at once and why, the steps, and the fault when there
is one; then the answers counted by what they hold and by fault. Exit 1 when an answer holds
neither the profile nor the toolchain, or no answer came.

### preflight, replay-preflight

```
proof-live preflight <items.jsonl> [check options] [--out <folder>]
proof-live replay-preflight <manifest.json> <challenge.json> <project> [replay options] [--out <folder>]
```

What the controller's preflight says, nothing sent to a machine: for an item set, whether a run
would start, the rows taken and refused (by code, and the first refusals with their row, field,
line, construct and reason), the challenges, the options as the controller resolves and checks
them, the nominal bound and the packages; for a submission, whether a replay would start, the
form, the stages, the manifest's problems, the project's blob against the manifest, the export's
first line, the challenge's refusals, the theorems, the policy, the profile and every cap. Exit 1
when a run would not start. With `--out` the preflight is saved as `preflight.json`
(`proof-live-preflight/1`: the job document's value, members in camel case) for `expect`.

### run, replay

```
proof-live run <items.jsonl> [check options] [--out <folder>]
proof-live replay <manifest.json> <challenge.json> <project> [replay options] [--out <folder>]
```

| Check option | Document name | Replay option | Document name |
|---|---|---|---|
| `--profile <id>` | `profile` | `--stages full\|fast\|both` | `stages` |
| `--max-heartbeats N` | `max_heartbeats` | `--axioms a,b\|none` | `permitted_axioms` |
| `--hard-cap S` | `hard_cap_s` | `--allow-native` | `allow_native` |
| `--axioms a,b\|none` | `permitted_axioms` | `--memory-cap MB` | `memory_cap_mb` |
| `--allow-native` | `allow_native` | `--wall-cap MIN` | `wall_cap_min` |
| `--confirm all\|sample` | `confirm` | | |
| `--confirm-rate R` | `confirm_rate` | | |
| `--recheck-rate R` | `recheck_rate` | | |

An option not given is the controller's default. Options out of the controller's ranges, and a
folder that cannot be written or already holds a run's documents, are refused before anything is
sent (`proof-run-` or `proof-replay-` and the time, when `--out` is not given). The inputs are
uploaded as blobs, the script is submitted (its job's id is printed), the job's progress is printed
while it runs, and once it has ended its four documents are downloaded before anything else is
done. Then they are held:

1. each to its schema (`results.jsonl` row by row);
2. the four to each other by the controller's own validator (`ProofDocumentsValidator` of the
   model package: the report counts the rows, no acceptance is verified without a confirmation,
   `counted` follows from the verdict, the alarms follow from the rows, the samples are the
   seed's, a certificate claims two kernels only when nanoda settled acceptance, ...);
3. every value to the rule above.

The summary of a run: the options, the items taken and refused, the statuses, verdicts and
executions, what a metric counts (`verified`, `unverified`, `none`), the confirmations and the
re-checks, the assurance, the labels, the flips, the copies, disputes, lies, repairs and refused
results, the binding, the alarms, and the first rows that are no settled answer. The summary of a
replay: the outcome, the execution, the assurance with its reasons, the refusal, the five
dimensions, the stages with each verification of the full stage, the copies of each step, the
certificate's sentences and the alarms. A line that starts with `!!!` is one a lab must not miss.
The alarms of the integrity document, a disputed row or one without a result, a verdict against
the item's label, and a disputed certificate make the run alarming (exit 3).

When the tool cannot finish its part after the submit (Ctrl+C, a status unread for ten minutes, a
download that failed), the job goes on on the server, and the tool says so with the line that
fetches its documents: `proof-live fetch <job id> --out <folder>`.

### fetch

```
proof-live fetch <job id> [--out <folder>]
```

A job of `ProofRun` or of `ProofReplay` submitted earlier: waited for while it runs, then its
documents downloaded, held and summarised as `run` and `replay` do (`proof-fetch-` and the head
of the id, when `--out` is not given). A job of another script is refused.

### expect

```
proof-live expect <folder> <EXPECTED.json>
```

A folder against a kit, with nothing but the folder. A run's or a replay's documents are first
held and summarised as `run` holds them; then each expectation is compared, and every difference
is printed with its place. `EXPECTED.json` is `proof-live-expected/1`; every member but `schema`
and `kind` may be left out, and is then not compared; a member the file does not know is refused.

| Member | Kind | What must hold |
|---|---|---|
| `kind` | | `check`, `replay`, `preflight-check` or `preflight-replay` |
| `rows` | check | the rows of the results in all |
| `items` | check | by item id, the word its row comes to: a word, a list of the words it may be, or `{"outcome": ..., "counted": ...}`; every row must be one of them and every item must have a row |
| `accepted_counted` | check | what every accepted row counts (`verified`, `unverified`) |
| `alarms` | check, replay | the alarms of the integrity document, exactly |
| `certificate` | replay | `outcome`, `execution`, `assurance`, `refusal` (its code, or null), `statement_integrity`, `axiom_integrity`, `kernel_verification`, `execution_integrity`, `binding` |
| `preflight` | preflight | `runnable`; `refusals` (an item set's: the code by item id, exactly); `challenge_refusals` (a submission's: the codes in order); `option_problems` (how many) |

The word of a row: the verdict of a settled answer whose program completed (`accepted`,
`rejected`, `budget`, ...); the execution of one that did not (`timeout`, `memory_cap`,
`crashed`); `refused:` and the code of a refused row (`refused:command_not_allowed`); the status of
a row without a settled answer (`no_result`, `disputed`).

Exit 4 on any difference; else 1 when the documents do not hold, 3 when they name a machine or
raise an alarm the kit does not state, 0 when everything is as the kit expects.

## Exit codes

| Code | |
|---|---|
| 0 | done, and everything held |
| 1 | the work was done and did not hold: a job did not complete; a document did not come, does not hold to its schema or does not agree with the others; a preflight says a run would not start; a preparation left a machine without the profile |
| 2 | the command line, an input, the folder or the environment is wrong; nothing was sent |
| 3 | a run completed and its documents hold, and it reports something alarming, or a document or a line names a machine, a node or a path |
| 4 | the folder differs from the kit (`expect`) |
| 5 | stopped by Ctrl+C; the tool said what it stopped and, for a job, that it goes on on the server and how to fetch it |
| 6 | the tool could not finish: the connection, the server or this machine failed; what is left on the server is said |

## Tests

```
dotnet test Tests/OutWit.Controller.AI.Proof.Live.Tests.csproj
```

They need no server: the command line and the environment; the rule of what no line and no
document may hold, and the guard that holds every printed line to it; the schema check against the
controller's own schemas, keyword by keyword; the folder check with the controller's validator on
the documents of two real runs on the build server (`Tests/Fixtures`: a check run of nine golden
items, and a replay of a small project of core Lean, its documents written compactly again) and on
copies of them changed to break one rule each; the expectations of a kit; and the verbs driven
through a server in memory. The workflow "AI Proof live" runs them on Windows, Linux and macOS.
