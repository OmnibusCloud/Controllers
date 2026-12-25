# OutWit.Controller.AI.Proof.Model

The model package of the OutWit Proof controller: Lean 4 proofs checked on the machines of a group that
trusts them, where no machine's answer is taken on its word alone.

This page describes **1.1.0**, not on nuget.org yet. The package holds the reader of a Lean export with its
structural pre-check; the language layer, which reads the Lean texts that reach a machine before Lean does
(a lexer, a command splitter, a sanitizer, and the assembler of the text an item becomes); and
the model of the controller's runs: the wire types of a `check` run and of a `replay`, the closed
lists of words their documents are written with, the three keys a `check` run groups its work by,
and the settlement of a certificate and of a `check` row; and the documents a lab reads and
writes: their writers, a validator that holds one run's documents to each other, the schemas of
what a lab writes, and the job document types an application that is not .NET sends and reads. An
application starts from the controller's
[`docs/application.md`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/docs/application.md):
what it sends, what comes back, and which of this package's types and readers it uses.

## The pre-check of an export

An export is the file a Lean exporter (`lean4export`, in the toolchain as `leanexport`) writes
for a set of theorems: NDJSON, one JSON object a line. The first line is a `meta` object; the
lines after it bind names, universe levels and expressions by index and declare constants, each
theorem with everything it rests on, down to the axioms. An export of a completed formalization
is about half a gigabyte, the largest measured are five to six; it usually travels compressed
with zstd.

An export comes from a stranger and is read by proof kernels. Fed malformed exports, kernels
have crashed, stalled, and disagreed with each other: one reader drops the first line whatever
it is, another accepts an index bound twice, a third refuses a file a fourth accepts. So before
any kernel reads an export, this reader does: it takes the exporter's canonical form and
refuses everything else, with a fixed code. After it, every kernel reads the same thing.

It is built to be safe on what it is given:

- **one pass**, from a stream that need not seek; nothing is written;
- **no recursion**: the nesting of a line is bounded, and a term's depth is counted from the
  depths of the expressions it uses, never by walking it;
- **nothing an export holds makes it throw**: a broken rule is a verdict;
- **a memory decided before the first entry is read**, and taken no sooner (see "Memory");
- **the same verdict on every machine**: nothing in it depends on the machine, the time, or
  how the bytes arrived.

| Type | Role |
|---|---|
| `ProofExportPrecheck` | `Check(stream, expectations)` reads an export that is not compressed; `ReadMeta(stream, expectations)` looks at its first line only |
| `ProofExportZstd` | the same two entries for an export compressed with zstd, decompressing as it reads |
| `ProofExportExpectations` | what the export is held to: the Lean version and git hash its meta line must name, the theorems it must declare, its sizes as stated |
| `ProofExportLimits` | the bounds; the constants are the ceilings, and a limits object can only lower them |
| `ProofExportCodes` | the words of a verdict: `accepted` and the ten refusal codes |
| `ProofExportCheckData` | the verdict of a check: a wire type (MemoryPack, `ModelBase`) |
| `ProofExportMetaData` | what the first line says, and whether it is the meta line asked for: a wire type |

```csharp
using OutWit.Controller.AI.Proof.Model.Export;

var expectations = new ProofExportExpectations
{
    Lean = "4.36.0",
    LeanGithash = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9",
    Theorems = ["Marton.pfr_conjecture"],
    Bytes = 472_539_390
};

using var blob = File.OpenRead("solution.ndjson.zst");
var verdict = ProofExportZstd.Check(blob, expectations, progress: read => Console.Write($"\r{read} bytes"));

Console.WriteLine(verdict.IsAccepted
    ? $"accepted: {verdict.Lines} lines, {verdict.Constants} constants, sha256 {verdict.Sha256}"
    : $"{verdict.Verdict} at line {verdict.Line}: {verdict.Reason}");
```

A run ends without a verdict only for what is the caller's own: a cancellation
(`OperationCanceledException`), an exception of the stream it gave, or of its progress
callback. The stream is read forward once and is not closed.

### The rules

A verdict is `accepted`, or the code of the first rule the export broke:

| Code | Rule |
|---|---|
| `meta_invalid` | the first line is the meta object as the exporter writes it: `{"meta":{"exporter":{"name","version"},"format":{"version"},"lean":{"githash","version"}}}`, these keys in this order and no other; the exporter is `lean4export`; the format is of the line 3.1 (`3.1.` and a patch number); the Lean version and git hash are the ones expected, when any are; every value is 1 to 64 printable ASCII characters. An empty export is refused with this code too |
| `index_invalid` | every name, level and expression gets the next index of its kind, once, and is used only after it is bound (so no expression refers to itself or to a later one) |
| `entry_duplicate` | no name, level or expression is written twice (a canonical export holds each term once), and no two constants are declared under one name |
| `line_too_long` | no line is longer than 16 MiB |
| `literal_too_long` | no number literal has more than 100,000 digits |
| `term_too_deep` | no term is deeper than 16,384: the longest chain of expressions, one inside the other |
| `json_invalid` | every line after the first is one JSON object of a kind the format has, with the format's keys in the exporter's order (the order of their bytes) and no other: an unknown, repeated or escaped key is refused, not guessed. No line is a metadata node (`mdata`): the exporter writes one only when it is run with the option for it, and an export is made without that option. No line, the first included, holds a blank (a space, a tab or a carriage return) outside a string. The line is UTF-8; it nests no deeper than 16; its numbers are natural numbers below 2^64; a number literal is a string of decimal digits without a leading zero; no string holds half of a surrogate pair. The last line ends with a line feed (an export cut short is refused) |
| `theorem_missing` | every expected theorem is declared in the export as a theorem, under exactly that name |
| `too_large` | the export has at most 16 GiB and 300 million lines, and its compressed form at most 16 GiB, and no more bytes than the caller states for it |
| `compression_invalid` | the compressed form can be decompressed to its end: it is zstd, it is not damaged, it does not end inside a frame, and no frame of it asks for a window above 128 MiB. Only an export read from its compressed form can be refused with this code |

A blank outside a string is refused: a space, a tab or a carriage return between two tokens of
a line, before the first or after the last, is `json_invalid`, on the meta line as on any
other. The exporter writes none. A reader of JSON skips such a blank, so two files that differ
in one would be one export to a kernel and two to their digests; here only the form without
blanks is an export, and a file whose lines end with a carriage return and a line feed is
refused at its first line. A blank inside a string is text and stays. An entry is compared by
what it holds, not by how it is spelled: a name written with an escape is the name.

A metadata node is refused: a line of the kind `mdata` is `json_invalid`, whatever it holds.
The exporter strips the metadata of an expression unless it is run with the option that
writes it (`--export-mdata`), so an export made the usual way holds no such line, and none of
the real exports measured here does. A node would be the one place of an export where any
JSON object stands, with keys no rule of the format holds; and a statement written with such
nodes need not compare equal to the same statement written without them. So whoever submits
an export is told here, by the reason of the refusal: make the export without that option.

A theorem is expected by its full name with a dot between its parts
(`Marton.pfr_conjecture`), each a text part: a name with a number part, or with a dot inside a
part, cannot be asked for. The list of expected theorems has limits of its own:

- at most 64 names;
- at most 1,000 bytes a name (as UTF-8);
- at most 32,766 parts in all the names together, a start that several names share counted
  once (every name of the export keeps the place it has reached in the tree of these parts, in
  15 bits);
- every name is well-formed text: none holds half of a surrogate pair.

A list past one of them cannot be looked for at all, so the export is refused with
`theorem_missing`, and the reason names the limit the list broke.

Of a line that breaks several rules the first one found is reported: its length, its encoding
and its blanks, then the rules of the line's shape and of the indices it uses as the line is
read, then its own index, then its depth, then whether it repeats an entry. The rules of the export as a whole (its size in bytes, its end,
its theorems) come after every line.

### The verdict

`ProofExportCheckData` holds the verdict and what was read. Two machines that read the same
bytes under the same expectations and limits give the same object, member for member.

| Member | |
|---|---|
| `Verdict` | `accepted`, or the refusal's code |
| `Line` | the line the refusal is about (the first line is 1); 0 for an accepted export and for a refusal about the export as a whole (`theorem_missing`, `compression_invalid`, the byte ceilings, an empty export) |
| `Reason` | a sentence; of the export it holds numbers and at most one name or token, cut to 64 characters, with a blank for whatever would break the line or hide text |
| `Sha256`, `Bytes` | the SHA-256 and the size of the export, decompressed |
| `BlobSha256`, `BlobBytes` | the SHA-256 and the size of the compressed form; empty and 0 for an export that came plain |
| `Lines` | the lines, the meta line counted |
| `Names`, `Levels`, `Expressions` | the entries bound, by kind; the anonymous name and the level zero, which every export starts with, are counted |
| `Constants` | the constants declared: axioms, definitions, theorems, opaque constants, the constants of the quotient, and of every inductive block its types, constructors and recursors |
| `Theorems` | the theorems among them |
| `LongestLine` | in bytes, without the line feed |
| `LargestLiteralDigits` | the digits of the largest number literal |
| `DeepestTerm` | the deepest term |
| `DuplicatesChecked` | whether the repeated-entry rule ran over the whole export |
| `DuplicatesSkippedReason` | why the rule was left out: `entries_over_limit`, `table_full` or `probe_limit`; null when it ran over the whole export |
| `AxiomsUsed` | the axioms the export uses, by name in ordinal order: each axiom it declares that a constant expression of it refers to, wherever the expression stands, as the comparator's `usedAxioms` has them; at most 1,024 names, each cut to 1,000 characters (a cut one ends with `...`). Names are written with their parts joined by dots, without Lean's escapes |

The counts and the axioms describe an accepted export; a refusal carries none (the counts are 0, the
axioms null). A digest is there
when the bytes it is of were read to their end: always for an accepted export. After a refusal
the reader reads on wherever that costs no more than hashing: the compressed form always, the
export itself when it came plain. So a caller can tell a damaged transfer from a refused export
without a second read.

### Memory

What a run allocates is decided by the size the export's submitter states
(`ProofExportExpectations.Bytes`), before the first entry is read. The table is made when the
first entry is read, which is after the meta line was accepted: an export refused at its first
line costs no table, whatever size was stated for it.

| | |
|---|---|
| the table of the repeated-entry rule | 8 bytes a slot. For an export up to 5.8 MB: three slots for four bytes. Above: one slot for every 34 bytes and 32 MiB. Never more than 1.536 GB (192 million slots). No stated size: 32 MiB |
| the depth of every expression | 2 bytes an expression, in blocks of 64 KiB |
| a mark for every name | 2 bytes a name, in blocks of 64 KiB |
| every name's prefix and last part, for the axioms used | 12 bytes a name (where its prefix is, where its part's text starts), in blocks of 16 and 32 KiB; the part's text, as UTF-8, in blocks of 16 KiB; and two bits a name (an axiom is declared under it, a constant expression refers to it), in blocks of 32 KiB |
| the line buffer | 64 KiB, then 1 MiB; more only for a longer line, and never more than the longest line allowed (16 MiB) and a block |
| a zstd window | what the frame asks for, at most 128 MiB |

For the largest export measured (5.17 GB, 94.7 million entries) that is a table of 1.25 GB and
0.19 GB beside it; for a completed formalization of half a gigabyte, 0.14 GB and 0.02 GB.
Nothing grows by doubling.

Measured on hosted build runners of four cores, each export read from its zstd form in one
pass, with both digests and every rule. The times differ with the runner's processor: the same
code read all of Mathlib in 60 s on one (an AMD EPYC 9V45) and in 70 s on another (an AMD EPYC
7763), and the log of a run names the processor beside its times.

| Export | Size | Lines | Time | Memory |
|---|---|---|---|---|
| the shorter RH/GRH formalization (compact) | 5.17 GB, 0.66 GB compressed | 94.9 million | 38 to 60 s | 1.44 GB allocated by the run; the process's peak working set 1.57 GB |
| all of Mathlib at v4.36.0 | 6.33 GB, 1.04 GB compressed | 112.1 million | 48 to 70 s | 1.76 GB allocated by the run |
| PFR | 0.47 GB | 8.8 million | 3.4 to 5.0 s | |
| Carleson | 0.49 GB | 9.1 million | 4.1 to 5.7 s | |

These exports need 1.05 to 1.10 keys an entry and leave their tables 53 to 64 % full.

The bounds stand far above what these exports hold. In all of Mathlib the largest number
literal has 1,085 digits, the deepest term is 1,221 and the longest line 2.7 MB; in the RH/GRH
export 1,366 digits, 1,572 and 5 KB.

### The repeated-entry rule, and what a hash collision does

A canonical export writes every name, level and expression once. Kernels differ on a file that
repeats one, so a repeat is refused.

The rule keeps the entries themselves, not hashes of them. Every entry is written into the
table as 64-bit keys: a kind and two symbols, each the index of a name, a level or an
expression, a small number, or three bytes of text. An entry that fits is one key (an
application is; so are four entries in five of a real export). A longer one is a chain of keys,
each naming the slot of the key before it: a binder is two keys, a text one key for every three
bytes. A key stays in its slot for as long as the table lives, so the last key of an entry
stands for the whole entry: **two entries are found equal only when they are equal**.

A hash (the finishing steps of SplitMix64, a fixed function of the key) decides only where a
key is looked for. **A collision of two hashes costs a longer look and changes no verdict**:
with every key sent to the same place an honest export is still accepted and a repeat still
refused, which the tests hold. So that an export made to send its keys to one place cannot
make the reader slow, the table gives up when its looks have cost more than 16 slots a key on
the whole run (an honest table costs about 2.5).

The rule is left out, and `DuplicatesChecked` is false, when

- the export has more than 128 million names, levels and expressions;
- the export needs more keys than three quarters of its table: an export larger than its
  submitter stated, or one made of long literals (a literal of 16 MiB takes 5.6 million keys,
  where the table of an export of that size holds 3.5 million);
- the table gave up as above.

An export read without the rule is accepted without it; a caller that wants the rule holds the
verdict to `DuplicatesChecked`.

### An export compressed with zstd

`ProofExportZstd` decompresses as it reads (the managed library ZstdSharp) and computes the
SHA-256 of the compressed bytes and of the export in the same pass. A frame may ask for a
window of up to 128 MiB (2^27 bytes). Several frames one after the other are one export.

A compressed form that is not zstd, is damaged, ends inside a frame, or asks for a larger
window is the refusal `compression_invalid`, with line 0, and never an exception. Whatever
lines came out of the decoder before it stopped, the export was not read to its end, and it is
not taken for a shorter export. (A line that breaks a rule before the decoder stops is that
line's refusal: the first rule found.) A compressed form of no bytes is an empty export,
`meta_invalid`, as a plain export of no bytes is. No more comes out of the decoder than the
export's ceiling lets through.

`ReadMeta` decompresses the first block only, and gives the first line the verdict the whole
check would give it: a server can look at an export without reading it. It says
`compression_invalid` when the first line cannot be decompressed, and nothing of what comes
after that line.

Only the entries of `ProofExportZstd` touch the zstd library; a program that reads plain
exports loads nothing of it.

### What the pre-check does not do

It is no kernel and no statement check. It does not know what a term means: an export that is
well formed and proves something false, proves another statement than the one asked for, or
holds a term a kernel cannot unfold, is accepted here. That is for a kernel and for a
statement check against a trusted challenge to refuse. An accepted export is an export kernels
can be handed, no more.

The crafted exports of the tests show where the line runs. Each is a small well-formed export
with one defect:

| Export | Verdict |
|---|---|
| unchanged | `accepted` |
| the last line cut in half | `json_invalid` |
| everything from a main theorem's line on missing | `theorem_missing` |
| a line that is not JSON | `json_invalid` |
| a line of an unknown kind | `json_invalid` |
| a name index bound a second time | `index_invalid` |
| two expressions that refer to each other | `index_invalid` |
| an expression that refers to itself | `index_invalid` |
| a declaration line twice | `entry_duplicate` |
| no meta line | `meta_invalid` |
| a meta line of format 3.2.0; of 9.0.0 | `meta_invalid` |
| a number literal of 100,000 digits | `accepted` (the bound) |
| a number literal of a million digits; of ten million | `literal_too_long` |
| a key the format does not have, with the number `1e100000`; with `1e10000000000` | `json_invalid` |
| a line of 200,000 nested arrays | `json_invalid` |
| a term nested 100,000 deep; a million deep | `term_too_deep` |
| a universe level nested 100,000 deep | `accepted` |
| a term of 2^200 nodes as a tree and 400 as a graph | `accepted` |
| the same term declared of the wrong type | `accepted` (a kernel refuses it) |
| the same term built twice, as new entries | `entry_duplicate` |
| a theorem a kernel can check only by a billion nested unfoldings | `accepted` (a kernel's business) |
| a theorem with another theorem's proof | `accepted` (a kernel refuses it) |
| a string literal of 64 MiB on one line; of 1 GiB | `line_too_long` |
| a definition's reducibility hint changed | `accepted` (a statement check refuses it) |
| a definition and its theorem redefined | `accepted` (a statement check refuses it) |
| a theorem's line removed | `theorem_missing` |
| the export cut before its theorems | `theorem_missing` |

## The language layer

Two kinds of Lean text reach a machine from outside: the solution of a `check` item, written
by a program or by a stranger, and a challenge, the statement its job's owner trusts. Both are
code: Lean runs what it elaborates. This layer reads such a text before Lean does. It is
**not what keeps a machine safe**: no filter of a text makes Lean safe. It is what makes the
obvious attacks refusals a person can read, keeps the budget of a job the job's, and fixes the
one text an item becomes, so that every machine elaborates the same bytes. The same code runs
in an application, on the host and on a node. It never starts Lean.

It is built to be safe on what it is given: nothing a text holds makes it throw; nothing in it
is recursive; its time is linear in the text; a refusal shows at most one token of the text,
cut to 64 characters.

| Type | Role |
|---|---|
| `ProofLangSanitizer` | `Challenge(text)`, `Solution(challenge, text)`, `Module(text, imports)`, `Name(name)`, `Open(entry)`: each gives the text as accepted, with the facts a caller needs, or one refusal. The first three take a string, or the bytes of one |
| `ProofLangResult<T>` | what an entry gives: `Value`, or `Refusal` |
| `ProofLangChallenge`, `ProofLangSolution`, `ProofLangModule`, `ProofLangName`, `ProofLangOpen` | a text as accepted: only the sanitizer makes them |
| `ProofLangAssembler` | `Assemble(header, solution, open)`: the one text an item becomes |
| `ProofLangHeader` | what stands before the item in that text: the profile's imports and namespaces, the item's budget; and the profile's budget of a challenge (`CHALLENGE_MAX_HEARTBEATS`) |
| `ProofLangAssembly`, `ProofLangSpan` | the text, and the lines of its parts |
| `ProofLangLimits` | the sizes; the constants are the ceilings, and a limits object can only lower them |
| `ProofLangPrelude` | the names of the controller's own module, namespace and commands in the assembled text |
| `ProofRefusalCodes` | the nine codes of a refusal |
| `ProofRefusalData` | a refusal: a wire type (MemoryPack, `ModelBase`) |

```csharp
using OutWit.Controller.AI.Proof.Model.Lang;

var challenge = ProofLangSanitizer.Challenge("theorem two_mul_le (x : ℝ) (h : 0 ≤ x) : x ≤ 2 * x := by sorry");
var solution = ProofLangSanitizer.Solution(challenge.Value!, "by linarith");
if (!solution.IsAccepted)
{
    Console.WriteLine($"{solution.Refusal.Code} at line {solution.Refusal.Line}: {solution.Refusal.Reason}");
    return;
}

var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 400_000 };
var item = ProofLangAssembler.Assemble(header, solution.Value, [ProofLangSanitizer.Open("Real").Value!]);
```

A text is taken byte for byte: nothing of it is normalized or rewritten, and the assembler
copies it as it came. A caller's own mistake (a null) is an exception; whatever a text holds
is a refusal.

### The kinds of text

**The challenge of a `check` item** is exactly one command: `theorem name ... := sorry` or
`... := by sorry`, with at most a documentation comment before it. No modifier, no attribute,
no `open`, `namespace`, `section`, `variable` or `universe` beside it: the namespaces of an
item are a field of the item (its entries, below) and go into the assembled text on lines of
their own. The theorem's name is of plain parts. The shape is decided at the top level of the
text, outside every bracket (a binder's default value, a field of a structure and a named
argument stand inside one): walking the tokens behind the theorem's name, every word of the
`let` family (`let`, `have`, `let_fun`, `let_delayed`, `let_tmp`, `haveI`, `letI`, and the
tactics `have'` and `let'`) owns the next `:=`; the head ends at the first `:=` that no such
word owns, and behind it come exactly `sorry` or `by sorry`, and the end. So a statement may
hold a `let` at its top level, and a proof that ends with the `sorry` of one of its steps is no
challenge: its first sign is owned by nothing, and a proof follows it. An accepted challenge
gives the name, and where the sign that ends its head stands.

**The solution of a `check` item** is a proof body, or exactly one declaration `theorem` or
`lemma` of the challenge's name, with at most a documentation comment before it: no modifier,
no attribute, no `... in` before the keyword. Its first token decides which of the two it is.
A body takes the challenge's own text, up to and including the sign that ends its head, in
place of a head. Names are compared part by part; a part between `«` and `»` is the part.

**A module of a `replay` challenge** is a project's own challenge file as the project wrote
it, held to an allow-list (`ProofLangModuleWords`, each entry with its reason): at most `module`
first (Lean's module system); then `import` lines, each of a module the caller allows (the
profile's own and the challenge's earlier modules, by their full names), `public import` in a
file of the module system, never `import all` nor `meta import`; then only `theorem ... := sorry`
(or `:= by sorry`, by the rule of a challenge's head), `def`, `abbrev`, `instance`, `structure`,
`class`, `class inductive`, `inductive`, `open`, `namespace`, `section`, `end`, `variable`,
`universe`, `export`, `attribute`, `set_option`, `notation` and `notation3`. A declaration takes
`private`, `public`, `protected` and, but a theorem, `noncomputable`; an instance and a notation
`local` or `scoped`; a section `public` and `noncomputable` (and `@[expose]`); `meta`, `partial`
and `nonrec` stand nowhere. The attributes are those every text may use (below), with `local`
or `scoped` before one or not. Only `open ... in`, `set_option ... in` and `variable ... in`
stand before a command. A tactic block is `by sorry`, or `by` and one tactic of a short list
(`volume_tac`, `infer_instance`) with nothing behind it; `decreasing_by` stands nowhere: other
tactics can be handed a term of the text to compile, run or evaluate. A module may set the options
every text may set, a linter switched off (`false`, never `linter.all`), and the options a challenge
is elaborated with to a value of their kind, under each option's ceiling (heartbeats 10,000,000,
`maxRecDepth` 10,000, `maxSynthPendingDepth` 10, never 0); `autoImplicit true` is admitted, and
only the wall-clock cap bounds how long Lean works. A notation's atoms (the strings before its
`=>`) hold no blank, no quote, apostrophe, backtick, guillemet or backslash, none of
`- / # % : @`, are no keyword, and end where a name ends (an atom is one name, or holds no
character of a name behind another character and ends in none): then no later reading of the text
can differ from Lean's. A string inside a `notation3` action keeps the rule of every string. A
module holds no interpolated string, no antiquotation (`$` directly before `(`, `[`, `_`, `$` or a
name; `f $ x` passes), names no native evaluation (`native_decide`, `decide +native`,
`Lean.Meta.nativeEqTrue`), and opens no `Qq`, nor enters it through a namespace inside it
(`namespace Qq.X`). Lean compiles a computable definition of a module
but runs nothing written in it. An accepted module gives the modules it imports and the full names
of the theorems it declares, with the namespaces around them (`namespace A` ... `theorem b` is
`A.b`; `theorem _root_.c` is `c`; a `private` theorem declares none a manifest can name), so that
a caller can hold them to a manifest, and says whether it is of the module system and defines
notation. An `end` that closes nothing, or another name than the open one, is refused.

**A name** a caller hands in (a theorem a manifest names) is one Lean name of plain parts, no
keyword, at most 255 bytes.

**An entry of the namespaces an item opens** is what stands behind `open` on one line, in one
of four forms: names (`Nat Real`); `scoped` and names (`scoped BigOperators`); one namespace
and names of it in parentheses (`Nat (gcd lcm)`); one namespace, `hiding` and names
(`Nat hiding add`). Every name is held to what a name is held to, and none may name a
namespace no text may open (below). Nothing else is an entry: no `renaming`, no `in`, no
comment, no second line. An entry has at most 1,024 bytes; its words
are written back with one blank between two of them, and the assembler writes one `open` line
an entry.

| Text | At most |
|---|---|
| a challenge of a `check` item | 16,384 bytes of UTF-8 |
| a solution | 65,536 |
| a module of a `replay` challenge | 65,536 |

### The words a text is refused for

Outside a comment and a string these are refused wherever they stand, by their spelling, at
any depth of brackets, also inside a proof:

- a **command of a hash sign** (below): a text holds no such command;
- `run_cmd`, `run_elab`, `run_meta`, `run_tac`, `by_elab`, `eval%`, and Qq's twins `by_elabq` and
  `run_tacq`: they run code while Lean reads the text;
- `elab`, `elab_rules`, `macro`, `macro_rules`, `syntax`, `notation`, `notation3`, `infix`,
  `infixl`, `infixr`, `prefix`, `postfix`: they change what later text means;
- `initialize`, `builtin_initialize`, `axiom`, `unsafe`;
- `include_str` and `bv_check`: they read a file of the machine; `bv_decide` and `bv_decide?`:
  they start an external SAT solver (and with one setting write a file); `idbg`: it opens a
  debugging server on the machine when Lean runs as a language server; `html%` and `jsx%`: they
  hand what follows to a reader of their own, which this lexer does not read;
- `import`, `notation` and `notation3`, but as commands of a challenge's module (a notation
  under the rule of its atoms, above);
- a namespace whose scoped syntax reads text by rules of its own, opened by `open`,
  `open ... in` or `namespace` (below);
- the attributes `extern` and `implemented_by` (compiled code in place of a definition), `init`
  and `builtin_init` (a definition run when a module is loaded), wherever they stand in a list
  of attributes; and any attribute off the list every text may use (below);
- a parameter through which a tactic takes code of the text, and a configuration given
  otherwise than by named fields (below);
- `set_option` of an option that is not on the list below.

The keywords of commands that define code or syntax (`simproc`, `declare_syntax_cat`,
`unlock_limits`, `elab_stx_quot`, the `declare_...` commands of Lean's library that declare
theorems and simplification procedures in bulk, and their kin) are not on this list: they start
a command, and a solution or a challenge of a `check` item holds no second command and a module
only the commands it may hold, so they are refused already, wherever a command may stand.

A word inside a comment, a string without a brace, a raw string, or a name (`«run_cmd»`,
`Foo.syntax`, `` `elab ``) is text, and passes.

**The commands of a hash sign** are read as Lean's reader of tokens reads them. A hash sign
starts no name, so at one Lean takes the longest token of its table that the text starts with,
whatever follows it. Here that table is the table of hash commands (116 entries): where the
text starts with an entry at a hash sign, the text is refused, the entry glued to more letters
or not (`#evalfoo` is `#eval` and a name behind it). A hash sign that starts no entry is a
symbol, and the word behind it a name: `#s`, Mathlib's number of elements of a finite set,
passes, and so do `#t`, `#α`, `#(s ∩ t)` and `#[1, 2]`. The table holds what a reading of the
sources finds declared as syntax (a hash sign and a word as an atom of `syntax`, `elab`,
`macro` and their kin, or of a parser), each source at the commit the tests pin, test folders
and scripts included, and the controller's own two; a test on the build server reads those
sources and holds the table to them, list by list. The table rests on that reading: a library
it was not read from can declare a hash command it does not hold. A second test on the build
server holds it against the token table of the profile's real environment, where every token
that starts with a hash sign is an entry or a reviewed exception (an array literal `#[`, a
vector literal `#v[`).

- Lean's own, at the release Mathlib is built with (29): `#check`, `#check_assertions`, `#check_failure`, `#check_simp`, `#check_tactic`, `#check_tactic_failure`, `#discr_tree_key`, `#discr_tree_simp_key`, `#dump_async_env_state`, `#eval`, `#eval!`, `#exit`, `#grind_lint`, `#guard`, `#guard_expr`, `#guard_msgs`, `#guard_panic`, `#import_path`, `#info_trees`, `#postprocess_traces`, `#print`, `#reduce`, `#show_deprecated_modules`, `#synth`, `#time`, `#version`, `#where`, `#widget`, `#with_exporting`.
- The packages of Mathlib's manifest, and not Lean (36): `#aesop_rules`, `#aesop_stats`, `#browse`, `#checkh`, `#checkh'`, `#collapse`, `#copy`, `#demo`, `#demo1`, `#expr_graph`, `#find_home`, `#foo`, `#go_to`, `#help`, `#html`, `#import_diff`, `#instances`, `#leansearch`, `#lint`, `#list_linters`, `#loogle`, `#min_imports`, `#my_test`, `#norm_imports`, `#pretty_current_imports`, `#redundant_imports`, `#reexport`, `#sample`, `#search`, `#show_decl_needs`, `#show_imports`, `#show_unused`, `#statesearch`, `#test`, `#transitivelyRequiredModules_test`, `#unused_transitive_imports`.
- Mathlib's, and neither Lean's nor the packages' (49): `#adaptation_note`, `#allow_unused_tactic`, `#check'`, `#check_copyright`, `#check_title`, `#clear_deprecations`, `#click_suggestions`, `#computability`, `#conv`, `#count_heartbeats`, `#count_heartbeats!`, `#create_deprecated_module`, `#defeq_abuse`, `#deprecate`, `#dlmf_tags`, `#ensure_defeq`, `#explode`, `#find`, `#find_deleted_files`, `#find_syntax`, `#find_syntax_add`, `#guard_computable`, `#import_bumps`, `#kerodon_tags`, `#lmfdb_tags`, `#log_keys`, `#long_instances`, `#long_names`, `#norm_num`, `#oeis_tags`, `#parse`, `#pibase_tags`, `#print_fun_prop_theorems`, `#pull`, `#push`, `#push_discr_tree`, `#reset_min_imports`, `#rw??`, `#show_kind`, `#show_new_reserved`, `#simp`, `#stacks_tags`, `#string_diagram`, `#trans_imports`, `#unfold?`, `#whats_new`, `#whnf`, `#whnfR`, `#wikidata_tags`.
- The controller's own: `#wit_proof_measure`, `#wit_proof_report`.

**The namespaces no text may open.** Opening a namespace switches on the syntax scoped to it.
In `ProofWidgets.Jsx` that is a markup whose text between two tags is read by a reader of its
own: `--` there is text, where this lexer reads a comment, so a command behind it on the same
line would be hidden from every rule here and run by Lean. So no text opens such a namespace,
and no item names one among its entries: `command_not_allowed`, about the name. A name is
refused when it is such a namespace, read from the root or not, or its last parts (`Jsx`,
which an open `ProofWidgets` resolves to it). A `namespace` enters every namespace its leading
parts make (`namespace ProofWidgets.Jsx.Html` enters `ProofWidgets.Jsx` first), so its name is
refused when any of them is. The table is what a reading of the sources finds:
the `scoped` or `local` declarations of syntax, in Lean's own sources, the packages of
Mathlib's manifest and Mathlib at the commits the tests pin, whose syntax names a parser that
reads characters itself; a test on the build server reads those sources and holds the table to
them. It finds one: `ProofWidgets.Jsx`.

**Why the depth of brackets does not matter.** After a syntax error Lean skips to the next
command keyword and goes on executing: a forbidden command behind an unclosed bracket is
still run. So no bracket makes a word harmless here, and a command starts at **every**
command keyword outside a comment and a string. Two keywords are also prefixes wherever they
stand, and an honest proof holds them inside tactic blocks: `open ... in` and `set_option ...
in`. They start no command when an `in` follows before the next command keyword. A solution
with a second command is refused: `declaration_count` for a second declaration,
`command_not_allowed` for anything else. The command keywords are a table: Lean's own
commands, those of Mathlib that a reading of all of Mathlib's sources found, and those the
token table of the profile's environment holds as the first token of a command and that reading
did not meet (eleven `declare_...` commands and `elab_stx_quot` of Lean's library; `deprecate`,
`variables` and `whatsnew`, Mathlib's old spellings of `#deprecate`, `variable` and
`#whats_new`). A test on the build server holds the table to that token table: every token
that starts a command there is a keyword of the table, a modifier, a command of a hash sign or
a reviewed exception, and none is a gap.

The same holds of the lexer: where Lean's own reader of tokens would raise an error, Lean
goes on from a place inside the token, and what a lexer would have called text may be run. So
an open comment, string or `«`, an escape Lean does not have, a character literal that is not
closed and a number Lean refuses are refusals. And a string that holds a brace is refused: in
an interpolated string (`s!"... {x} ..."`) what follows a brace is code, the text alone does
not say whether a string is interpolated, and when the code behind a brace does not parse,
Lean reads on through the rest of the string as code.

### The attributes a text may use

Every list of attributes in every text (`@[...]` before a declaration, on a `where` or `let rec`
declaration of a proof, and the list of the command `attribute`) holds only attributes of one
list (`ProofLangWords.ATTRIBUTES`), each entry with at most one `local` or `scoped` before it:
`simp`, `instance`, `reducible`, `implicit_reducible`, `expose`, `fun_prop`, `mk_iff`, `nolint`
and `ext`. Each records a fact about a declaration, or makes a theorem of it by the library's own
code; none compiles the declaration, runs it, or registers code that runs later. Any other
attribute, and an erased one (`@[-simp]`), is refused with `attribute_not_allowed`: an elaborator
of commands, terms or tactics, a macro, a delaborator, an unexpander, a simplification procedure,
a linter, an extension of a tactic (`positivity`, `norm_num`), Aesop's rules, compiled code in a
definition's place (`csimp`, `inline` and their kin) are code of the text that Lean runs later.
A solution's own `where` declarations are compiled before the command that reports on the item,
so an elaborator one of them registered would run there. The four attributes refused by name
(`extern`, `implemented_by`, `init`, `builtin_init`) stay refused wherever they stand in a list.

The list rests on what real texts use: no text of the golden set holds a list of attributes; of
the 51,742 proofs of the dataset the set is drawn from, 30 hold one, before a declaration of their
own file, with `simp`, `ext` and `reducible`, and two attributes off the list, once each
(`to_additive`, `pp_nodot`).

### The parameters through which a tactic takes code

Some tactics take a term of the text and have Lean compile it and run it, with every right of
the process. `ProofLangTacticParameters` refuses those parameters in every text
(`command_not_allowed`, about the name or the word) and keeps the ordinary use of each tactic:

| Refused | Why | Stays |
|---|---|---|
| `oracle`, `preprocessors`, `discharger` and `disch`, as an item of the configuration of `linarith`, `linarith!`, `linarith?`, `linarith?!`, `nlinarith` or `nlinarith!` (`(oracle := ...)`, `+oracle`); `oracle`, `preprocessors` and `discharger` as a field of any configuration | Mathlib evaluates them with `Meta.evalExpr'`: the term is compiled and run, and linarith calls what it gives | `linarith [h₁, h₂]`, `linarith only [...]`, `nlinarith [...]`, the other flags and fields |
| the rule builder `tactic` in a clause `(add ...)` of `aesop`, `aesop?` or a tactic built on Aesop's clauses (`aesop_cat`, `finiteness` and their kin); Aesop's attribute is off the attributes a text may use | Aesop runs the definition a rule names as a tactic; the attribute `tactic` makes a definition a tactic's elaborator | the other builders, `(erase ...)`, `(rule_sets := ...)`, options by named fields |
| a configuration given otherwise than by named fields: the items `config` and `simp_config` (Aesop's), `(config := ...)`, whose value is no structure instance `{ field := value, ... }`; a source behind `with`, `..`, an anonymous constructor as a field's value | such a value sets fields the text does not name: an anonymous constructor of linarith's configuration sets its oracle, preprocessors and discharger, and `decide (config := ⟨false, true, true, false⟩)` sets `native` | `+flag`, `-flag`, `(field := value)`, `(config := { field := value })` |

These are what a reading finds of every tactic whose configuration or parameter is evaluated into
code, in Lean's sources, Mathlib's and the packages of its manifest at the commits the profile
pins: Lean's own elaborator of a configuration reads the term without compiling it. Aesop's
default builder tries `tactic` for a name of a tactic's type: a solution declares no such name
before its proof runs, so only the library's own tactics can be named. What stays is a limit:
`plausible`, `inclusion`, `trace`, `success_if_fail_with_msg`, `from_lrat`, `pi_lower_bound` and
`pi_upper_bound`, Aesop's options, and native evaluation (`native_decide`, and the flag and the
field `native` of `decide` and `inclusion`) evaluate terms of the text without input or output
(pure code reaches neither without `unsafe`, which is refused); only the wall-clock and memory
caps bound them. Native evaluation on the check path is not this layer's to hold: it leaves an
axiom, and the policy of axioms holds it (`allow_native`: refused unless the job allows it, and
never verified when allowed), whatever its spelling. A challenge's module refuses every native
form by name.

### The options a text may set

A text may set with `set_option` (as a command where its kind allows one, as a `... in` before
a command, inside a term or a tactic block) only an option of a closed list of 10 options; any
other is refused with `option_not_allowed`, wherever it is set, and so is a `set_option` with
no name behind it. A name is on the list only as the list writes it: Lean reads a part between
`«` and `»` as the same name, and it is refused, so that one spelling of an option passes. Each
option of the list is set by proofs of Mathlib's own sources with `set_option ... in` (the test
on the build server counts them), and changes only how a proof is looked for or what is warned
about:

| Option | What it changes |
|---|---|
| `backward.isDefEq.respectTransparency`, `backward.isDefEq.respectTransparency.types`, `backward.isDefEq.respectTransparency.instanceSearchTypes` | whether the check of definitional equality unfolds more than the transparency in force allows, as it did in earlier releases |
| `backward.defeqAttrib.useBackward` | whether `dsimp` also uses the theorems that hold by reflexivity only at the default transparency |
| `fun_prop.projDefaultTransparency` | the earlier behaviour of `fun_prop` on projections |
| `push_neg.use_distrib` | the shape `push_neg` gives a negated conjunction |
| `linter.unusedVariables`, `linter.unusedTactic`, `linter.unusedSimpArgs`, `linter.deprecated` | warnings that are on by default |

Off the list whatever is counted: every budget (`maxHeartbeats`, `synthInstance.maxHeartbeats`
and their kin), `maxRecDepth`, `maxSynthPendingDepth`, `Elab.async`, the families `debug`,
`trace` and `profiler`, `doc.verso`, and whatever changes how a text is read or how the kernel
checks.

### The characters a text may not hold

A text is refused with `character_not_allowed` when it is no UTF-8 (as bytes) or holds half
of a surrogate pair (as a string), or holds: a control character other than a line feed and a
carriage return directly before one (so a tab, which Lean refuses too, a carriage return
alone, a form feed, a NUL); a byte order mark; a line or paragraph separator (U+0085, U+2028,
U+2029); a space other than the plain one (U+00A0, U+1680, U+2000 to U+200A, U+202F, U+205F,
U+3000); or a character that turns the direction of text or cannot be seen (U+00AD, U+061C,
U+180E, U+200B to U+200F, U+202A to U+202E, U+2060 to U+206F, U+FFF0 to U+FFFF, the tags
U+E0000 to U+E007F). It is the list a refusal blanks in what it shows. A certificate prints a
challenge for a person to audit: what is read must be what is compiled.

### The refusal

A text is held, in this order, to its size, to its characters, and then to everything else in
the order of the text: the first place that cannot be read or breaks a rule is the refusal.
Two machines that read the same text give the same refusal, member for member.

| Member of `ProofRefusalData` | |
|---|---|
| `Row`, `Id`, `Field` | the line of the set the item stands on (from 1, blank lines counted), its id, and which of its texts or which module: set by whoever holds the set or the challenge (0 and empty until then) |
| `Line` | the line of the text (the first is 1); 0 for a refusal about the text as a whole, and for a name or an entry |
| `Construct` | the one token the refusal is about, as it may be shown; for a character, its code point (`U+200B`) |
| `Code` | the code of the rule |
| `Reason` | a sentence a person can act on; it holds nothing of the text |

| Code | Refuses |
|---|---|
| `text_too_long` | a text past the size of its kind, a name past 255 bytes, an entry past 1,024; found before anything is read |
| `character_not_allowed` | a text that is no UTF-8, or holds a character of the list above; an entry that holds a control character; found before anything else is read |
| `syntax_error` | a comment, a string, a raw string or a `«` left open; an escape Lean does not have; a character literal that is not closed; a number Lean refuses, or a name directly behind the index of a field; a string with a brace; an apostrophe behind a symbol that takes none; a comment directly behind a symbol that is no bracket, comma or semicolon; an `end` that closes nothing or another name; a module that starts with something that is no command; a solution without a token; a name that is not of plain parts; an entry of none of the four forms |
| `command_not_allowed` | a refused word or command of a hash sign; a parameter through which a tactic takes code, a configuration not given by named fields; a namespace no text may open; a second command in a solution that is no declaration; a modifier or a `... in` before a solution's declaration; a command a module may not hold, an `import` behind another command or of a module the caller did not allow; a keyword as a name |
| `attribute_not_allowed` | an attribute off the list every text may use, or an erased one; `extern`, `implemented_by`, `init` or `builtin_init` anywhere in a list of attributes; an attribute before a solution's declaration |
| `option_not_allowed` | `set_option` of an option that is not on the list above, or with no name behind it |
| `declaration_count` | a second declaration in a solution, or a declaration in a proof body |
| `name_mismatch` | a solution that declares another name than its challenge's, or none |
| `challenge_invalid` | a challenge that is not exactly one `theorem name ... := sorry` or `:= by sorry` whose head ends at its first `:=` outside brackets that no `let` or `have` owns; a theorem of a module that is not of that shape |

### The text an item becomes

`ProofLangAssembler` writes, top to bottom: the profile's imports and the controller's own
module; the item's budget as a `set_option maxHeartbeats` line, which stands before anything
of the item (an item may not set the option); the namespaces the profile opens, then the
item's, one `open` line an entry; the challenge, inside a namespace of the controller's own and
under a measuring command, which stands under the profile's budget; the solution under the same
measuring command and the item's budget (a declaration as it came, a proof body on lines of its
own behind the challenge's head); one command that reports on both. For the item of the example
above:

```lean
import Mathlib
import WitProof
set_option maxHeartbeats 400000
open Real
namespace WitProofChallenge
set_option maxHeartbeats 200000 in #wit_proof_measure "challenge" in
theorem two_mul_le (x : ℝ) (h : 0 ≤ x) : x ≤ 2 * x := by sorry
end WitProofChallenge
#wit_proof_measure "solution" in
theorem two_mul_le (x : ℝ) (h : 0 ≤ x) : x ≤ 2 * x :=
by linarith
#wit_proof_report two_mul_le WitProofChallenge.two_mul_le
```

`ProofLangAssembly` gives the text and the lines of its parts, so that whoever reads Lean's
messages can say which part a message is about: here the header is lines 1 to 4, the
challenge line 7, the head line 10, the solution line 11, the report line 12. The lines of the
challenge and of the solution are the item's texts, unchanged; the same header and item give
the same bytes on every machine. The assembler takes a solution and the item's entries only
as the sanitizer accepted them: a text that did not pass cannot reach it.

**The two budgets.** The challenge is held to the profile's budget, never the item's: Lean's
default of 200,000 heartbeats (`ProofLangHeader.CHALLENGE_MAX_HEARTBEATS`). A challenge that does
not elaborate within it does not elaborate on the profile (`challenge_error`); one that needs
more than an item's low budget still elaborates, and the item's budget holds the solution alone.
The option is set with `set_option ... in` around the challenge's measuring command, not inside
it, so that the heartbeats measured are the challenge's own, and on that command's line, so that
every part keeps its lines whatever the budgets are.

The names `WitProof`, `WitProofChallenge`, `#wit_proof_measure` and `#wit_proof_report`
(`ProofLangPrelude`) are those of the controller's own Lean module, `Lean/WitProof.lean` in the
controller's project
([`OutWit.Controller.AI.Proof`](https://github.com/OmnibusCloud/Controllers/blob/main/Proof/OutWit.Controller.AI.Proof/README.md)),
which defines the two commands. Both commands are entries of the table of hash commands, so the
layer refuses either in every text of an item, glued to more letters or not: the test
`AnEntryIsRefusedInEveryKindOfTextTest` of `ProofLangHashCommandTests` holds every entry of the
table, these two among them, refused in a challenge, a solution and a module.

### What the lexer reads, and what it does not know

The lexer reads Lean's lexical layer as far as it decides what is a comment, what is a string
and where a word begins and ends: line comments; block comments, nested, with the
documentation forms `/--` and `/-!` (as Lean does, it never takes the character behind an
opening for part of a closing: `/-/` is an open comment); strings with their escapes and
gaps; raw strings with any number of hashes; interpolated strings behind `s!`, `m!` and `f!`,
whose braces open code with strings and comments of its own; character literals, told apart
from the apostrophe of a name (`h'`) and of a notation (`f ⁻¹' s`, `∑' i, f i`, `a[i]'h`);
names between `«` and `»`; names with their dots, read whole (`Foo.syntax` is a name,
`syntax` behind a blank is the keyword); names behind a backtick; numbers, by Lean's own
rules; the commands of a hash sign, by their table; everything else as symbols. Lean takes the
longest token, so `<--` is an arrow and a minus and `//-` two slashes and a minus, and neither
opens a comment. The tokens of a text, in order, are the text.

It was read against all of Mathlib's sources at v4.36.0 (9,324 files, 103.7 MB), without
Lean: every file is read to its end without a refusal, in about five seconds on a hosted
build runner, and its tokens are the file. That reading gave the table of command keywords
its Mathlib part, and the lexer the notations of Mathlib whose apostrophe belongs to a symbol.
The same reading says what the stricter rules cost an honest text: in all of Mathlib no
comment stands directly behind a symbol other than a bracket or a comma, and no hash sign that
starts a line starts anything but a command of the table.

What it does not know:

- **The tokens of the libraries.** Lean's table of tokens is extended by what a file imports,
  so a notation can make Lean read a stretch otherwise than this lexer does. The lexer knows
  Lean's own tokens that matter for a comment and a quote, the commands of a hash sign of the
  sources it was read against, and the notations of Mathlib with an apostrophe that hold in
  every file. A notation that holds only where its namespace is opened it does not take for
  granted: an apostrophe behind any other symbol, when it starts no character literal, is one
  the lexer is not sure of, and so is a comment directly behind a symbol that is no bracket,
  comma or semicolon. A text with either is refused; a blank before the comment makes it sure.
- **A syntax that reads characters by its own rules.** A library, and Lean itself, can define
  a syntax whose reader does not go through Lean's tokens (a markup inside a term, a tag
  behind an attribute). The lexer knows one, the tag behind Mathlib's `stacks` and `kerodon`,
  and refuses `html%` and `jsx%`; any other such stretch is read here by the ordinary rules.
- **Whether a string is interpolated.** That is decided by the command that holds it; hence
  the refusal of every string with a brace.
- **The commands of the libraries.** A command keyword outside the table is not cut off from
  the text before it, and a hash command outside the table of hash commands is read as a
  symbol and a name. The refused words are refused by their spelling whatever the tables hold.
- **What the machine holds.** A syntax can read what is around Lean rather than what the text
  says: Mathlib's `says` verifies its suggestion when the environment variable `CI` is set. The
  layer does not refuse it; whatever runs Lean gives it a fixed environment.
- **What a text means.** Nothing here elaborates. A text that passes can still fail in Lean,
  prove something else, or rest on an axiom: that is for Lean and for the checks behind it.

## The item set

A `check` run is given its items as one blob of JSON lines, one item a line
(`docs/proof-items.schema.json`). `ProofItemSetReader` (under `ItemSet`) reads it: a row at a time,
each an item with its challenge key or one refusal with a fixed code and a fixed sentence. One code
reads a set wherever one is read, so the same bytes give the same rows each time.

```csharp
using OutWit.Controller.AI.Proof.Model.ItemSet;

using var set = File.OpenRead("items.jsonl");
using var reader = new ProofItemSetReader(set, profileManifestSha256);
while (reader.TryRead(out var row))
    Console.WriteLine(row.IsAccepted ? $"{row.Id}: key {row.Key}" : $"line {row.Line}: {row.Refusal.Code}: {row.Refusal.Reason}");

Console.WriteLine($"{reader.Summary.Accepted} of {reader.Summary.Rows} taken, {reader.Summary.BytesRead} bytes, sha256 {reader.Summary.BytesReadSha256}");
```

**The limits.** A set has at most 1,000,000 items and 4 GiB, a line at most 16 MiB (its line end not
counted), and a blank line is no item. The line inside which the set passes 4 GiB, or the item behind
the 1,000,000th, is the set's last row: refused, with nothing of it or behind it read, and the summary
says `Truncated`. `BytesRead` and `BytesReadSha256` are then those of the part before that row;
otherwise they are the file's own, a byte order mark, the line ends and the blank lines with it.

**The order of the refusals.** Of several faults a row is refused for the first one here, wherever in
the line its members stand:

1. the set: `set_too_large`, then `too_many_items`;
2. the line: `row_too_long`, then `row_malformed` (no valid UTF-8, not one JSON object; then a field
   given twice);
3. the id: `id_invalid` (a value of another type too), then `id_duplicate`; every row whose id reads
   takes it, a refused row too;
4. the fields: `field_missing`, then `field_invalid`, then `field_not_allowed`; of two fields with one
   fault the earlier of `id`, `challenge`, `solution`, `open`, `expected`, `tags`;
5. the texts, as the language layer refuses them: the challenge, the solution against it, then the
   entries of `open` in their order (the sentence says which entry it is).

**What it costs.** One pass, without recursion. Held are one line, the texts of one row, 128 bits of an
id and its line for each row (some 70 MB for a million of them) and a summary of bounded size. A text
longer than its kind may be is refused without being made. Nothing a set holds makes the reader throw;
an exception of the stream is the caller's.

## The model of a run

The types a run is made of, its words, its keys and its settlement. Every type is a
`ModelBase` (comparison by value through `Is`, a deep `Clone`) and, but for the two results of a
settlement and a presence demand, a MemoryPack wire type whose members carry explicit orders. A
test holds every wire type to a committed baseline, member by member (order, name, type,
default). No type names a machine, a node or a folder: copies and machines are counts.

### The types

| Role | Types |
|---|---|
| A `check` item and its package | `ProofItemData` (index, id, challenge, solution, `open` entries, label, tags); `ProofBatchData`: a reference to a blob of a package's items, challenges, confirmations or modules, never the entries themselves, with its ticket, the controller version it needs, the digest of its indices, the profile, the options and the blobs of the exports its entries need |
| What a `check` node returns | `ProofResultBatchData`: a reference to a blob of rows, each of which names the blob of its export, those exports' blobs once more (the platform keeps and carries what the reference itself names), the node's degree, the processes a cap ended and the pooled ones that died, or the node's fault; `ProofResultData`: one row (verdict, execution, path, first error as `ProofErrorData`, axioms, heartbeats, the accepted export's digest) |
| A `replay`'s inputs | `ProofReplayManifestData` with its parts under `Manifest` (the project as declared, the export or the compiled files, the sources); `ProofChallengeData` with its parts under `Challenge` (the catalogue entry, the modules, the Lean options) |
| A full-stage package and its copy's result | `ProofVerificationPackageData` (the export's blob and the identity its decompressed bytes must have, the challenge's export, what the pre-check expects, the caps as `ProofCapsData`, the axiom policy); `ProofVerificationResultData` (the node's pre-check, the digests read, the ending as `ProofEndingData`, execution, outcome, the theorems' audited axioms as `ProofTheoremData`, time, peak, caps, sandbox) |
| The certificate | `ProofCertificateData` with its parts under `Certificate`: the refusal, the claim, the five dimensions, the inputs, the versions, the two stages and their verifications, how a reader checks it alone |
| A profile | `ProofProfileData` with its parts under `Profile`: the toolchain and its archives, the revision, the cache's files, the asset, the environment |
| The options | `ProofCheckOptionsData`, `ProofReplayOptionsData`, held to their ranges by `ProofCheckOptionsRules` and `ProofReplayOptionsRules` |
| Before a run | `ProofCheckPreflightData`, `ProofReplayPreflightData` (made of `ProofCountData`, `ProofRefusalData`, `ProofCapData`); `ProofRuntimeDiagnosticsData` |
| The settlement | under `Settlement`: the settled state of a certificate's steps and of a row (`ProofCertificateStateData`, `ProofStepData`, `ProofRowStateData` and its answers), and what they come to |

### The options

| `check` (`ProofCheckOptionsData`) | Least | Default | Greatest |
|---|---|---|---|
| `Profile` | | the pinned `check` profile | |
| `MaxHeartbeats` | 1 | 200,000 | 2,000,000 |
| `HardCapSeconds` | 1 | 60 | 600 |
| `PermittedAxioms` | none | `propext`, `Classical.choice`, `Quot.sound` | 64 names |
| `AllowNative` | | false | |
| `Confirm` | | `all` (or `sample`) | |
| `ConfirmRate` | 0 | 1 | 1 |
| `RecheckRate` | 0 | 0.02 | 1 |

| `replay` (`ProofReplayOptionsData`) | Least | Default | Greatest |
|---|---|---|---|
| `Stages` | | `full` (or `fast`, `both`) | |
| `PermittedAxioms` | none | the standard three | 64 names |
| `AllowNative` | | false | |
| `MemoryCapMb` | 0 | 0: each verification's cap from the export's size | 24,576 |
| `WallCapMinutes` | 0 | 0: each verification's wall cap from the export's size | 480 |

A number at 0 and a text that is empty mean "not set"; an empty list of axioms and a share of 0
are values of their own, so a new instance holds their defaults. `Check` names every option out
of range in one sentence each; `Readable` gives options in range to read the rest with; and
`Resolve` writes the options as a run uses them: the defaults filled in, and the permitted axioms
as a set, sorted by their bytes, each once. A list a stranger's document left null never throws.

### The words

`ProofResultWords` holds the words of what a program came to (the outcome, the execution, a
row's verdict, path and first error, the verifications, the sandbox, a node's faults, why a node
runs as many Lean processes as it does); `ProofRunWords` the words the host adds (assurance and
its reasons, the dimensions, a row's status, confirmation, counting and re-check, settlement and
binding, the options and states of a run, the alarms, the pipeline's order); `ProofRunRefusals`
the codes a run refuses with and where a certificate's refusal was found. Every list keeps the
order of the documents, and a test writes each out word by word.

### The keys

A `check` run groups its items by a key, not by text, because the same challenge can elaborate
otherwise under other `open` entries:

- the **challenge key**: the SHA-256 of the profile's manifest digest, the assembler's version,
  the challenge's text, the item's `open` entries in order, and the challenge's budget (the
  profile's 200,000 heartbeats, never the item's);
- the **challenge export key**: the SHA-256 of the challenge key and the axiom policy (its names as
  a set, and whether native axioms are permitted). The comparator compares every permitted axiom in
  both exports, so a challenge's export is made, and reused, for one policy;
- the **confirmation key**: the SHA-256 of the challenge key, the candidate export's SHA-256, the
  axiom policy (as for the challenge export key) and the verifier's identity.

All three are taken over one canonical encoding: a version byte, the key's own name, then each
field with its boundary kept (a text as its length in four bytes and its UTF-8 bytes, a number as
eight bytes, a flag as one byte, a list as its count and its texts in order). No two inputs that
differ in a field, a boundary or a list's order share a key, and no key of one kind is a key of
another.

### The settlement

`ProofCertificateSettlement.Settle` is one pure function from a certificate's settled state (the
form and stages asked for, whether the profile is pinned, the binding, and each step of the
pipeline as settled from its copies, absent when it never ran) to its outcome, execution,
assurance and reasons, refusal, alarms, the state and outcome of each stage, and the words of its
dimensions. What decides the outcome, first to last:

1. a preparation (the profile, the challenge's export, the compiled form's export) that did not
   complete, refused, or whose dispute stands: nothing after it ran;
2. the earliest refusal of the input among the fast stage, the caps and the pre-check;
3. a rejection `compare` settled: it stands without `kernel`, and over a dispute of `kernel`;
4. a dispute that stands in the fast stage, `compare` or `kernel`;
5. `kernel`'s rejection of what `compare` accepted (`kernel_rejected`, the alarm `kernels_disagree`);
6. the stages: the fast stage alone gives its own answer (`fast_only`); the full stage needs
   `compare`'s acceptance, since a kernel's verdict never stands alone; with both stages, the fast
   stage's rejection beside an accepted full stage is undetermined (`stages_disagree`), its
   acceptance beside the full stage's rejection leaves the rejection standing (`stages_disagree`
   too), and its failure leaves the full stage's acceptance standing, partial (`fast_incomplete`).

The execution is that of the earliest step that ran and did not complete, in the pipeline's order
(profile, challenge export, compiled export, fast stage, `compare`, `kernel`); a step that never ran
has none. The assurance is `disputed` when a dispute decided; otherwise `partial` with its reasons
(`one_kernel`, `copies_short` when a step the decision rests on settled on one copy, `unbound`,
`fast_only`, `fast_incomplete`), and `complete` without one.

`ProofRowSettlement.Settle` does the same for a `check` row: a row no node answered has no verdict,
execution or path (refused: `complete`, the refusal policy ran in full; without a result:
`partial`); two machines that gave the same answer settle a row, whether it went out again for want
of an answer (a repair) or to be checked again (a re-check); an acceptance a re-check finds against
the first answer or does not repeat, and answers that split or are short, go to three more machines, and two of those
that agree with no tie settle it; where they do not, the row keeps its answer on one machine's word
when nothing contradicts it, and is `disputed` otherwise; the verdict stays the elaborator's and
`counted` is `verified` only when the confirmation is `confirmed`.

`ProofAnswerKey` is the one place that says when two answers are the same: the verdict, the axioms
as a set, and for an accepted item the export's SHA-256. Times, heartbeats, messages and the path
are no part of it. Two answers that differ contradict each other unless both can be right: on either
side of the budget they are a flip, reported apart and never a lie, and an acceptance whose export
could not be made contradicts no other acceptance on the same axioms.

`ProofSample` draws the samples of a run: which settled rows on one machine's word are checked again,
the accepted ones and the others in two samples of their own, and with `confirm: sample` which
accepted ones are confirmed. A row's rank is a SHA-256 over the sample's purpose, the
run's seed and the row's index, and the rows of the lowest ranks are the sample: whoever has the
seed, which the report names, makes it again. Each sample of re-checks takes at least
`LEAST_RECHECKS` (50) rows, or all of them; `MostRechecked` is what the two take together at most.

`ProofPresenceRules` is the one place that says which members a state leaves out: what a step
computes is null when the step never ran or no copy of it completed, and a row without a path or
whose process did not complete has no heartbeats. A test holds the settlement to these rules over
every combination of stage state, copy agreement, binding, refusal and execution failure.

## The documents

The documents a lab reads are written by the writers under `Writing`, each from the model's
settled state and the run's data, in one fixed member order, compact, a time with at most three
decimals and a count by word naming every word of its list:

| Document | Writer | Written from |
|---|---|---|
| `proof-results/1` | `ProofResultsWriter` | a row's settled state (`ProofResultsRowData`): every word from `ProofRowSettlement`, what `ProofPresenceRules.Row` leaves out written null, `none` or empty; each row counted into the run's `ProofCheckTally` as it is written |
| `proof-certificate/1` | `ProofCertificateWriter` | the certificate as `ProofCertificateDocument.Settle` makes it of the run's data and the settled state: every word, count and fixed sentence from the settlement, every member the presence rules leave out null; anything else is refused |
| `proof-report/1` | `ProofReportWriter` | a `check` run's tally, with its samples' seed and the bytes it moved (`ProofCheckRunData`), or a `replay`'s certificate and its copies' results, numbered, never a machine |
| `proof-integrity/1` | `ProofIntegrityWriter` | the same tally or settled steps, and the run's ledger (`ProofIntegrityData`); the alarms of a `replay` are its settlement's |
| `proof-provenance/1` | `ProofProvenanceWriter` | what the run ran with (`ProofProvenanceData`), the profile, the options as resolved |
| `proof-profile/1` | `ProofProfileWriter` | a `ProofProfileData` |
| `proof-capabilities/1` | `ProofCapabilitiesWriter` | what the controller states (`ProofCapabilitiesData`), and the model's own defaults, ceilings, limits and every closed list of words |

A reader's recipe is data: each step (`ProofCertificateRecipeStepData`) names its program and
version, its arguments one an entry, the digests it reads and its resources, and in members of its
own the platforms it is for, its folder, its variables (`ProofCertificateVariableData`), the file
its standard output goes to, the files it holds to their digests (`ProofCertificateCheckData`) and
the verification it repeats. `ProofCertificateCommand` derives a step's line of a POSIX shell from
those members alone, every value that is not a plain word between single quotes; the certificate's
`commands` are those lines.

A writer refuses what is not the contract's before it writes a byte (`ProofDocumentException`: a
row out of the set's order or without the answer its settlement names, a certificate that is not
what its state makes of it). A message is never refused, since it can carry what a stranger wrote:
`ProofDocumentText` cuts it to 1,024 characters and writes a fixed sentence in place of one that
still names an absolute path of a machine (the controller normalises every message before it
keeps it: the known roots become tokens, other absolute paths their last part).

`ProofDocumentsValidator` holds the documents of one run to each other where a schema cannot: the
report counts the rows the results carry, no acceptance is counted verified without its
confirmation, `counted` follows from the verdict and the confirmation, `fully_confirmed` and the
alarms follow from the rows, the disputes are the rows' own, the samples are those the report's seed
chooses, a certificate claims two kernels only when nanoda settled acceptance, the alarms, the
outcome and the sentences agree with the stages and the kernels, one binding throughout, the
provenance names the certificate's profile and versions, a certificate's commands are the lines
`ProofCertificateCommand` derives from its recipe, and no message names a path. It reads documents
of any shape without an exception; each violation names its rule by a fixed word. The rows of a
`check` run are read once and not kept, so a run of any size can be held to its report from the
file.

The schemas of what a lab writes are under `docs/`: a line of a `check` item set
(`proof-items.schema.json`), a `replay`'s manifest (`proof-replay-manifest.schema.json`) and its
challenge (`proof-challenge.schema.json`), with the bounds of `ProofInputLimits`. Each schema's `$id`
is a name, not an address that answers, and stays. The schemas of what a lab reads,
the pages an application starts from and the examples the writers wrote are in the controller
package's [`docs/`](https://github.com/OmnibusCloud/Controllers/tree/main/Proof/OutWit.Controller.AI.Proof/docs).

### The job documents

The options, the preflights and the diagnostics are published into the platform's job document
vocabulary: `proof.checkOptions@1`, `proof.replayOptions@1`, `proof.checkPreflight@1`,
`proof.replayPreflight@1`, `proof.diagnostics@1`, and `proof.count@1`, `proof.refusal@1` and
`proof.cap@1`, which the preflights are made of. A build writes the vocabulary's schema and its
Python and C++ bindings into `Documents/` (`proof.schema.json`, `proof_documents.py`,
`proof_documents.hpp`), packed under `documents/`; on the build server the build holds the
committed files to the types instead and fails on a file that is not what they give. The options
refuse a member they do not have.
