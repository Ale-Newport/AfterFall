"""Time a Northbridge street or interior tour with a bounded background CPU workload."""

import argparse
from datetime import datetime, timezone
import math
import os
from pathlib import Path
import re
import subprocess
import sys
import time

from timing import SUSTAINED, measure

ROOMS = ("house", "flat", "shop", "office", "hotel", "public", "bath")


def tracks(report):
    seed, = re.findall(r"^Seed (\d+)$", report, re.M)
    paths = {}
    for kind, values in re.findall(r"^Track (\w+) (.+)$", report, re.M):
        coords = tuple(map(float, values.split(",")))
        if kind in paths or len(coords) != 9 or not all(map(math.isfinite, coords)):
            raise ValueError(f"invalid or repeated camera track for {kind}")
        paths[kind] = coords
    if set(paths) != set(ROOMS):
        raise ValueError("expected seven room tracks")
    return seed, paths


def verify_rooms(output, reference, timing, fixed_scale):
    report = (output / "tour-report.txt").read_text()
    seed, paths = tracks(reference)
    actual, replay = tracks(report)
    routes = sorted(re.findall("^Route .+", reference, re.M))
    if (actual != seed or "1600x900" not in report.splitlines()[0] or "FAIL" in report
            or "save folder untouched" not in report or "Errors logged: 0" not in report
            or len(routes) != len(ROOMS) or sorted(re.findall("^Route .+", report, re.M)) != routes):
        raise ValueError(f"{output}: incomplete or mismatched replay")
    if fixed_scale and "render scale 1, VSync" not in report:
        raise ValueError(f"{output}: expected 100% render scale")
    for kind in ROOMS:
        if max(abs(x - y) for x, y in zip(paths[kind], replay[kind])) > .001:
            raise ValueError(f"{output}: different {kind} track")
        label = f"interior {timing} {kind}"
        frames, = re.findall(rf"Wall frame time at {label}: .* over (\d+) frames", report)
        if int(frames) == 0 or f"Focused at {label}: {frames} of {frames} sampled frames" not in report:
            raise ValueError(f"{output}: lost focus at {label}")
        if fixed_scale and f"3D scale at {label}: full {frames}, 85% 0, 75% 0" not in report:
            raise ValueError(f"{output}: scale changed at {label}")


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="path to a built macOS AFTERFALL.app")
    parser.add_argument("output", type=Path, help="new directory for captures, without an extension")
    parser.add_argument("--jobs", type=int, required=True, help="number of CPU tasks, or 0 for a control")
    pacing = parser.add_mutually_exclusive_group()
    pacing.add_argument("--uncapped", action="store_true", help="disable VSync and frame cap in Northbridge only")
    pacing.add_argument("--expect-vsync", action="store_true", help="check for a player with display sync enabled")
    parser.add_argument("--fixed-scale", action="store_true", help="disable adaptive resolution for this run")
    parser.add_argument("--rooms", choices=("pan", "night"), help="time a day or night interior rotation")
    parser.add_argument("--replay", type=Path, help="room_walk tour-report.txt containing the seed and camera tracks")
    parser.add_argument("--engine-timer", action="store_true", help="use Unity's own frame timer as a control")
    args = parser.parse_args()
    if bool(args.rooms) != bool(args.replay) or (args.rooms and args.uncapped):
        parser.error("use --rooms with --replay and normal gameplay pacing")
    if args.engine_timer and (args.uncapped or args.expect_vsync):
        parser.error("--engine-timer requires the 120 FPS limit without display sync")
    if sys.platform != "darwin" or not (args.app / "Contents/MacOS/AFTERFALL").is_file():
        parser.error("run on macOS with a built player")
    if not 0 <= args.jobs <= max(0, (os.cpu_count() or 1) - 2):
        parser.error("leave at least two logical processors available")
    if args.output.suffix or args.output.exists() or any(
        args.output.with_suffix(ext).exists() for ext in (".log", ".load")
    ):
        parser.error("choose a fresh output name with no extension")
    return args


def run(app, output, jobs, uncapped=False, fixed_scale=False, expect_vsync=False,
        rooms=None, replay=None, engine_timer=False):
    output = output.resolve()
    output.parent.mkdir(exist_ok=True, parents=True)
    log = output.with_suffix(".log")
    workers = []
    route = ["-afterfall-tour-basin", "-afterfall-tour-coast", "-afterfall-tour-neighbourhood",
             "-afterfall-tour-signals", "-afterfall-tour-cadence",
             "-screen-width", "1920", "-screen-height", "1080"]
    if rooms:
        reference = replay.read_text()
        seed, paths = tracks(reference)
        route = ["-afterfall-tour-scene", "room_walk", "-afterfall-tour-world", "coast",
                 "-afterfall-tour-room-timing", rooms, "-afterfall-tour-seed", seed,
                 "-screen-width", "1600", "-screen-height", "900"]
        for kind, coords in paths.items():
            route.extend([f"-afterfall-tour-track-{kind}", ",".join(map(str, coords))])
    # No orphaned CPU load if the driver is interrupted or loses its session.
    work = f"""import os, time
end = time.monotonic() + 360
while os.getppid() == {os.getpid()} and time.monotonic() < end:
    sum(range(100000))
"""
    with output.with_suffix(".load").open("x") as samples:
        print(datetime.now(timezone.utc).isoformat(), app.resolve(), "CPU tasks", jobs, file=samples)
        start = time.monotonic()
        try:
            for _ in range(jobs):
                workers.append(subprocess.Popen([sys.executable, "-c", work]))
            player = subprocess.Popen([
                "open", "-W", "-n", str(app.resolve()), "--args", "-afterfall-tour", str(output),
                *route, "-afterfall-tour-patience", "2", "-screen-fullscreen", "0",
                "-logFile", str(log),
                *(["-afterfall-engine-timer"] if engine_timer else []),
                *(["-afterfall-tour-uncapped"] if uncapped else []),
                *(["-afterfall-tour-fixed-scale"] if fixed_scale else []),
            ])
            last_progress, size = start, 0
            while player.poll() is None:
                active = sum(worker.poll() is None for worker in workers)
                now = time.monotonic()
                print(f"{now - start:.1f} {os.getloadavg()[0]:.1f} {active}", file=samples, flush=True)
                if active != jobs or now - start >= 360:
                    raise RuntimeError("workload expired or ended early, exclude this run")
                if log.exists() and log.stat().st_size != size:
                    last_progress, size = now, log.stat().st_size
                    if "WindowServer event port death" in log.read_text(errors="replace"):
                        raise RuntimeError("lost WindowServer, exclude this run")
                if now - last_progress > 90:
                    raise RuntimeError("no player log progress for 90 seconds, exclude this run")
                time.sleep(2)
            if player.returncode or any(worker.poll() is not None for worker in workers):
                raise RuntimeError("launch failed or workload ended early, exclude this run")
        finally:
            for worker in workers:
                if worker.poll() is None:
                    worker.terminate()
            for worker in workers:
                worker.wait()
    text = log.read_text()
    if "WindowServer event port death" in text:
        raise RuntimeError("lost WindowServer, exclude this run")
    if rooms:
        verify_rooms(output, reference, rooms, fixed_scale)
    else:
        (system, count, _), stages = measure(log)
        if count != "3" or not system.endswith(", 1920x1080"):
            raise ValueError(f"{log}: unexpected worker count or resolution")
        if not set(SUSTAINED).issubset(stages):
            raise ValueError(f"{log}: missing sustained cadence samples")
    expected = "VSync 0, target -1" if uncapped else f"VSync {int(expect_vsync)}, target 120"
    if fixed_scale and "Adaptive 3D scaling active False, forced fixed True" not in text:
        raise ValueError(f"{log}: missing fixed-scale control")
    if expected not in text:
        raise ValueError(f"{log}: missing requested pacing ({expected})")
    if engine_timer and not uncapped and "Engine timer target 120" not in text:
        raise ValueError(f"{log}: missing engine timer control")
    print(f"Completed {log} with {jobs} background tasks")


if __name__ == "__main__":
    options = arguments()
    run(options.app, options.output, options.jobs, options.uncapped, options.fixed_scale, options.expect_vsync,
        options.rooms, options.replay, options.engine_timer)
