"""Run one native Northbridge cadence tour with a bounded background CPU workload."""

import argparse
from datetime import datetime, timezone
import os
from pathlib import Path
import subprocess
import sys
import time

from timing import SUSTAINED, measure


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="path to a built macOS AFTERFALL.app")
    parser.add_argument("output", type=Path, help="new directory for captures, without an extension")
    parser.add_argument("--jobs", type=int, required=True, help="number of CPU tasks, or 0 for a control")
    pacing = parser.add_mutually_exclusive_group()
    pacing.add_argument("--uncapped", action="store_true", help="disable VSync and frame cap in Northbridge only")
    pacing.add_argument("--expect-vsync", action="store_true", help="check for a player with display sync enabled")
    parser.add_argument("--fixed-scale", action="store_true", help="disable adaptive resolution for this run")
    args = parser.parse_args()
    if sys.platform != "darwin" or not (args.app / "Contents/MacOS/AFTERFALL").is_file():
        parser.error("run on macOS with a built player")
    if not 0 <= args.jobs <= max(0, (os.cpu_count() or 1) - 2):
        parser.error("leave at least two logical processors available")
    if args.output.suffix or args.output.exists() or any(
        args.output.with_suffix(ext).exists() for ext in (".log", ".load")
    ):
        parser.error("choose a fresh output name with no extension")
    return args


def run(app, output, jobs, uncapped=False, fixed_scale=False, expect_vsync=False):
    output = output.resolve()
    output.parent.mkdir(exist_ok=True, parents=True)
    log = output.with_suffix(".log")
    workers = []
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
                "-afterfall-tour-basin", "-afterfall-tour-coast", "-afterfall-tour-neighbourhood",
                "-afterfall-tour-signals", "-afterfall-tour-cadence", "-afterfall-tour-patience", "2",
                "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
                "-logFile", str(log),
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
    print(f"Completed {log} with {jobs} background tasks")


if __name__ == "__main__":
    options = arguments()
    run(options.app, options.output, options.jobs, options.uncapped, options.fixed_scale, options.expect_vsync)
