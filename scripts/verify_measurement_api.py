#!/usr/bin/env python3
"""Verify the local retrieval API against the documented 10,000-row MetroPT-3 sample."""
import json
import math
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import urlopen

URL = "http://127.0.0.1:5080/api/measurements"
EQUIPMENT = "COMPRESSOR-001"


def request(label, params, expected_status=200):
    url = URL + ("?" + urlencode(params) if params else "")
    start = time.perf_counter()
    try:
        with urlopen(url, timeout=30) as response:
            status, body = response.status, json.load(response)
    except HTTPError as error:
        status, body = error.code, json.load(error)
    elapsed = time.perf_counter() - start
    if status != expected_status:
        raise AssertionError(f"{label}: expected HTTP {expected_status}, got {status}: {body}")
    if status == 200:
        assert body["count"] == len(body["items"]) <= body["limit"], label
        timing = "within target" if elapsed < 2 else "exceeds target"
        print(f"HTTP OK | {label}: HTTP {status}, {body['count']} items, hasMore={body['hasMore']}, {elapsed:.3f} s ({timing})")
    else:
        print(f"HTTP OK | {label}: HTTP {status}, {elapsed:.3f} s")
    return body


def main():
    default = request("Default page", {})
    assert default["count"] == 100 and default["hasMore"]
    assert default["limit"] == 100 and default["offset"] == 0

    params = {"equipmentId": EQUIPMENT, "metric": "oil_temperature", "limit": 3}
    first = request("Equipment and metric filtering", params)
    assert first["count"] == 3 and first["hasMore"]
    assert all(x["equipmentId"] == EQUIPMENT and x["metricKey"] == "oil_temperature" and x["unit"] == "°C" for x in first["items"])
    assert [x["recordedAt"] for x in first["items"]] == ["2020-02-01T00:00:00", "2020-02-01T00:00:10", "2020-02-01T00:00:19"]
    assert all(math.isclose(x["value"], v, rel_tol=1e-12) for x, v in zip(first["items"], [53.6, 53.675, 53.6]))

    second = request("Next page", {**params, "offset": 3})
    combined = request("Combined page", {**params, "limit": 6})
    assert second["count"] == 3 and second["offset"] == 3
    assert first["items"] + second["items"] == combined["items"]
    keys = [(x["recordedAt"], x["id"]) for x in combined["items"]]
    assert keys == sorted(keys) and len(set(keys)) == 6

    interval = request("Inclusive time interval", {"equipmentId": EQUIPMENT, "metric": "motor_current",
        "from": "2020-02-01T00:00:00", "to": "2020-02-01T00:00:10"})
    assert interval["count"] == 2 and not interval["hasMore"]
    assert [x["recordedAt"] for x in interval["items"]] == ["2020-02-01T00:00:00", "2020-02-01T00:00:10"]
    assert all(x["metricKey"] == "motor_current" and x["unit"] == "A" and math.isclose(x["value"], 0.04) for x in interval["items"])

    maximum = request("Maximum page size", {"limit": 1000})
    assert maximum["count"] == 1000 and maximum["hasMore"]
    empty = request("Unknown equipment", {"equipmentId": "NOT-FOUND"})
    assert empty["items"] == [] and not empty["hasMore"]
    last = request("Final page", {"metric": "oil_temperature", "offset": 9999, "limit": 3})
    assert last["count"] == 1 and not last["hasMore"]

    for label, invalid in [
        ("Unsupported metric", {"metric": "invalid"}),
        ("Excessive limit", {"limit": 1001}),
        ("Zero limit", {"limit": 0}),
        ("Negative offset", {"offset": -1}),
        ("Nonnumeric limit", {"limit": "abc"}),
        ("Reversed interval", {"from": "2020-02-02T00:00:00", "to": "2020-02-01T00:00:00"}),
        ("Timezone-bearing filter", {"from": "2020-02-01T00:00:00Z"}),
        ("Empty metric", {"metric": ""}),
        ("Repeated limit", [("limit", 2), ("limit", 3)]),
    ]:
        request(label, invalid, 400)
    print("All 17 HTTP scenarios and content assertions passed.")
    print("Timing observations are individual local requests, not a load benchmark.")


if __name__ == "__main__":
    main()
