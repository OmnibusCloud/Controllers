# Smt: what the controller can do

A reference for building on the Smt controller: what goes into a run and what comes out, what
is checked and what is not, and where the edges are. An application starts from
[application.md](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/application.md): the call through the SDK, the options, the preflight, every word
of the documents explained, what makes a run alarming, examples written by the code. The
[README](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/README.md) explains how things work inside; the schemas beside this page are the
contract of the documents.

Version described: **Smt 1.0.1** (with Smt.Model 1.0.0 and Smt.Scripts 1.0.1). It is 1.0.0, the first
release (on nuget.org), with one fix of a node's memory (section 9); what an application sends and gets
is the same, and the documents name the controller version 1.0.1. A job runs on one controller version, so
the server and the nodes move together. 1.0.1 is not on nuget.org or on the live network yet. The scripts of
Smt.Scripts 1.0.1 are the ones of 1.0.0, unchanged.

## Contents

1. What Smt is for
2. At a glance
3. Calling Smt from an application
4. The problem set
5. What comes back
6. What a run checks, and what it does not claim
7. Limits
8. Scale and delivery
9. Known limits

## 1. What Smt is for

Solving many SMT problems (SMT-LIB 2.6, a declarative subset) on anonymous machines with every
answer reproducible: the solver is a pinned Z3 built for WebAssembly and run in the controller's
own sandbox, under budgets that are counts and not clocks, so the same problem under the same
options gives the same verdict, the same model and the same cost on every node. That is what lets
copies of a problem solved on different machines be compared to the byte, and what lets a lab
re-run a row and get the row.

Three queries: `check` (is the problem satisfiable, by which model or which values), `enumerate`
(the models told apart by a projection, up to a number, with a word on whether there are more),
`prove` (does a goal follow from the problem: proved, or a counterexample).

## 2. At a glance

| | |
|---|---|
| Solver | Z3 5.4.1 for `wasm32-wasip1`, single-threaded; profile `z3-5.4.1`; the module's SHA-256 is pinned and checked before it is compiled |
| Platforms of the nodes | Windows x64, Linux x64, macOS arm64 |
| Machines of the nodes | 8 GB of memory at least (7,680 MiB as a node reports it: a machine sold as 8 GB reports a little less than 8,192 MiB): the planner sends no package to a smaller one |
| Budget of a problem | the solver's resource limit of a check (150,000,000 by default) and the hard cap as fuel (60 s of a reference machine by default, at 5,000,000,000 units a second): counts, the same on every node |
| Copies | a share of the packages (the sampling rate, 0.05 by default) is solved on two machines; a problem whose package lost one of its two copies, or that has no answer, goes out again to two machines; a dispute on three more. Two answers are two machines only when the platform says they came back for two tasks of one fan-out (Grid 1.4.0 and later) |
| Checks | every `sat` model is evaluated against the problem on the server, by code that shares nothing with the solver |
| Documents | results (JSON lines), report, provenance, integrity (JSON), each with a schema |
| Machines | no document names one: a row says how many machines answered and whether they agreed |

## 3. Calling Smt from an application

### The scripts

| Script | Arguments | What it gives |
|---|---|---|
| `SmtRun` | `Blob:problems`, `SmtOptions:opts` | the blobs `results`, `report`, `provenance`, `integrity` |
| `SmtPreflight` | `Blob:problems`, `SmtOptions:opts` | `result`: an `SmtPreflight`; nothing is sent to a node |
| `SmtRuntimeDiagnostics` | none | `result`: an `SmtRuntimeDiagnostics`; `capabilities`: a JSON blob (the profile, the defaults and ceilings, the words of the documents of a run, the least memory of a node's machine, the pool as totals) |

The problem set and every document travel as blobs; the job's variables carry references and a
few numbers.

### The options (`SmtOptionsData`)

`profile`, `query`, `max_models`, `seed`, `rlimit`, `hard_cap_s`, `memory_mb` and `sampling_rate`:
their table, with the least value of each, what 0 means, the default, the greatest and the
sentence each is refused with, is [application.md, *The options*](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/application.md#the-options).
An application that is not .NET sends them in a request document, as a document of the type
`smt.options@1`, and reads the preflight and the diagnostics as documents of `smt.preflight@1` and
`smt.diagnostics@1` ([application.md, *The request as a document*](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/application.md#the-request-as-a-document)).

A run whose options are out of range, or name a profile the controller does not have, is
refused before anything is sent. The documents state every option as the number the run used,
never the word "default".

The sampling rate is a share of the packages, not of the problems, rounded up to a whole
package: any rate above 0 solves one package twice at least, so a small set has more of its
problems twice than the rate says, and a set of one package (up to a package's size) is solved
twice whole. Two copies need two machines: on a pool of one, nothing is solved twice and the
documents say the sampling came out `short`.

### Before a run

`SmtPreflight` reads the set as a run reads it and says: the rows, taken and refused (by code, the
first 100 refusals in full: the line, the id, the command, the code and a reason that never
carries the problem's text), the taken problems by logic, by query and by expected verdict, the
commands the sanitizer left out, the licences, the SHA-256 of the set, what is wrong with the
options (one sentence an option, by name; the set is still read), the budget of a problem as
numbers, the memory a node needs for one session, the upper bound of the work (the taken problems
times the hard cap, in seconds of the reference machine), and the packages a run would make. No
duration is estimated: how long an SMT problem takes cannot be told from its text.

## 4. The problem set

JSON lines, one problem a line ([`smt-problems.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt.Model/docs/smt-problems.schema.json)
of the model package): `id`, `smt2`, and the fields of the row's query (`values` for a check,
`project` and `max_models` for an enumeration, `goal` for a proof), `expected` and `tags`. The
reader, the sanitizer and their refusal codes are the model package's
([README](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt.Model/README.md)): the same code reads a set in an
application, on the server and on the node. A refused row costs nothing and has its row in the
results. A set has at most 1,000,000 rows and 4 GiB, every byte counted (blank lines and line
ends among them): the row past the first and the line past the second are refused once
(`too_many_problems`, `set_too_large`), and the run goes on with the rows before them.

An enumeration tells the solver a found model's values back to rule the model out. The pinned
solver takes back every value but the elements of a sort a problem only declares
(`declare-sort`), which it names itself inside one model (`U!val!0`). A row projected on a
constant whose values hold such an element (the sort itself, or an array, a sequence or a
datatype over it) is taken like any other, and its enumeration ends at the first model that
holds one: an answer with the models it found, `complete` false, for the reason `other`.

## 5. What comes back

Every word the documents below say is listed in the capabilities document, from the lists the
controller writes them with: under `results` the words of a row (the statuses; the codes of a
refused row, of a crash, of a problem without a result and of a dispute that stands; the
verdicts, the reasons, the proofs, the expected verdicts and the agreement with them, the
evaluator's classes and reasons, how an answer was settled, the codes of a package a node could
not work on), under `run` those of the report and the integrity document (the sampling, the
binding, the rounds, the reasons of a repair, why a result was refused, the causes and the
outcomes of a dispute, the budgets of the long tail). A legend or a filter built from them meets
no word it does not list; the empty word is the documents' own for "none" where a schema allows it.

### The results ([`smt-results.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/smt-results.schema.json))

One JSON line a row of the set, in the set's order, refused rows included.

| Field | |
|---|---|
| `index`, `id`, `query`, `logic` | the row; `query` and `logic` for a taken problem only |
| `status`, `code`, `message` | `ok`, `refused` (by the set or the server's sanitizer), `input_error`, `output_exceeded`, `engine_crash`, or the server's `no_result` (no node answered, after the repair round either; `code` says what the nodes said last, `node_refused` when every node refused the problem) and `disputed` (copies disagreed and three more did not settle it; `code` is the dispute's outcome) |
| `verdict`, `reason` | `sat`, `unsat`, `unknown` (with `rlimit`, `fuel`, `memout`, `incomplete` or `other`), `none`. An enumeration that is neither complete nor at its number of models has the reason it stopped for, beside `sat` when it found a model; `other` there also says that the solver did not take a found model's values back (see "Known limits") |
| `expected`, `expected_agreement` | the verdict the row or the problem's `:status` expects, and `agree`, `disagree` or `n/a` |
| `count`, `complete`, `limit_reached`, `models` | an enumeration: the models found, whether the count is exact, whether the number asked for was reached, and each model with the values of the projected constants |
| `proof` | a proof: `proved` or `counterexample` |
| `model`, `values` | a check's model and the values it asked for; a proof's counterexample |
| `model_truncated` | the texts above are the solver's own and are shown up to 65,536 bytes (64 KiB) of UTF-8 a row, whole texts only; past that they are null and this is true. The full models stay in the run's ledger, the blob the job's variable `ledger` names, in a format of the controller's own |
| `validation`, `validation_reason`, `validation_detail` | what the server's evaluator said of every model and of the values that came with it: `validated`, `partial` (with the reason: the evaluator's, `output_exceeded`, or `budget_package` when the row's result package had used up what the server spends on one package), `failed` (`assertion_false` with the assertion, or `value_mismatch` with the value), or `none` when there is no model |
| `copies`, `agreed`, `settled_by` | how many answers the problem was ruled on, whether all gave one digest, and how the answer was settled: `one_copy` (it rests on one machine), `copies` (two machines of one fan-out at least: two answers the platform said came back for two tasks of the problem's package), `dispute`, `agreement` |
| `digest`, `stats` | the digest of the settled row (the same on every honest machine), its resource count, fuel and checks |
| `tags` | passed through |

### The report ([`smt-report.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/smt-report.schema.json))

What the run ran with in short (profile, module SHA-256, controller version, sampling rate and
whether it was met, whether the platform said which package each result came back for
(`binding`), the options as numbers); the set as it was read (rows, taken, refused by code,
by logic, by query); the rows by status; the verdicts; the unknowns by reason; the agreement with
the expected verdicts; the evaluator's classes, by logic, and the partial ones by reason; the
copies (problems answered by two machines or more, how many agreed, the disputes and how they
ended, the answers by how they were settled); the problems answered `unsat` by one machine only,
by index (`unsat_one_copy`), and the enumerations that found models and say there is no other by
one machine only (`complete_one_copy`); the long tail (every problem with a settled row, the most fuel first, with what stopped
it and the budget); the attribution from the problems' `:source` and `:license`; and for a run
with enumerations, the problems with exactly one model (kept; those of them on one machine's word
in `kept_one_copy`) and those with two or more (dropped).

### The integrity document ([`smt-integrity.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/smt-integrity.schema.json))

Counts only, and records by problem index: the answers taken, the problems compared and how they
compared, the problems that rest on one machine (and of them the `unsat` ones and the complete
enumerations that found models), the disputes by
cause and by outcome, the answers a lie was found in and the problems they are of, the models the
evaluator called failed, **the problems on which the machines agree and the evaluator does not,
each by its index**, the repairs and why, the problems left without a result and why, the result
packages refused by reason, the packages nodes said they could not work on by code, what every
fan-out was asked for and what came back, and how many results came back bound and unbound, with
the run's `binding` (`bound`, `unbound`, `mixed`, or `none` when no result came back).

### The provenance ([`smt-provenance.schema.json`](https://github.com/OmnibusCloud/Controllers/blob/main/Smt/OutWit.Controller.AI.Smt/docs/smt-provenance.schema.json))

The profile and the module's SHA-256 and size, the engine's version and the SHA-256 of its native
library for each platform, the controller's version and its model package's, the options as
resolved, the sampling rate, and the problem set's SHA-256, size and rows.

## 6. What a run checks, and what it does not claim

What holds:

- **Every `sat` is checked.** Each model of an answer that says `sat` is evaluated against the
  problem as the server's own sanitizer takes it: a check's model, every model of an enumeration,
  the counterexample of a proof against the problem and the negated goal. `validated` means every
  assertion is true under the model: the problem is satisfiable whoever said so.
- **The values asked are checked against the model.** The server knows the terms a row asked the
  values of, and takes no machine's word for them. A machine's answer must hold as many values as
  terms were asked, each of its term, and each value must be the value the term has under the
  row's model (the projected constants of an enumeration under each of its models). A value that
  is another fails the row (`value_mismatch`, with the value's place among those asked) and sends
  the problem to three more machines; values that are not those asked leave it `partial`
  (`unreadable_values`). A model is checked by its own text: a value never mends a model that
  breaks the problem.
- **Copies are compared by digest.** A row's digest covers every value but the wall time, the
  platform, the controller version and the ticket; two honest machines give the same digest.
  Copies that differ go to three more machines, and the answer is the digest two of them at least
  give, with no tie.
- **A failed model, or a failed value, accuses nobody by itself.** It sends the problem to three
  more machines. A copy is a lie only when it differs from the settled answer of the others. When
  the machines agree and the evaluator still says `failed`, the row says so
  (`settled_by: agreement`) and the integrity document lists the problem; no machine is taken for
  a liar.
- **A node's word is a claim.** A result is taken only under a ticket its round gave out, as an
  answer to a problem of its package, from this controller version, and only as a row a session
  of the controller could have written: its words and its counts together as a session's outcome
  has them (a verdict only where a session claims one, a `sat` with its model, the code of its
  status and no other word), its numbers within the envelope of the run's options (fuel, memory,
  checks), its texts within what a session writes, and a digest of its own; anything else fails
  its package and is counted. A result the platform says came back for a task of another package
  than the one its ticket names (a node that answered one of its packages twice, in place of
  another) is refused (`rejected.other_package`), and the package it came back for goes out again
  as a package without an answer. A package a node could not work on, and a problem whose session a
  node could not end, go out once more, to two machines.
- **A node's refusal is no answer.** A node refuses a problem only for what the server has
  already checked with the same code before it made the package (the sanitizer took the text and
  gave its hash, the options and the terms beside the problem were held to their rules), so an
  honest node never refuses a problem the server took. A refusal goes out once more like a
  problem without an answer (`repairs_by_reason.node_refused`, or `copies_short` beside an answer
  of a package asked for twice); a problem every node refused has no result, with the code
  `node_refused`.
- **The sampling asked for is restored.** A problem of a package asked for twice that came back
  with one answer (the other copy refused by its node, refused by the server, or a fault of the
  node) goes out again to two machines, and the integrity document counts it as `copies_short`.
  The run's `sampling` is `as_asked` when every such problem ends with two answers of one fan-out,
  and `short` when the repair pair lost a copy again.
- **No machine is named.** The documents name no machine, no user, no folder and no ticket. Nor
  does what a finished run leaves in its job: the variables that held what the fan-outs returned
  (`solved`, `repaired`, `settled`: the results in the order the platform kept them, one node's
  after another's, each with its package's ticket) are emptied once the documents are written,
  and a node writes no wall time into a row (its `WallMs` is 0). What stays is the packages the
  run gave out, in the run's own order, the four documents and the ledger.

What it does not claim:

- **`unsat` and `unknown` rest on the copies.** Nothing beyond the copies vouches for them; a
  problem whose package was not sampled rests on one machine, and the report lists every `unsat`
  answered by one machine only. Raise the sampling rate to 1 for every problem twice.
- **The completeness of an enumeration rests on the copies.** The models of an enumeration are
  checked; that there is no other (`complete: true`) is the solver's last `unsat`, and nothing
  checks it. The report lists every enumeration that found models and says it is complete on one
  machine's word (`complete_one_copy`), and of the enumerations kept as exactly one model, those
  that rest on one machine (`enumerate.kept_one_copy`).
- **`partial` is not checked to the end.** Quantifiers, algebraic numbers, regular expressions,
  floating point and the other reasons of the model package's evaluator leave a model partial: it
  rests on the copies too. A model past the session's output cap is partial (`output_exceeded`).
- **What a node can make the server spend is bounded, and a node can spend it.** One model's check
  has the evaluator's budget (20,000,000 steps, about half a second); the models of one result
  package have 3,000,000,000 steps together (about a minute of a desktop machine), a model paying
  its steps, four steps a character of its text and 10,000 for its check's setting up. A package
  spends only on its own rows, in their order: once it has spent its budget, its later rows are
  `partial` (`budget_package`) and rest on the copies, and the rows of every other package are
  checked as before. So the server's evaluator spends on a run at most its result packages times
  that budget, in `Smt.Disputes` and again in `Smt.Settle`, whatever the nodes return; a node that
  returns models made to use the budget up costs the server about a minute for every package it
  answers, and leaves the rows of those packages unchecked past their budget. The budget binds
  where a row may hold many models (an enumeration of up to 1,000) or a package many rows (up to
  256); a package of 16 rows of one model each costs less than it at the most. The dearest honest
  package of the controller's test sets and kits (one of the long-tail kit's, eight models of up
  to 15.9 million characters) costs 192,176,798 steps, and 272,433,418 when that kit is cut into
  packages of 256 problems: the budget is fifteen and eleven times that. A model is also read
  under limits of its own before anything is evaluated (32 Mi characters, 8,388,608 tokens and
  the nesting they allow, the evaluator's ceilings of a number, a literal and a string, a name of
  at most what a problem can hold): a model past one is `partial` (`unreadable_model`, or
  `unreadable_values` for the values). The tokens are one for every two characters a session may
  print: the densest models the pinned solver prints (the tables of functions of a few
  arguments) have 0.46 a character, so every model a session can print is read.
- **A value the evaluator does not compute is not vouched for.** A row that asks for the value of
  a term the evaluator leaves open (a division by zero, a selector of another constructor, a
  quantified term, the reasons above) is `partial` with that reason, whatever its model is: the
  value is shown as the solver printed it and rests on the copies.
- **Duplicate models of an enumeration are not looked for.** The count is the solver's.
- **Copies on different machines are the platform's.** The server sees results, not machines,
  and a result's ticket is the node's word. `copies` rests on the platform telling the server
  which package each result came back for: Grid 1.4.0 and later tell the return collection of
  every fan-out the package of each task, and the server refuses a result returned for another
  package than the one it names. Two answers count as two machines only when both came back bound
  in one fan-out, for two tasks of their package, which Grid keeps on different machines; Grid
  guarantees nothing across fan-outs, so an answer of the first round and an answer of the repair
  round with the same digest are `one_copy`. On an older Grid no answer is ever counted as a
  second machine: copies are still compared by digest, nothing is settled `copies`, and the
  documents say `binding: unbound`. A machine is what the platform knows as a node: two nodes of
  one owner are two machines to it.
- **A package asked for twice is known by its results.** Which packages a rate falls on is the
  platform's choice and the server never learns it: it knows a package was asked for twice when
  two results came back for it, whatever they say (a bound result for the package whose task it
  came back for, an unbound one under the ticket it names), or when the rate asks for every
  package. A package asked for twice of which at most one result came back cannot be found, is
  not sent again, and leaves the sampling `short`.
- **What a running job shows is the platform's.** The platform shows a job's variables to its
  submitter while the job runs, and keeps the last of them in a job that fails. Until the
  documents are written, `solved`, `repaired` and `settled` hold what the fan-outs returned in the
  platform's order, one node's results after another's, with the tickets of the packages; and the
  rows of a result say the platform of the node that wrote them, and nothing else of it. The run
  empties the three at its end; it cannot hide them before.

## 7. Limits

| | |
|---|---|
| Problems in a set | 1,000,000 rows, 4 GiB (every byte); past either the reading ends with one refusal |
| A problem | 4,194,304 characters, 2,000,000 tokens, nesting 100,000 (the model package's ceilings) |
| A package | 16 to 256 problems, about 1,024 packages once a run is large, at most 32 Mi characters of text; a node takes at most 256 problems and 257 MiB |
| A session's output | 16 MiB; past it the row is `output_exceeded` and keeps its verdict |
| A row a node returns | its models and values within the session's output (16 Mi characters together); 48 MiB and 64 KiB as bytes in its package (`packages.max_result_frame_bytes` of the capabilities) |
| What a lab sees of a row's models | 65,536 bytes (64 KiB) of UTF-8 a row, whole texts only |
| A model the server reads | 32 Mi characters, 8,388,608 tokens (a token every two characters a session may print) and the nesting they allow, 325,059 digits of a number, a literal of 1,048,576 bits, a string of 1,048,576 characters, a name of 4,194,304 characters; past one it is `unreadable_model` |
| What the server's evaluator spends | 20,000,000 steps a model (the evaluator's budget), 3,000,000,000 steps the models of one result package together (a model's text paying four steps a character, its check's setting up 10,000); past it a package's rows are `budget_package` |
| What the server keeps of one run while it settles it | 128 GiB of the nodes' rows, 2 GiB of the full models of the rows whose models were cut; a run past either is not settled, and the job fails with `smt_rows_bound` or `smt_models_bound` |
| Memory of one session on a node | twice the host's cap of the solver's memory and 192 MiB: 2,752 MiB under the defaults |
| Memory of a node's machine | 7,680 MiB at least as the node reports it (a machine sold as 8 GB; `node.min_ram_mb` of the capabilities); the sessions may claim three quarters of what it has available |
| Sessions at once on a node | `min(logical cores, 16)`, and as many as three quarters of its available memory holds; shared by the problems of every package the node has, at most 16 packages open at once |
| Duration | none is estimated; the upper bound is the taken problems times the hard cap |

## 8. Scale and delivery

The set is read a row at a time and its taken problems wait in a working file of the server's
until they are cut into packages; packages, rows and documents travel as blobs and never sit
whole in the server's memory, which holds a small record a copy and a few numbers a problem. The
work is split once and sent once by the nodes' rates; the repair round and the dispute round are
the only second sends. A node solves the packages of its share on one budget of sessions: a
session that ends goes to the next problem waiting, of the same package or of the next one, so a
package's slowest problem does not hold the node's other sessions. The server's activities look at
the job's cancellation before every package, row and model they read: a cancelled job ends them
at the next one, and their working files go with them. The load test of the build server runs ten thousand problems through
`SmtRun` on three in-process nodes with the memory and every message measured: a request carries
one package reference, an answer one result reference.

## 9. Known limits

- A compile of the solver module costs a node tens of seconds at the first package of a process,
  outside every budget, and 2.2 GB of memory while it lasts on a machine of 32 threads. After it the process
  keeps the solver's machine code, 218 MB.
- A check whose resource counter does not move (non-linear real arithmetic) ends by its fuel or,
  on a slow machine, by the node's wall-clock backstop, which makes it a fault of the node and
  sends it once more.
- The report lists every problem of the long tail: its size grows with the set.
- An enumeration ends early where the solver prints a value in a form it does not take back:
  the row is `ok`, `sat`, with the models found, `complete` false and the reason `other`. What
  is not known then is whether there are more models. Two such forms are known for the pinned
  solver. An element of a sort the problem only declares (`declare-sort`) is named by the solver
  itself (`U!val!0`) and taken in no later command: an enumeration projected on a constant of
  such a sort ends after its first model, and one over an array, a sequence or a datatype of
  such a sort at the first model whose value holds an element. And an array that is the
  identity is printed as a function (`(lambda ((x!1 Bool)) x!1)`), which a logic without
  quantifiers does not take; without a logic, or under one with quantifiers, it is read back
  and the enumeration goes on. An enumeration that never has to rule such a model out is not
  touched by this: one model asked for, a problem with no model, values that hold no such
  element.
