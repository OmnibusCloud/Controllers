"""The golden set's rows of several platforms, side by side.

    compare.py <rows.jsonl>...      each file named <platform>.jsonl

Each platform's job already held every item to the verdict of the committed list (flips aside):
this compares the platforms with each other, item by item. It prints the counts of every
platform, every item whose verdict or execution differs between two platforms (a flip near a
budget among them), and how often the heartbeat counts of the solution are equal. Differences are
reported, never counted: the script always ends with 0.
"""
from __future__ import annotations

import json
import os
import sys


def read(path: str) -> dict:
    with open(path, encoding="utf-8") as handle:
        return {row["id"]: row for row in (json.loads(line) for line in handle if line.strip())}


def word(row: dict) -> str:
    if row.get("verdict") is None:
        return "refused"
    return row["verdict"] if row["execution"] == "completed" else row["execution"]


def main() -> int:
    platforms = {os.path.splitext(os.path.basename(path))[0]: read(path) for path in sys.argv[1:]}
    for name, rows in platforms.items():
        counts = {}
        for row in rows.values():
            counts[word(row)] = counts.get(word(row), 0) + 1
        print(f"{name}: {len(rows)} items: " + ", ".join(f"{key} {value}" for key, value in sorted(counts.items())))

    names = sorted(platforms)
    for index, first in enumerate(names):
        for second in names[index + 1:]:
            a, b = platforms[first], platforms[second]
            common = sorted(set(a) & set(b))
            differ = [item for item in common if word(a[item]) != word(b[item])]
            counted = [item for item in common if a[item].get("heartbeats") is not None and b[item].get("heartbeats") is not None]
            equal = [item for item in counted if a[item]["heartbeats"] == b[item]["heartbeats"]]
            widest = max((abs(a[item]["heartbeats"] - b[item]["heartbeats"]) for item in counted), default=0)
            accepted = [item for item in common if word(a[item]) == "accepted" and word(b[item]) == "accepted"]
            same_term = [item for item in accepted if a[item].get("value_hash") and a[item].get("value_hash") == b[item].get("value_hash")]
            print(f"{first} against {second}: {len(common)} items in common, {len(common) - len(differ)} the same verdict; "
                  f"heartbeats the same on {len(equal)} of {len(counted)} (widest difference {widest}); "
                  f"the same proof term (hash) on {len(same_term)} of {len(accepted)} accepted on both")
            for item in differ:
                print(f"  {item}: {word(a[item])} on {first} ({a[item].get('heartbeats')} heartbeats), "
                      f"{word(b[item])} on {second} ({b[item].get('heartbeats')} heartbeats)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
