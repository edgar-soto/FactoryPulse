#!/usr/bin/env python3
"""Extract the first 10,000 data records, preserving original CSV fields."""
import argparse
import csv
from itertools import islice
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('source', type=Path)
parser.add_argument('destination', type=Path)
args = parser.parse_args()
if args.source.resolve() == args.destination.resolve():
    parser.error('source and destination must differ')
with args.source.open(newline='', encoding='utf-8-sig') as source:
    reader = csv.reader(source, strict=True)
    header = next(reader)
    rows = list(islice(reader, 10_000))
    if len(rows) != 10_000:
        parser.error(f'expected 10,000 rows, found {len(rows)}')
    with args.destination.open('x', newline='', encoding='utf-8') as destination:
        writer = csv.writer(destination)
        writer.writerow(header)
        writer.writerows(rows)
print(f'Wrote {len(rows)} records to {args.destination}')
