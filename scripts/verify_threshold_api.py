#!/usr/bin/env python3
"""Verify derived flags on the original local MetroPT-3 sample (default 60 C limit)."""
import argparse
import json
import math
from collections import Counter
from urllib.parse import urlencode
from urllib.request import urlopen

URL = "http://127.0.0.1:5080/api/measurements"


def fetch(metric, offset=0, limit=1000):
    params = dict(equipmentId="COMPRESSOR-001", metric=metric, offset=offset, limit=limit)
    with urlopen(URL + "?" + urlencode(params), timeout=30) as response:
        assert response.status == 200
        body = json.load(response)
    assert body["offset"] == offset and body["limit"] == limit
    assert body["count"] == len(body["items"]) <= limit
    return body


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--limit", type=float, default=60.0, help="Configured oil temperature threshold")
    args = parser.parse_args()
    if not math.isfinite(args.limit):
        parser.error("threshold must be finite")
    counts = Counter()
    examples = {}
    offset = 0
    previous = None
    while True:
        page = fetch("oil_temperature", offset)
        for item in page["items"]:
            assert item["equipmentId"] == "COMPRESSOR-001"
            assert item["metricKey"] == "oil_temperature" and item["unit"] == "°C"
            assert math.isfinite(item["value"])
            key = (item["recordedAt"], item["id"])
            assert previous is None or key > previous, "Unexpected order or duplicate"
            previous = key
            expected = "above_threshold" if item["value"] > args.limit else "within_threshold"
            assert item["condition"] == expected, item
            assert item["upperThreshold"] == args.limit, item
            counts[expected] += 1
            examples.setdefault(expected, item)
        offset += page["count"]
        assert offset <= 10000, "Expected original sample only"
        if not page["hasMore"]:
            break
        assert page["count"] > 0, "Empty page with hasMore=true"
    assert offset == 10000, f"Expected 10000 oil readings, got {offset}"
    if args.limit == 60.0:
        assert counts["within_threshold"] > 0 and counts["above_threshold"] > 0
    print(f"Oil temperature: {offset} readings checked; demonstration limit {args.limit:g} °C")
    for condition, count in sorted(counts.items()):
        item = examples[condition]
        print(f"  {condition}: {count}")
        print(f"  Example: {item['recordedAt']} | {item['value']:.6g} °C | {condition}")
    for metric in ("motor_current", "pneumatic_panel_pressure"):
        page = fetch(metric, limit=3)
        assert page["count"] == 3
        for item in page["items"]:
            assert item["metricKey"] == metric
            assert item["condition"] == "not_evaluated" and item["upperThreshold"] is None, item
        print(f"{metric}: 3 readings checked | not_evaluated | upperThreshold=null")
    print("PASS: all threshold HTTP content assertions passed.")
    print("Read-only verification; no measurements were inserted or updated.")


if __name__ == "__main__":
    main()
