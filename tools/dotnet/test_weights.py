#!/usr/bin/env python3
"""Rewrites tools/dotnet/test-weights.txt from .trx results, so tools/test.sh deals the classes out evenly.

Usage: test_weights.py <results.trx>...   (classes not in the results keep their old weight)
"""
import collections
import pathlib
import sys
import xml.etree.ElementTree as ET

path = pathlib.Path(__file__).with_name("test-weights.txt")
weights = {}
if path.exists():
    for line in path.read_text().splitlines():
        seconds, name = line.split()
        weights[name] = int(seconds)
spent = collections.Counter()
for f in sys.argv[1:]:
    root = ET.parse(f).getroot()
    owner = {}
    for t in root.iter():
        if t.tag.endswith("}UnitTest"):
            for m in t:
                if m.tag.endswith("}TestMethod"):
                    owner[t.get("id")] = m.get("className").split(",")[0].rsplit(".", 1)[-1]
    for r in root.iter():
        if r.tag.endswith("}UnitTestResult"):
            h, m, s = (r.get("duration") or "0:0:0").split(":")
            spent[owner[r.get("testId")]] += int(h) * 3600 + int(m) * 60 + float(s)
for name, seconds in spent.items():
    weights[name] = max(1, round(seconds))
path.write_text("".join(f"{s} {n}\n" for n, s in sorted(weights.items(), key=lambda x: (-x[1], x[0]))))
