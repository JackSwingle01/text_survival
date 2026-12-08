#!/usr/bin/env python3
"""Node quick tests stay quick: no test in the page's suites takes over 5 s, as no C# quick test does.

Usage: node_test_durations.py LOG [--max-seconds 5]
LOG is the output of `node --test --test-reporter=spec` (a line per test: "✔ name (123.4ms)").
Exit 1, with an ::error:: line per slow test, when any took longer.
"""

import argparse
import re
import sys

LINE = re.compile(r"^\s*[✔✖] (.+) \(([0-9.]+)ms\)\s*$")


def slow(log: str, max_seconds: float):
    found = []
    for line in log.splitlines():
        m = LINE.match(line)
        if m and float(m.group(2)) / 1000 > max_seconds:
            found.append((float(m.group(2)) / 1000, m.group(1)))
    return sorted(found, reverse=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("log")
    ap.add_argument("--max-seconds", type=float, default=5)
    args = ap.parse_args()
    with open(args.log, encoding="utf-8") as f:
        found = slow(f.read(), args.max_seconds)
    for secs, name in found:
        print(f"::error::{name} took {secs:.1f} s; a quick test takes at most {args.max_seconds:g} s")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
