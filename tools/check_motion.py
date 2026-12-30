"""Check foot support and stair releases in an AutoTour trace, optionally against a control."""

import argparse
import csv
from itertools import groupby
from math import dist
from statistics import mean


def read_trace(path):
    with open(path, newline="", encoding="utf-8-sig") as file:
        frames = list(csv.DictReader(file))
    if not frames or any(int(f["frame"]) != i for i, f in enumerate(frames)):
        raise ValueError(f"{path} has missing frames")
    return frames


def slip(frames, stance, side):
    def point(i, joint):
        return [float(frames[i][joint + axis]) for axis in "xyz"]

    return max(dist(point(stance[0], k), point(i, k))
               for k in (side, side + "t") for i in stance) * 1000


def stair_releases(frames):
    """Peak palm travel relative to the body over the last 0.6 s of each 30 Hz stair walk."""
    def palm(i, side):
        f = frames[i]
        return [float(f[side + "h" + k]) - float(f[k]) for k in "xyz"]

    def walking(i):
        return frames[i]["view"] == "player" and frames[i]["keys"] == "W"

    peaks = []
    for held, run in groupby(range(len(frames)), walking):
        indices = list(run)
        if held and len(indices) > 18:
            peaks.append(max((dist(palm(i - 1, side), palm(i, side)), i, side)
                             for i in indices[-18:] for side in "lr"))
    if len(peaks) != 2:
        raise ValueError("Expected the ascent and descent of the traverse route")
    return peaks


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", help="steps.csv or traverse.csv from the new run")
    parser.add_argument("--control", help="same sequence, body, world and inputs")
    args = parser.parse_args()
    frames = read_trace(args.trace)
    samples = []
    for side in ("l", "r"):
        for planted, run in groupby(range(len(frames)), lambda i: frames[i]["plant" + side.upper()]):
            stance = list(run)
            if planted == "True" and len(stance) > 1:
                samples.append((stance, side))
    if len(samples) < 10:
        raise ValueError("Too few consecutive support intervals")
    print(f"{len(samples)} stances, {sum(len(s) for s, _ in samples)} loaded frames")
    if any(f["keys"] == "W+Space" for f in frames) and not any(f["barrier"] == "True" for f in frames):
        raise ValueError("Low barrier was not detected")
    for path in (args.control, args.trace):
        if not path:
            continue
        take = read_trace(path)
        fields = ("view", "keys", "aim", "fire")
        if len(take) != len(frames) or any(t[k] != f[k] for t, f in zip(take, frames) for k in fields):
            raise ValueError("Control does not match the capture")
        shifts = [slip(take, s, side) for s, side in samples]
        peak = max(shifts)
        s, side = samples[shifts.index(peak)]
        print(f"{path}  mean {mean(shifts):.2f} mm, peak {peak:.2f} mm at {s[0]}-{s[-1]} ({side})")
    if any(f["barrier"] == "True" for f in frames):
        for travel, frame, side in stair_releases(frames):
            print(f"Stair release peak {travel * 100:.1f} cm at {frame} ({side})")
            if travel >= .20:
                raise ValueError("Hand jumped at the end of the rail")
    return int(peak >= 30)


if __name__ == "__main__":
    raise SystemExit(main())
