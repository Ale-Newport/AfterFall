"""Time a Northbridge street or interior tour with bounded CPU and Metal workloads."""

import argparse
from datetime import datetime, timezone
import math
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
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


def check_window(report, label, frames, fixed_scale, background):
    # -g prevents Launch Services from activating the app. Unity can still
    # report focus from launch until its first focus event. Keep that value
    # in the report and reject a switch during a measurement in either mode.
    seen, = re.findall(rf"Focused at {re.escape(label)}: (\d+) of {frames} sampled frames", report)
    if int(frames) == 0 or not (seen == frames or (background and seen == "0")):
        raise ValueError(f"unexpected focus at {label} ({seen}/{frames} focused)")
    if fixed_scale and f"3D scale at {label}: full {frames}, 85% 0, 75% 0" not in report:
        raise ValueError(f"scale changed at {label}")


def check_budget(report, require_60, fixed_limit):
    """Keep a slow run as evidence even if it fails the requested frame budget."""
    if "Slowest 60 at " not in report and not (require_60 or fixed_limit):
        return  # Previous players have no rolling measurement.
    windows = re.findall(r"Wall frame time at (.+?): .* over (\d+) frames", report)
    if not windows:
        raise ValueError("no timed stages")
    late = 0
    for label, frames in windows:
        name = re.escape(label)
        missed, = re.findall(rf"Frame budgets at {name}: over 16.67 ms (\d+),", report)
        longest, = re.findall(rf"Slowest 60 at {name}: ([\d.]+) ms", report)
        limited, = re.findall(rf"Render pressure at {name}: (\d+) of {frames} intervals", report)
        if int(frames) < 60 or int(missed) > int(frames) or not 0 < float(longest) < float("inf"):
            raise ValueError(f"invalid cadence sample at {label}")
        if fixed_limit and int(limited):
            raise ValueError(f"unexpected pressure limit at {label}")
        late += int(missed)
        print(f"{label}: {missed}/{frames} late, slowest 60 in {longest} ms")
    if require_60 and late:
        raise ValueError(f"{late} intervals exceeded 1/60 s")


def verify_rooms(output, reference, timing, fixed_scale, repeat_room=None, background=False):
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
        check_window(report, label, frames, fixed_scale, background)
        if kind == repeat_room and f"Turns at {label}: 5" not in report:
            raise ValueError(f"{output}: missing extended turn at {label}")


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="path to a built macOS AFTERFALL.app")
    parser.add_argument("output", type=Path, help="new directory for captures, without an extension")
    parser.add_argument("--jobs", type=int, required=True, help="number of CPU tasks, or 0 for a control")
    parser.add_argument("--metal-steps", type=int, default=0,
                        help="iterations per pixel in a separate 1080p Metal pass at 60 Hz (0 disables it)")
    pacing = parser.add_mutually_exclusive_group()
    pacing.add_argument("--uncapped", action="store_true", help="disable VSync and frame cap in Northbridge only")
    pacing.add_argument("--expect-vsync", action="store_true", help="check for a player with display sync enabled")
    parser.add_argument("--fixed-scale", action="store_true", help="disable adaptive resolution for this run")
    parser.add_argument("--background", action="store_true", help="launch behind other apps, check for changes in focus")
    parser.add_argument("--fixed-limit", action="store_true", help="keep the original 120 FPS limit under load")
    parser.add_argument("--require-60", action="store_true", help="fail after the run if any interval exceeds 1/60 s")
    parser.add_argument("--rooms", choices=("pan", "night"), help="time a day or night interior rotation")
    parser.add_argument("--repeat-room", choices=ROOMS, help="make five continuous rotations in this room")
    parser.add_argument("--replay", type=Path, help="room_walk tour-report.txt containing the seed and camera tracks")
    timer = parser.add_mutually_exclusive_group()
    timer.add_argument("--engine-timer", action="store_true", help="use Unity's own frame timer as a control")
    timer.add_argument("--coalesced-timer", action="store_true", help="use the previous sleep as a control")
    args = parser.parse_args()
    if bool(args.rooms) != bool(args.replay) or (args.rooms and args.uncapped):
        parser.error("use --rooms with --replay and normal gameplay pacing")
    if args.repeat_room and not args.rooms:
        parser.error("--repeat-room requires --rooms")
    if (args.engine_timer or args.coalesced_timer or args.fixed_limit) and (args.uncapped or args.expect_vsync):
        parser.error("timer controls require the 120 FPS limit without display sync")
    if sys.platform != "darwin" or not (args.app / "Contents/MacOS/AFTERFALL").is_file():
        parser.error("run on macOS with a built player")
    if not 0 <= args.jobs <= max(0, (os.cpu_count() or 1) - 2):
        parser.error("leave at least two logical processors available")
    if not 0 <= args.metal_steps <= 512:
        parser.error("choose 0 to 512 Metal iterations")
    if args.output.suffix or args.output.exists() or any(
        args.output.with_suffix(ext).exists() for ext in (".log", ".load", ".metal")
    ):
        parser.error("choose a fresh output name with no extension")
    return args


def metal_worker(temp, output, steps):
    executable = Path(temp) / "MetalLoad"
    subprocess.run(["xcrun", "clang++", "-std=c++17", "-fobjc-arc", "-O2", "-framework", "Foundation",
                    "-framework", "Metal", str(Path(__file__).with_name("MetalLoad.mm")), "-o", str(executable)],
                   check=True)
    with output.with_suffix(".metal").open("x") as stream:
        return subprocess.Popen([str(executable), str(steps), "360"], stdout=stream)


def run(app, output, jobs, uncapped=False, fixed_scale=False, expect_vsync=False,
        rooms=None, replay=None, engine_timer=False, metal_steps=0, repeat_room=None, coalesced_timer=False,
        background=False, fixed_limit=False, require_60=False):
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
        if repeat_room:
            route.extend(["-afterfall-tour-repeat-room", repeat_room])
    # No orphaned CPU load if the driver is interrupted or loses its session.
    work = f"""import os, time
end = time.monotonic() + 360
while os.getppid() == {os.getpid()} and time.monotonic() < end:
    sum(range(100000))
"""
    with tempfile.TemporaryDirectory() as temp, output.with_suffix(".load").open("x") as samples:
        print(datetime.now(timezone.utc).isoformat(), app.resolve(), "CPU tasks", jobs,
              "Metal iterations", metal_steps, "background", background, file=samples)
        peer = None
        try:
            if metal_steps:
                peer = metal_worker(temp, output, metal_steps)
            start = time.monotonic()
            for _ in range(jobs):
                workers.append(subprocess.Popen([sys.executable, "-c", work]))
            player = subprocess.Popen([
                "open", "-W", "-n", *(["-g", "-j"] if background else []), str(app.resolve()), "--args", "-afterfall-tour", str(output),
                *route, "-afterfall-tour-patience", "2", "-screen-fullscreen", "0",
                "-logFile", str(log),
                *(["-afterfall-engine-timer"] if engine_timer else []),
                *(["-afterfall-coalesced-timer"] if coalesced_timer else []),
                *(["-afterfall-fixed-limit"] if fixed_limit else []),
                *(["-afterfall-tour-uncapped"] if uncapped else []),
                *(["-afterfall-tour-fixed-scale"] if fixed_scale else []),
            ])
            last_progress, size = start, 0
            while player.poll() is None:
                active = sum(worker.poll() is None for worker in workers)
                now = time.monotonic()
                print(f"{now - start:.1f} {os.getloadavg()[0]:.1f} {active}", file=samples, flush=True)
                if active != jobs or now - start >= 360 or (peer and peer.poll() is not None):
                    raise RuntimeError("workload expired or ended early, exclude this run")
                if log.exists() and log.stat().st_size != size:
                    last_progress, size = now, log.stat().st_size
                    if "WindowServer event port death" in log.read_text(errors="replace"):
                        raise RuntimeError("lost WindowServer, exclude this run")
                if now - last_progress > 90:
                    raise RuntimeError("no player log progress for 90 seconds, exclude this run")
                time.sleep(2)
            if player.returncode or any(worker.poll() is not None for worker in workers) or (peer and peer.poll() is not None):
                raise RuntimeError("launch failed or workload ended early, exclude this run")
        finally:
            if peer:
                workers.append(peer)
            for worker in workers:
                if worker.poll() is None:
                    worker.terminate()
            for worker in workers:
                worker.wait()
    text = log.read_text()
    if "WindowServer event port death" in text:
        raise RuntimeError("lost WindowServer, exclude this run")
    if rooms:
        verify_rooms(output, reference, rooms, fixed_scale, repeat_room, background)
    else:
        (system, count, _), stages = measure(log)
        if count != "3" or not system.endswith(", 1920x1080"):
            raise ValueError(f"{log}: unexpected worker count or resolution")
        if not set(SUSTAINED).issubset(stages):
            raise ValueError(f"{log}: missing sustained cadence samples")
        for label, frames in re.findall(r"Wall frame time at (.+?): .* over (\d+) frames", text):
            check_window(text, label, frames, fixed_scale, background)
    expected = "VSync 0, target -1" if uncapped else f"VSync {int(expect_vsync)}, target 120"
    if fixed_scale and "Adaptive 3D scaling active False, forced fixed True" not in text:
        raise ValueError(f"{log}: missing fixed-scale control")
    if expected not in text:
        raise ValueError(f"{log}: missing requested pacing ({expected})")
    if engine_timer and not uncapped and "Engine timer target 120" not in text:
        raise ValueError(f"{log}: missing engine timer control")
    if coalesced_timer and "precise timer False" not in text:
        raise ValueError(f"{log}: missing coalesced timer control")
    check_budget(text, require_60, fixed_limit)
    print(f"Completed {log} with {jobs} CPU tasks and {metal_steps} Metal iterations")


if __name__ == "__main__":
    options = arguments()
    run(options.app, options.output, options.jobs, options.uncapped, options.fixed_scale, options.expect_vsync,
        options.rooms, options.replay, options.engine_timer, options.metal_steps, options.repeat_room,
        options.coalesced_timer, options.background, options.fixed_limit, options.require_60)
