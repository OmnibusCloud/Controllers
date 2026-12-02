"""The golden set's rows of the paths and the platforms, side by side.

    compare.py --platforms <platform>[,<platform>...] [--items <count>] <rows.jsonl>...

The rows of one platform come in three files: <platform>.jsonl (the fresh path, with the export
of every accepted item), <platform>-pool.jsonl (the pool, with the exports the pool path made) and
<platform>-challenges.jsonl (one row for every challenge key, with the challenge's export). A part
of the set run by a job of its own writes <platform>.<part>.jsonl, and the parts are read as one;
with --items the fresh path of every platform named must hold that many items. Each
platform's jobs already held every item to the verdict of the committed list (flips aside); this
compares the paths and the platforms with each other:

- the fresh path of every platform against every other, item by item: the same verdict;
- the pool against the fresh path of its platform, item by item: the same verdict;
- the export of every item accepted on the fresh path: there on every platform and the same
  bytes (the same SHA-256) on every platform and on both paths;
- the challenges: the same keys on every platform, each with the same verdict and, where it was
  exported, the same SHA-256.

It prints the counts, how often the heartbeat counts are equal, and every difference. Any
difference, and any platform named whose rows are missing, ends it with 1.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys


def read(path: str, key: str = "id") -> dict:
    with open(path, encoding="utf-8") as handle:
        return {row[key]: row for row in (json.loads(line) for line in handle if line.strip())}


def word(row: dict) -> str:
    if row.get("verdict") is None:
        return "refused"
    return row["verdict"] if row["execution"] == "completed" else row["execution"]


def compare_words(label: str, a: dict, b: dict, differences: list) -> None:
    common = sorted(set(a) & set(b))
    differ = [item for item in common if word(a[item]) != word(b[item])]
    counted = [item for item in common if a[item].get("heartbeats") is not None and b[item].get("heartbeats") is not None]
    equal = [item for item in counted if a[item]["heartbeats"] == b[item]["heartbeats"]]
    accepted = [item for item in common if word(a[item]) == "accepted" and word(b[item]) == "accepted"]
    same_term = [item for item in accepted if a[item].get("value_hash") and a[item].get("value_hash") == b[item].get("value_hash")]
    print(f"{label}: {len(common)} items in common, {len(common) - len(differ)} the same verdict; "
          f"heartbeats the same on {len(equal)} of {len(counted)}; the same proof term (hash) on {len(same_term)} of {len(accepted)} accepted on both")
    for item in differ:
        differences.append(f"{label}: {item}: {word(a[item])} against {word(b[item])}")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--platforms", required=True, help="the platforms whose rows must all be there, separated by commas")
    parser.add_argument("--items", type=int, default=0, help="how many items every platform's fresh path must hold; 0: not held")
    parser.add_argument("rows", nargs="*")
    options = parser.parse_args()
    differences: list = []

    fresh, pool, challenges = {}, {}, {}
    for path in sorted(options.rows):
        # A part of the set, <name>.<part>, is read into its whole.
        name = re.sub(r"\.\d+$", "", os.path.splitext(os.path.basename(path))[0])
        if name.endswith("-challenges"):
            challenges.setdefault(name[:-len("-challenges")], {}).update(read(path, "key"))
        elif name.endswith("-pool"):
            pool.setdefault(name[:-len("-pool")], {}).update(read(path))
        else:
            fresh.setdefault(name, {}).update(read(path))
    expected = [name for name in options.platforms.split(",") if name]
    for platform in expected:
        for kind, rows in (("fresh", fresh), ("pool", pool), ("challenges", challenges)):
            if platform not in rows:
                differences.append(f"{platform}: no rows of the {kind} job")

    for platform, rows in sorted(fresh.items()):
        if options.items and platform in expected and len(rows) != options.items:
            differences.append(f"{platform}: the fresh path holds {len(rows)} items, not {options.items}")
        counts: dict = {}
        for row in rows.values():
            counts[word(row)] = counts.get(word(row), 0) + 1
        print(f"{platform}, fresh: {len(rows)} items: " + ", ".join(f"{key} {value}" for key, value in sorted(counts.items())))

    names = sorted(fresh)
    for index, first in enumerate(names):
        for second in names[index + 1:]:
            compare_words(f"fresh {first} against fresh {second}", fresh[first], fresh[second], differences)
    for platform in sorted(pool):
        if platform in fresh:
            compare_words(f"pool {platform} against fresh {platform}", pool[platform], fresh[platform], differences)

    # The solution exports: every item accepted on a fresh path has its export there, the same bytes everywhere.
    sources = [(f"fresh {name}", rows) for name, rows in sorted(fresh.items())] + [(f"pool {name}", rows) for name, rows in sorted(pool.items())]
    accepted = sorted({item for rows in fresh.values() for item, row in rows.items() if word(row) == "accepted"})
    same = 0
    compared = 0
    for item in accepted:
        digests = {}
        for label, rows in sources:
            row = rows.get(item)
            if row is None:
                continue
            if label.startswith("fresh") and word(row) == "accepted" and not row.get("export_sha256"):
                differences.append(f"{label}: {item} is accepted and has no export ({row.get('export_outcome')}: {row.get('export_reason')})")
                continue
            if row.get("export_sha256"):
                digests[label] = row["export_sha256"]
        if len(digests) >= 2:
            compared += 1
            if len(set(digests.values())) == 1:
                same += 1
            else:
                differences.append(f"the export of {item} differs: " + ", ".join(f"{label} {digest[:12]}" for label, digest in sorted(digests.items())))
    pool_exports = sum(1 for rows in pool.values() for row in rows.values() if row.get("export_sha256"))
    print(f"solution exports: {len(accepted)} items accepted on a fresh path; {compared} exported by two or more of "
          f"{', '.join(label for label, _ in sources)}, {same} of them the same bytes everywhere ({pool_exports} made on the pool path)")

    # The challenges: the same keys, verdicts and export digests on every platform.
    keys = sorted({key for rows in challenges.values() for key in rows})
    exported = 0
    same_challenges = 0
    for key in keys:
        rows = {platform: platform_rows.get(key) for platform, platform_rows in sorted(challenges.items())}
        missing = [platform for platform, row in rows.items() if row is None]
        if missing:
            differences.append(f"the challenge key {key[:16]} is missing on {', '.join(missing)}")
            continue
        verdicts = {word(row) for row in rows.values()}
        digests = {row.get("export_sha256") for row in rows.values()}
        if len(verdicts) > 1:
            differences.append(f"the challenge key {key[:16]}: " + ", ".join(f"{platform} {word(row)}" for platform, row in rows.items()))
        if any(digests):
            exported += 1
            if len(digests) == 1:
                same_challenges += 1
            else:
                differences.append(f"the challenge export of {key[:16]} differs: "
                                   + ", ".join(f"{platform} {(row.get('export_sha256') or 'none')[:12]}" for platform, row in rows.items()))
    print(f"challenge exports: {len(keys)} keys on {', '.join(sorted(challenges))}; {exported} exported, {same_challenges} of them the same bytes on every platform")

    print(f"differences: {len(differences)}")
    for difference in differences:
        print("  " + difference)
    return 1 if differences else 0


if __name__ == "__main__":
    sys.exit(main())
