"""Compare complete macOS player logs from the same two-loop Basin tour."""
from pathlib import Path
import re
from statistics import median
import sys


def measure(path):
    log = path.read_text()
    if ('FAIL:' in log or 'Exception:' in log or 'Failed to capture screen shot.' in log
            or 'save folder untouched' not in log
            or re.findall(r'\[Tour\] Errors logged: (\d+)', log) != ['0']):
        raise ValueError(f'{path}: incomplete or unsuccessful player run')

    def one(pattern):
        results = re.findall(pattern, log)
        if len(results) != 1:
            raise ValueError(f'{path}: expected one match for {pattern}')
        return results[0]

    def visits(pattern):
        values = re.findall(pattern, log)
        if [row[0] for row in values] != [f'stress_{i:02}' for i in range(1, 9)]:
            raise ValueError(f'{path}: missing, repeated or out-of-order visit for {pattern}')
        return [row[1:] for row in values]

    system = one(r'AFTERFALL tour [^,\n]+, (Unity [^\n]+)')
    workers = one(r'JobSystem: Creating JobQueue using job-worker-count value (\d+)')
    contract, settings = one(r'\[Tour\] Atlas (\S+) (\d+x\d+ quality [^\n]+)')
    stops = visits(r'Stress (stress_\d+) (\S+) (\d+) rooms, floor 0, mapped True,')
    if stops[:4] != stops[4:] or len(set(stops)) != 4:
        raise ValueError(f'{path}: expected two identical four-stop loops')
    times = visits(r'Wall frame time at (stress_\d+): .*?p95 ([\d.]+) ms, .*?p99 ([\d.]+) ms, '
                   r'worst ([\d.]+) ms over (\d+) frames')
    p95, p99, worst, frames = zip(*times)
    textures = visits(r'Memory at (stress_\d+): .*?current textures (\d+) MiB')
    allocated = visits(r'Timing at (stress_\d+) .*?Unity allocated (\d+) MiB')
    # Old players lack one or both counters. Keep those runs comparable, but
    # reject partial series rather than treating a missing measurement as zero.
    def maximum(prefix, pattern):
        if prefix not in log:
            return 'n/a'
        return max(float(n) for n, in visits(pattern))

    floor = maximum('floor peak ', r'Streaming (stress_\d+) .*?floor peak ([\d.]+) ms')
    terrain = maximum('peak stage ', r'Terrain (stress_\d+) .*?peak stage ([\d.]+) ms')
    nav = maximum('longest navigation start ', r'Terrain (stress_\d+) .*?longest navigation start ([\d.]+) ms')
    row = [
        path.stem, contract.split('/')[-1], one(r'Basin load: playable after ([\d.]+) s'),
        f'{median(map(float, p95)):.2f}', f'{median(map(float, p99)):.2f}',
        f'{median(map(float, worst)):.2f}', max(map(float, worst)),
        max(int(v) for v, in allocated), max(int(v) for v, in textures),
        floor, terrain, nav, log.count('Internal: JobTempAlloc'), log.count('may have been prematurely finalized'),
    ]
    return (system, workers, settings, stops), row, list(zip(frames, p95, p99, worst))


def compare(paths):
    runs = [measure(path) for path in paths]
    for path, (condition, _, _) in zip(paths, runs):
        if condition != runs[0][0]:
            raise ValueError(f'{path}: different device, workers, settings, room counts or building keys')
    print('Run | Package | Load s | Median P95 ms | Median P99 ms | Median worst ms | Peak ms | '
          'Unity MiB | Textures MiB | Floor ms | Terrain ms | Nav start ms | JobTempAlloc | Thread finalization')
    for _, row, _ in runs:
        print(' | '.join(map(str, row)))
    print('\nStop | Building | ' + ' | '.join(row[0] + ' frames / P95 / P99 / worst ms' for _, row, _ in runs))
    for i, (key, _) in enumerate(runs[0][0][-1]):
        print(f"{i+1} | {key.replace('|', '/')} | " + ' | '.join(' / '.join(times[i]) for _, _, times in runs))


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit('Usage: python3 timing.py player.log [another-player.log ...]')
    compare([Path(arg) for arg in sys.argv[1:]])
