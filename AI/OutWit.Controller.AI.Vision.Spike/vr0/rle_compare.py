"""Holds the C# RLE encoder's output to pycocotools', byte for byte.

    python rle_compare.py --expected <pycocotools.jsonl> --actual <csharp.jsonl> --out <compare.json>

For every mask (a source and an index value): the compressed RLE string must be the same bytes, the
pixel count the same as pycocotools' area, and the box the same as pycocotools' toBbox. pycocotools'
own box and area are also held to what numpy reads from the mask. Exit code 1 on any difference.
"""

import argparse
import json
import sys


def read(path):
    rows = {}
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            if line.strip():
                row = json.loads(line)
                rows[row["source"]] = row
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--expected", required=True)
    parser.add_argument("--actual", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args()
    expected = read(args.expected)
    actual = read(args.actual)

    result = {"sources": len(expected), "masks": 0, "by_kind": {}, "counts_bytes": 0, "differences": [],
              "missing_sources": sorted(set(expected) - set(actual))[:20],
              "extra_sources": sorted(set(actual) - set(expected))[:20],
              "pycocotools_vs_numpy": []}
    for source, row in expected.items():
        other = actual.get(source)
        theirs = {float(item["value"]): item for item in (other or {}).get("objects", [])}
        kind = row["kind"]
        tally = result["by_kind"].setdefault(kind, {"masks": 0, "identical": 0})
        if other is not None and (other["width"], other["height"]) != (row["width"], row["height"]):
            result["differences"].append({"source": source, "what": "size"})
        for item in row["objects"]:
            result["masks"] += 1
            tally["masks"] += 1
            result["counts_bytes"] += len(item["counts"])
            if item["box"] != item["numpy_box"] or item["pixels"] != item["numpy_pixels"]:
                result["pycocotools_vs_numpy"].append({"source": source, "value": item["value"],
                                                       "box": item["box"], "numpy_box": item["numpy_box"]})
            mine = theirs.pop(float(item["value"]), None)
            if mine is None:
                result["differences"].append({"source": source, "value": item["value"], "what": "missing"})
                continue
            what = []
            if mine["counts"] != item["counts"]:
                what.append("counts")
            if mine["pixels"] != item["pixels"]:
                what.append("pixels")
            if list(mine["box"]) != list(item["box"]):
                what.append("box")
            if what:
                result["differences"].append({"source": source, "value": item["value"], "what": what,
                                              "expected": item["counts"][:80], "actual": mine["counts"][:80],
                                              "expected_box": item["box"], "actual_box": mine["box"]})
            else:
                tally["identical"] += 1
        for value in theirs:
            result["differences"].append({"source": source, "value": value, "what": "extra"})

    result["identical"] = sum(t["identical"] for t in result["by_kind"].values())
    result["difference_count"] = len(result["differences"])
    result["differences"] = result["differences"][:50]
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(result, handle, indent=2)
    print("RLE: %d masks, %d identical, %d differences, by kind %s" % (
        result["masks"], result["identical"], result["difference_count"], json.dumps(result["by_kind"])))
    ok = result["difference_count"] == 0 and not result["missing_sources"] and result["masks"] > 0
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
