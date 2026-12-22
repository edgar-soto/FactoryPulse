#!/usr/bin/env python3
"""Measure sequential local API page retrieval, with actual CSV and HTML results.

Uses the existing MetroPT-3 sample in PostgreSQL. No imports or database writes.
"""
import argparse
import csv
import html
import json
import math
import platform
import statistics
import time
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import urlopen

BASE = "http://127.0.0.1:5080/api/measurements"
SIZES = (100, 1000)
TARGET_MS = 2000.0


def measure(size):
    url = BASE + "?" + urlencode(dict(equipmentId="COMPRESSOR-001",
                                        metric="oil_temperature", limit=size, offset=0))
    start = time.perf_counter()
    with urlopen(url, timeout=30) as response:
        raw = response.read()
        status = response.status
    elapsed = time.perf_counter() - start
    body = json.loads(raw)
    items = body["items"]
    if status != 200 or body["count"] != size or len(items) != size:
        raise RuntimeError(f"Expected {size} readings, got HTTP {status}, {len(items)}. Import the sample first.")
    if body["offset"] != 0 or body["limit"] != size:
        raise RuntimeError("Response pagination metadata does not match request.")
    if any(i["equipmentId"] != "COMPRESSOR-001" or i["metricKey"] != "oil_temperature" for i in items):
        raise RuntimeError("Unexpected equipment or metric in response.")
    if any((a["recordedAt"], a["id"]) >= (b["recordedAt"], b["id"]) for a, b in zip(items, items[1:])):
        raise RuntimeError("Response readings are not strictly ordered.")
    return elapsed, len(raw), len(items)


def summarize(rows, size):
    times = [row["elapsed_ms"] for row in rows if row["page_size"] == size]
    ordered = sorted(times)
    return {
        "page_size": size, "requests": len(times),
        "median_ms": statistics.median(times),
        "p95_ms": ordered[math.ceil(.95 * len(ordered)) - 1],
        "max_ms": max(times),
        "readings_per_s": size * len(times) / (sum(times) / 1000),
        "within_target": sum(t < TARGET_MS for t in times),
    }


def create_html(path, summaries, stamp, reps):
    # All bars have a shared zero-based scale within each metric.
    latency_max = max(s["p95_ms"] for s in summaries) * 1.15
    rate_max = max(s["readings_per_s"] for s in summaries) * 1.15
    bars = []
    for title, key, maximum, unit in (
        ("95th-percentile response time", "p95_ms", latency_max, "ms"),
        ("Sequential returned-reading throughput", "readings_per_s", rate_max, "readings/s")
    ):
        block = [f"<h2>{title}</h2>"]
        for s in summaries:
            val = s[key]
            block.append(f'<div class="bar-row"><span>{s["page_size"]:,} readings/page</span>'
                         f'<div class="track"><div class="fill" style="width:{100*val/maximum:.4f}%"></div></div>'
                         f'<strong>{val:,.2f} {unit}</strong></div>')
        bars.append("".join(block))
    lines = "".join(
        f'<tr><td>{s["page_size"]:,}</td><td>{s["requests"]}</td>'
        f'<td>{s["median_ms"]:,.2f}</td><td>{s["p95_ms"]:,.2f}</td><td>{s["max_ms"]:,.2f}</td>'
        f'<td>{s["readings_per_s"]:,.2f}</td><td>{s["within_target"]}/{s["requests"]}</td></tr>'
        for s in summaries
    )
    path.write_text(f"""<!doctype html><html lang="en"><head><meta charset="utf-8">
<title>FactoryPulse performance evaluation</title><style>
body{{font:16px system-ui,sans-serif;margin:32px auto;max-width:1100px;padding:0 24px;color:#183246;background:#f3f6f8}}
h1{{font-size:30px}}h2{{font-size:20px;margin-top:28px}}table{{border-collapse:collapse;width:100%;background:white}}
td,th{{padding:12px;text-align:right;border-bottom:1px solid #d8e1e7}}th{{background:#dbe7ed;text-align:right}}
.bar-row{{display:grid;grid-template-columns:160px 1fr 160px;gap:16px;align-items:center;margin:15px 0}}
.track{{background:#e0e8ed;height:25px}}.fill{{background:#19758d;height:25px}}
.bar-row strong{{text-align:right}}p{{line-height:1.5;color:#475f70}}
</style></head><body><h1>FactoryPulse — local performance evaluation</h1>
<p>Recorded {html.escape(stamp)} · {reps} sequential measured requests per page size · three warm-ups per page size excluded.</p>
<table><thead><tr><th>Readings/page</th><th>Requests</th><th>Median (ms)</th><th>p95 (ms)</th><th>Max (ms)</th><th>Readings/s</th><th>&lt;2 s</th></tr></thead><tbody>{lines}</tbody></table>
{''.join(bars)}<p>Latency includes the local HTTP request and response-body transfer, excluding JSON decoding and validation. Throughput is the total readings returned divided by total measured request time, not ingestion throughput or concurrent server capacity. Fixed first pages may benefit from caching. No browser render time, load test, or production SLA is implied.</p></body></html>""", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repetitions", type=int, default=20)
    parser.add_argument("--output", type=Path, default=Path.home() / "Downloads/FactoryPulse-Evaluation")
    args = parser.parse_args()
    if not 5 <= args.repetitions <= 100:
        parser.error("Choose 5 to 100 repetitions.")
    results = []
    started_at = datetime.now(timezone.utc).isoformat(timespec="seconds")
    print("FactoryPulse — local sequential API performance")
    print(f"Timestamp: {started_at} | {platform.system()} {platform.machine()} | Python {platform.python_version()}")
    print(f"Three warm-up requests excluded per size; {args.repetitions} measured per size.")
    for size in SIZES:
        for _ in range(3):
            measure(size)
        for run in range(1, args.repetitions + 1):
            elapsed, byte_count, count = measure(size)
            results.append(dict(page_size=size, run=run, elapsed_ms=elapsed*1000,
                                response_bytes=byte_count, readings=count))
    summaries = [summarize(results, size) for size in SIZES]
    print(f"{'Page size':>10} {'Requests':>9} {'Median ms':>11} {'p95 ms':>10} {'Max ms':>10} {'Readings/s':>13} {'<2s':>8}")
    for s in summaries:
        print(f"{s['page_size']:>10,} {s['requests']:>9} {s['median_ms']:>11.2f} "
              f"{s['p95_ms']:>10.2f} {s['max_ms']:>10.2f} {s['readings_per_s']:>13.2f} "
              f"{s['within_target']:>3}/{s['requests']:<4}")
    args.output.mkdir(parents=True, exist_ok=True)
    for name, rows in (("request-times.csv", results), ("summary.csv", summaries)):
        with (args.output / name).open("w", newline="", encoding="utf-8") as file:
            writer = csv.DictWriter(file, fieldnames=rows[0].keys())
            writer.writeheader()
            writer.writerows(rows)
    create_html(args.output / "performance-report.html", summaries, started_at, args.repetitions)
    print("HTTP status, returned count, metric, equipment and ordering assertions passed.")
    print("Read-only. These are local single-client measurements, not production scalability results.")
    print(f"Saved actual results and visualization: {args.output}")


if __name__ == "__main__":
    main()
