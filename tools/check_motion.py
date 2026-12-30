"""Check foot support, hand travel and player responses in 30 Hz AutoTour traces."""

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


def palm_peak(frames, indices):
    """Measure relative to the moving player, without crossing a camera cut."""
    def palm(i, side):
        f = frames[i]
        return [float(f[side + "h" + k]) - float(f[k]) for k in "xyz"]

    return max((dist(palm(i - 1, side), palm(i, side)), i, side)
               for i in indices for side in "lr")


def stair_releases(frames):
    """Check the last 0.6 s of each stair walk."""
    def walking(i):
        return frames[i]["view"] == "player" and frames[i]["keys"] == "W"

    peaks = []
    for held, run in groupby(range(len(frames)), walking):
        indices = list(run)
        if held and len(indices) > 18:
            peaks.append(palm_peak(frames, indices[-18:]))
    if len(peaks) != 2:
        raise ValueError("Expected the ascent and descent of the traverse route")
    return peaks


def check_stair_view(frames):
    """A positive projection alone is insufficient if either boot lies outside the image."""
    for moving, group in groupby(frames, lambda f: f["view"] == "player" and f["keys"] == "W"):
        if not moving:
            continue
        walk = list(group)
        gaps = [float(f["railGap"]) for f in walk if float(f["railGap"]) >= 0]
        if len(gaps) < 30 or max(gaps) >= .01:
            raise ValueError(f"Stair contact missing or too far from the rail at {walk[0]['frame']}")
        print(f"Rail max {max(gaps) * 1000:.2f} mm over {len(gaps)} frames")
    for f in frames:
        if f["view"] != "player":
            continue
        for foot in ("vl", "vr"):
            x, y, z = (float(f[foot + k]) for k in "xyz")
            if not (.01 < x < .99 and .01 < y < .99 and z > 0):
                raise ValueError(f"Boot {foot} outside the follow shot at {f['frame']}")


def check_transitions(frames):
    guns = {"pistol", "shotgun", "assault_rifle"}
    for i, f in enumerate(frames):
        if i and frames[i - 1]["item"] == f["item"]:
            continue
        if f["action"] == "Chop":
            end, limit = 7, .205
        elif f["item"] in guns or (i and frames[i - 1]["item"] in guns):
            end, limit = 12, .17
        else:
            continue
        peak, frame, side = palm_peak(frames, range(max(i, 1), min(i + end, len(frames))))
        print(f"Change at {i} peak {peak * 100:.1f} cm at {frame} ({side})")
        if peak >= limit:
            raise ValueError(f"Hand jumped during the change at {i}")


def check_work(frames):
    walk = [(float(f["x"]), float(f["z"])) for f in frames
            if f["item"] == "jerrycan" and f["keys"] == "W"]
    if len(walk) < 2 or dist(walk[0], walk[-1]) < 3:
        raise ValueError("The player did not walk with the can")
    reach = [i for i, f in enumerate(frames) if f["action"] == "Reach"]
    if len(reach) < 2 or not any(f["action"] == "OpenDoor" for f in frames):
        raise ValueError("Missing the drawer or entrance reach")
    travel, frame, side = palm_peak(frames, reach[1:])
    print(f"Drawer peak {travel * 100:.1f} cm at {frame} ({side})")
    if travel >= .20:
        raise ValueError("Hand jumped during the pull")


def check_firearms(frames):
    # The input trace records the keys we sent. An unfocused player can ignore them.
    shooting = any(f["fire"] == "True" for f in frames)
    for gun in ("pistol", "shotgun", "assault_rifle"):
        states = {f["action"] for f in frames if f["item"] == gun}
        if "Reload" not in states or (shooting and "Shoot" not in states):
            raise ValueError(f"Missing firearm response for {gun}")
    print("All three weapons responded")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", help="motion reel CSV")
    parser.add_argument("--control", help="same sequence, body, world and inputs")
    args = parser.parse_args()
    frames = read_trace(args.trace)
    control = read_trace(args.control) if args.control else None
    fields = ("view", "keys", "aim", "fire")
    if control and (len(control) != len(frames) or any(t[k] != f[k] for t, f in zip(control, frames) for k in fields)):
        raise ValueError("Control does not match the capture")
    if frames[0]["view"] == "window":
        travel = dist(*([float(f[k]) for k in "xz"] for f in (frames[0], frames[-1])))
        if travel < 1 or frames[-1]["grounded"] != "True":
            raise ValueError("The survivor did not land beyond the window")
        print(f"Window crossing {travel:.2f} m")
        return
    if any(f["item"] == "jerrycan" for f in frames):
        if any(f["view"] == "right" for f in frames):
            return check_transitions(frames)
        return check_work(frames)
    if any(f["action"] == "Chop" for f in frames):
        return check_transitions(frames)
    if any(f["keys"] == "R" for f in frames):
        check_transitions(frames)
        return check_firearms(frames)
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
    for path, take in ((args.control, control), (args.trace, frames)):
        if not take:
            continue
        shifts = [slip(take, s, side) for s, side in samples]
        peak = max(shifts)
        s, side = samples[shifts.index(peak)]
        print(f"{path}  mean {mean(shifts):.2f} mm, peak {peak:.2f} mm at {s[0]}-{s[-1]} ({side})")
    if any(f["barrier"] == "True" for f in frames):
        if "railGap" in frames[0]:
            check_stair_view(frames)
        for travel, frame, side in stair_releases(frames):
            print(f"Stair release peak {travel * 100:.1f} cm at {frame} ({side})")
            if travel >= .20:
                raise ValueError("Hand jumped at the end of the rail")
    return int(peak >= 30)


if __name__ == "__main__":
    raise SystemExit(main())
