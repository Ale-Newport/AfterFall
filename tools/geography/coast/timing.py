"""Compare Northbridge signal tours in complete native player logs, in run order."""

from pathlib import Path
import re
import sys


STAGES = ("central avenue", "market")


def counter(value):
    # These are rendered street views. A zero last-frame reading cannot describe the scene.
    return "n/a" if value in ("0", "unavailable") else f"{int(value):,}"


def measure(path):
    log = path.read_text()
    if (re.search(r"\[Tour\] FAIL|Exception:|Failed to capture screen shot", log)
            or "save folder untouched" not in log
            or re.findall(r"\[Tour\] Errors logged: (\d+)", log) != ["0"]):
        raise ValueError(f"{path}: incomplete or failed tour")

    def one(pattern):
        matches = re.findall(pattern, log)
        if len(matches) != 1:
            raise ValueError(f"{path}: expected one occurrence of {pattern}")
        return matches[0]

    system = one(r"AFTERFALL tour [^,\n]+, (Unity [^\n]+)")
    workers = one(r"JobSystem: Creating JobQueue using job-worker-count value (\d+)")
    house = one(r"\[Tour\] Entered (.+cb\|city_.+ rooms)")
    stages = re.findall(r"\[Tour\] (Wall frame time at Northbridge [^:\n]+|Took the wheel of)", log)
    if stages != [f"Wall frame time at Northbridge {STAGES[0]}", "Took the wheel of",
                  f"Wall frame time at Northbridge {STAGES[1]}"]:
        raise ValueError(f"{path}: expected the avenue, a vehicle handover and the market in order")

    rows = {}
    for stage in STAGES:
        mean, p95, p99, peak, count = one(
            rf"Wall frame time at Northbridge {stage}: avg ([\d.]+) ms, p95 ([\d.]+) ms, "
            r"p50 [\d.]+ ms, p99 ([\d.]+) ms, worst ([\d.]+) ms over (\d+) frames")
        calls, triangles = one(rf"Last frame at Northbridge {stage}: draw calls (\d+|unavailable), "
                               r"triangles (\d+|unavailable)")
        gpu, memory = one(rf"Timing at Northbridge {stage} \(ms\): .* GPU ([\d.]+|unavailable); "
                          r"Unity allocated (\d+) MiB")
        rows[stage] = (count, mean, p95, p99, peak, gpu, counter(calls), counter(triangles), memory)
    return (system, workers, house), rows


def compare(paths):
    results = [measure(path) for path in paths]
    system, workers, house = results[0][0]
    for path, (settings, _) in zip(paths, results):
        if settings != results[0][0]:
            raise ValueError(f"{path}: different Unity version, device, resolution, workers or starting house")

    print(f"{system}, {workers} workers. Starting house {house}")
    for stage in STAGES:
        print(f"\n### Northbridge {stage}\n")
        print("| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | GPU ms | Draw calls | Triangles | Unity MiB |")
        print("|---|" + "---:|" * 9)
        for path, (_, rows) in zip(paths, results):
            print("| " + " | ".join((path.stem, *rows[stage])) + " |")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit("Usage: python3 tools/geography/coast/timing.py first.log second.log [repeat.log ...]")
    try:
        compare([Path(arg) for arg in sys.argv[1:]])
    except (ValueError, OSError) as exc:
        sys.exit(str(exc))
