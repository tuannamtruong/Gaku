#!/usr/bin/env python3
"""Read-only traffic against the Gaku API, to fill the Prometheus and Grafana panels.

What it sends:
- Normal requests: a weighted random mix of /api/health, the trail list, trail by id (real ids taken from /api/trails at startup), nearby search (PostGIS) and text search.
- Errors on purpose: a random id (404), nearby search with no query parameters (400) and a route that doesn't exist (404). These give your status-code panels something besides 200s.
- Load profile: steady sends --rps all the time; waves repeats a 10-minute cycle of ramp, hold, spike, hold and quiet, so graphs have a shape. See PROFILES.
- Output: every 5 seconds the phase, the target rate, the rate actually sent and the count of responses by status code; a total when it stops.

Skips /api/map/*: those call Nominatim and Overpass, which rate-limit.

Usage:
  scripts/api-traffic.py                          # http://localhost:8080, 5 req/s until Ctrl+C
  scripts/api-traffic.py http://gaku.local --rps 20 --duration 300
  scripts/api-traffic.py http://localhost:8082 --profile waves   # minikube API port-forward, see docs/operations/monitoring.md §5
  python3 -B -m doctest scripts/api-traffic.py    # check phase_at
"""
import argparse
import json
import random
import threading
import time
import urllib.error
import urllib.request
import uuid
from collections import Counter
from concurrent.futures import ThreadPoolExecutor

TERMS = ["alp", "lake", "peak", "ridge", "valley", "tour", "xyz"]

# Phases as (name, seconds, factor at start, factor at end); the factor multiplies --rps.
PROFILES = {
    "steady": [("steady", 60, 1, 1)],
    "waves": [
        ("ramp", 120, 0, 1),
        ("hold", 180, 1, 1),
        ("spike", 60, 4, 4),
        ("hold", 120, 1, 1),
        ("quiet", 120, 0, 0),
    ],
}


def phase_at(profile, t):
    """Phase name and rate factor t seconds into the run; the profile repeats.

    >>> phase_at(PROFILES["waves"], 60)
    ('ramp', 0.5)
    >>> phase_at(PROFILES["waves"], 330)
    ('spike', 4.0)
    >>> phase_at(PROFILES["waves"], 599)
    ('quiet', 0.0)
    >>> phase_at(PROFILES["waves"], 600 + 60)
    ('ramp', 0.5)
    """
    t %= sum(p[1] for p in profile)
    for name, seconds, start, end in profile:
        if t < seconds:
            return name, start + (end - start) * t / seconds
        t -= seconds


def get(url):
    try:
        with urllib.request.urlopen(url, timeout=10) as r:
            return r.status, r.read()
    except urllib.error.HTTPError as e:
        return e.code, b""
    except OSError as e:
        return type(e).__name__, b""


def pick(ids):
    lat, lon = random.uniform(43, 48), random.uniform(5, 16)  # roughly the Alps
    return random.choices([
        "/api/health",
        "/api/trails",
        f"/api/trails/{random.choice(ids)}" if ids else "/api/trails",
        f"/api/trails/{uuid.uuid4()}",  # 404
        f"/api/trails/nearby?lat={lat:.4f}&lon={lon:.4f}&radiusKm={random.choice([10, 50, 200])}",
        f"/api/trails/search?q={random.choice(TERMS)}",
        "/api/trails/nearby",  # 400, missing query params
        "/api/does-not-exist",  # 404, no route
    ], weights=[2, 3, 4, 1, 3, 3, 1, 1])[0]


def main():
    p = argparse.ArgumentParser()
    p.add_argument("base", nargs="?", default="http://localhost:8080")
    p.add_argument("--rps", type=float, default=5, help="rate at factor 1 of the profile")
    p.add_argument("--profile", choices=PROFILES, default="steady")
    p.add_argument("--workers", type=int, default=8, help="most requests in flight at once")
    p.add_argument("--duration", type=float, default=0, help="seconds, 0 = until Ctrl+C")
    a = p.parse_args()
    base = a.base.rstrip("/")
    profile = PROFILES[a.profile]

    status, body = get(f"{base}/api/trails")
    if status != 200:
        raise SystemExit(f"GET {base}/api/trails -> {status}")
    ids = [t["id"] for t in json.loads(body)]
    phases = ", ".join(f"{n} {s}s" for n, s, _, _ in profile)
    print(f"{len(ids)} trails, {a.rps} req/s, profile {a.profile} ({phases}), {a.workers} workers against {base}")

    counts, lock = Counter(), threading.Lock()
    pool, free = ThreadPoolExecutor(a.workers), threading.Semaphore(a.workers)

    def send():
        try:
            status, _ = get(base + pick(ids))
            with lock:
                counts[status] += 1
        finally:
            free.release()

    # Every 10ms, add the requests due since the last tick and hand them to free workers. The credit
    # is capped, so after the workers were all busy at most one batch of --workers goes out at once.
    t0 = time.monotonic()
    deadline = t0 + a.duration if a.duration else float("inf")
    credit, prev, sent, since = 0.0, t0, 0, t0
    try:
        while (now := time.monotonic()) < deadline:
            name, factor = phase_at(profile, now - t0)
            credit = min(credit + a.rps * factor * (now - prev), a.workers)
            prev = now
            while credit >= 1 and free.acquire(blocking=False):
                credit -= 1
                pool.submit(send)
            if now - since >= 5:
                with lock:
                    total, snapshot = sum(counts.values()), dict(counts)
                print(f"{time.strftime('%H:%M:%S')} {name:<6} target {a.rps * factor:5.1f} req/s,"
                      f" sent {(total - sent) / (now - since):5.1f} req/s  {snapshot}", flush=True)
                sent, since = total, now
            time.sleep(0.01)
    except KeyboardInterrupt:
        pass
    finally:
        pool.shutdown(cancel_futures=True)
    print(f"total {sum(counts.values())}: {dict(counts)}")


if __name__ == "__main__":
    main()
