# The golden set of check items

`list.tsv` names 646 items of the `check` mode: for each its id, how it was made, and the
SHA-256 of its challenge and of its solution. It holds no text. `fetch.py` rebuilds every text
from the pinned file of a public dataset (`../pins.env`) with the rules of `items.py`, and
refuses to write anything unless every text has the hash the list states. The texts are
written under `@Data/`, which is never committed.

## Source and licence

629 items are taken or derived from **NuminaMath-LEAN** (`project-numina/NuminaMath-LEAN`,
<https://huggingface.co/datasets/project-numina/NuminaMath-LEAN>), which its authors publish
under the **Apache License 2.0**. The column `licence` of the list says so row by row, the
column `uuid` names the dataset's row, and `field` the column of it the proof was taken from.
Comments were blanked; nothing else of a row was changed for an item of the classes `accepted`
and `natural`. An item of the class `made` is derived from one of those by the rule its row
names (`rule`, `base`, `other`, `param`).

17 items (`licence`: `own`) were written for the set and belong to this repository: closed
arithmetic facts, and a search that cannot end.

## The columns

| Column | |
|---|---|
| `id` | the item's name |
| `class` | `accepted`, `natural` (a row of the dataset as it is) or `made` |
| `rule`, `base`, `other`, `param` | for a made item: the rule, the item it was made from, a second item, a parameter |
| `uuid`, `field` | the dataset's row and the column of its proof |
| `challenge_sha256`, `solution_sha256` | the SHA-256 of the two texts, as UTF-8 |
| `licence` | the licence of the texts |
| `expect` | the verdict Lean 4.36.0 with Mathlib v4.36.0 gave the item when the set was chosen |
| `heartbeats` | the heartbeats its solution took then; empty where none was counted |
