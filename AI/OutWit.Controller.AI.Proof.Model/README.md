# OutWit.Controller.AI.Proof.Model

The model package of the OutWit Proof controller: Lean 4 proofs checked on machines that need
not trust each other.

This page describes **0.1.0**, which holds one thing: the reader of a Lean export and its
structural pre-check, with the verdict as a wire type. Nothing else of the controller exists
yet, and the package is not published.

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

The counts describe an accepted export; a refusal carries none (they are 0). A digest is there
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
