"""The golden confirmations of every part, counted per platform.

    confirmations.py --platforms linux-x64,win-x64 --accepted 333 <rows.jsonl>...

Each file holds the rows of one part of one platform (`<platform>.jsonl`, or `<platform>.<n>.jsonl`
for a part of several), one row an item the list holds to `accepted`. For each platform the rows of
its parts together must name every such item once; every item the check accepted must be
confirmed; an item the check did not accept must be a flip at its budget. The counts, the times and
the memory of the confirmations are printed. Any other row, a platform without rows, or a count
that differs fails.
"""
import argparse
import json
import os
import statistics
import sys


def platform_of(path: str) -> str:
    return os.path.basename(path).split(".")[0]


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--platforms", required=True)
    parser.add_argument("--accepted", type=int, required=True)
    parser.add_argument("rows", nargs="*")
    options = parser.parse_args()

    by_platform: dict[str, list[dict]] = {}
    for path in options.rows:
        with open(path, encoding="utf-8") as handle:
            by_platform.setdefault(platform_of(path), []).extend(json.loads(line) for line in handle if line.strip())

    failures = []
    for platform in options.platforms.split(","):
        rows = by_platform.get(platform, [])
        ids = [row["id"] for row in rows]
        confirmed = [row for row in rows if row.get("confirmation") == "confirmed"]
        flips = [row for row in rows if row.get("verdict") == "budget"]
        wrong = [row for row in rows if row.get("verdict") != "budget" and row.get("confirmation") != "confirmed"]
        print(f"{platform}: {len(rows)} rows, {len(confirmed)} confirmed, {len(flips)} flips (budget), {len(wrong)} not confirmed")
        if confirmed:
            seconds = sorted(row["seconds"] for row in confirmed)
            peaks = sorted(row["peak_memory"] for row in confirmed)
            print(f"  a confirmation, seconds: median {statistics.median(seconds):.1f}, 90th percentile {seconds[len(seconds) * 9 // 10]:.1f}, most {seconds[-1]:.1f}")
            print(f"  its peak memory, MiB: median {int(statistics.median(peaks)) >> 20}, 90th percentile {peaks[len(peaks) * 9 // 10] >> 20}, most {peaks[-1] >> 20}")
        for row in wrong:
            print(f"  {row['id']}: {row.get('verdict')}, {row.get('confirmation')} {row.get('code')} ({row.get('execution')}, {row.get('refusal')}) {row.get('problem') or ''}")
        if len(rows) != options.accepted:
            failures.append(f"{platform}: {len(rows)} rows, the list holds {options.accepted} items to accepted")
        if len(set(ids)) != len(ids):
            failures.append(f"{platform}: an item has more than one row")
        if wrong:
            failures.append(f"{platform}: {len(wrong)} items the check accepted are not confirmed")
        if len(confirmed) + len(flips) != options.accepted:
            failures.append(f"{platform}: {len(confirmed)} confirmed and {len(flips)} flips are not {options.accepted}")

    for failure in failures:
        print(f"::error::{failure}")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
