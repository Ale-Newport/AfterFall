"""Tabulate the ArtPreview structural sample without regenerating it or counting failed plans."""
import csv
from collections import Counter, defaultdict
from pathlib import Path
import sys


def frequencies(path):
    designs = Counter()
    by_family = defaultdict(Counter)
    examples = {}
    ids = set()
    failures = 0
    with (path / 'signatures.tsv').open(encoding='utf-8-sig') as stream:
        for row in csv.DictReader(stream, delimiter='\t'):
            address = row['plan']
            if address in ids:
                raise ValueError(f'Duplicate plan {address}')
            ids.add(address)
            if row['issues']:
                failures += 1
                continue
            key = (row['footprint'], row['layout'])
            family = address.split('|')[1] if address.startswith('cb|') else 'other plans'
            designs[key] += 1
            examples.setdefault(key, address)
            by_family[family][key] += 1
    if not designs:
        raise ValueError('Empty sample')
    print(f'{len(ids)} addresses, {failures} failures, {len(designs)} footprint / layout pairs')
    print('| Placements per pair | Pairs | Placements |')
    print('|---|---:|---:|')
    lower = 1
    for upper in (1, 5, 20, 100, 500, max(501, max(designs.values()))):
        counts = [n for n in designs.values() if lower <= n <= upper]
        label = lower if lower == upper else f'{lower}–{upper}'
        print(f'| {label} | {len(counts):,} | {sum(counts):,} |')
        lower = upper + 1
    print('\n| Family | Pairs in family | Placements |')
    print('|---|---:|---:|')
    for family, subset in sorted(by_family.items()):
        print(f'| {family} | {len(subset):,} | {sum(subset.values()):,} |')
    with (path / 'frequency.csv').open('w', newline='') as stream:
        writer = csv.writer(stream)
        writer.writerow(['footprint', 'layout', 'count', 'example'])
        for key, count in sorted(designs.items(), key=lambda entry: (-entry[1], entry[0])):
            writer.writerow([*key, count, examples[key]])


if __name__ == '__main__':
    frequencies(Path(sys.argv[1]))
