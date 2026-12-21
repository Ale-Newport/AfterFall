"""Compare Northbridge signal tours in complete native player logs, in run order."""

from collections import namedtuple
from pathlib import Path
from statistics import median
import re
import sys


STAGES = ("central avenue", "market")
SUSTAINED = ("sustained avenue", "sustained market")

FrameStats = namedtuple("FrameStats", "count mean p95 p99 peak late slow severe gpu draws triangles "
                                     "memory gpu95 median_draws median_triangles")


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

    if "[Tour] Street motion," in log:
        raise ValueError(f"{path}: exclude fixed-step motion recordings from frame comparisons")
    extended = "Wall frame time at sustained " in log
    names = STAGES + SUSTAINED if extended else STAGES
    budgets = "Frame budgets at Northbridge " in log
    samples = "Render samples at Northbridge " in log
    rows = {}
    for stage in names:
        label = f"Northbridge {stage}" if stage in STAGES else stage
        mean, p95, p99, peak, count = one(
            rf"Wall frame time at {label}: avg ([\d.]+) ms, p95 ([\d.]+) ms, "
            r"p50 [\d.]+ ms, p99 ([\d.]+) ms, worst ([\d.]+) ms over (\d+) frames")
        calls, triangles = one(rf"Last frame at {label}: draw calls (\d+|unavailable), "
                               r"triangles (\d+|unavailable)")
        gpu, memory = one(rf"Timing at {label} \(ms\): .* GPU ([\d.]+|unavailable); "
                          r"Unity allocated (\d+) MiB")
        late = ("n/a",) * 3
        if budgets or extended:
            late = one(rf"Frame budgets at {label}: over 16.67 ms (\d+), over 25 ms (\d+), over 50 ms (\d+),")
            if not (int(count) >= int(late[0]) >= int(late[1]) >= int(late[2])):
                raise ValueError(f"{path}: inconsistent frame counts at {label}")
        render = ("n/a",) * 3
        if samples:
            gpu95, ng, draws, nd, tris, nt = one(
                rf"Render samples at {label}: GPU p95 ([\d.]+|unavailable) ms of (\d+), "
                r"median draws (\d+|unavailable) of (\d+), median triangles (\d+|unavailable) of (\d+)")
            for value, n in ((gpu95, ng), (draws, nd), (tris, nt)):
                if (value == "unavailable") != (int(n) == 0):
                    raise ValueError(f"{path}: inconsistent render sample count at {label}")
            render = (gpu95 if int(ng) else "n/a", counter(draws), counter(tris))
        rows[stage] = FrameStats(count, mean, p95, p99, peak, *late, gpu, counter(calls), counter(triangles), memory, *render)
    return (system, workers, house), rows


def paired_summary(paths, results):
    """Treat consecutive logs as control/candidate pairs, giving each run equal weight."""
    if len(paths) < 4 or len(paths) % 2 or len(set(p.resolve() for p in paths)) != len(paths):
        raise ValueError("use at least two complete pairs of distinct logs")
    if not set(SUSTAINED).issubset(results[0][1]):
        raise ValueError("paired comparisons require the sustained cadence tour")

    lines = ["\n### Sustained Northbridge runs, control → candidate\n",
             "| Street | Median GPU mean (ms) | Median GPU P95 (ms) | Lower mean and P95 | Frames | >16.67 ms | >25 ms | >50 ms |",
             "|---|" + "---:|" * 7]
    for stage in SUSTAINED:
        rows = [stages[stage] for _, stages in results]
        if any(row.gpu in ("unavailable", "n/a") or row.gpu95 == "n/a" for row in rows):
            raise ValueError(f"{stage}: paired comparisons require GPU means and P95 samples")
        controls, candidates = rows[::2], rows[1::2]
        wins = sum(float(b.gpu) < float(a.gpu) and float(b.gpu95) < float(a.gpu95)
                   for a, b in zip(controls, candidates))
        cells = [stage]
        for field in ("gpu", "gpu95"):
            cells.append(" → ".join(f"{median(float(getattr(r, field)) for r in group):.2f}"
                                     for group in (controls, candidates)))
        cells.append(f"{wins}/{len(controls)}")
        for field in ("count", "late", "slow", "severe"):
            cells.append(" → ".join(str(sum(int(getattr(r, field)) for r in group)) for group in (controls, candidates)))
        lines.append("| " + " | ".join(cells) + " |")
    return "\n".join(lines)


def compare(paths, pairs=False):
    results = [measure(path) for path in paths]
    system, workers, house = results[0][0]
    for path, (settings, rows) in zip(paths, results):
        if settings != results[0][0]:
            raise ValueError(f"{path}: different Unity version, device, resolution, workers or starting house")
        if rows.keys() != results[0][1].keys():
            raise ValueError(f"{path}: compare extended tours separately because the traffic clock differs")

    if pairs:
        pacing = {mode for path in paths for mode in re.findall(
            r"\[Tour\] Quality .* VSync (\d+), target (-?\d+)", path.read_text())}
        if len(pacing) > 1:
            raise ValueError("compare uncapped and normally paced tours separately")

    summary = paired_summary(paths, results) if pairs else None
    print(f"{system}, {workers} workers. Starting house {house}")
    for stage in results[0][1]:
        print(f"\n### Northbridge {stage}\n")
        print("| Run | Frames | Mean ms | P95 ms | P99 ms | Peak ms | >16.67 ms | >25 ms | >50 ms | GPU ms | Last draws | Last triangles | Unity MiB | GPU P95 ms | Median draws | Median triangles |")
        print("|---|" + "---:|" * len(results[0][1][stage]))
        for path, (_, rows) in zip(paths, results):
            print("| " + " | ".join((path.stem, *rows[stage])) + " |")
    if summary:
        print(summary)


if __name__ == "__main__":
    args = sys.argv[1:]
    pairs = args[:1] == ["--pairs"]
    if pairs:
        args = args[1:]
    if not args:
        sys.exit("Usage: python3 tools/geography/coast/timing.py [--pairs] first.log [repeat.log ...]")
    try:
        compare([Path(arg) for arg in args], pairs)
    except (ValueError, OSError) as exc:
        sys.exit(str(exc))
