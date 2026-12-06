#!/usr/bin/env python3
"""Reference item census for the AFTERFALL item expansion (docs/items/REFERENCE_CENSUS.md).

Reads the item, recipe, vehicle and fluid scripts and the loot distribution tables of a
legitimately installed copy of the reference game (Build 42) and writes:

  docs/items/REFERENCE_ITEMS.csv     one row per reference item id: classification only
  docs/items/REFERENCE_VARIANTS.csv  explicit variant groups (same concept, different id)
  docs/items/REFERENCE_CENSUS.md     counts, method and limitations
  tools/item-census/out/             the full local research index (git-ignored: it holds
                                     the reference's own values and display names, which are
                                     not redistributed)

The committed files hold identifiers, the reference's own type and display category, and
AFTERFALL's classification of each id (family, concept, variant tokens, runtime states).
They never hold the reference's numbers, names or text; AFTERFALL values are chosen
independently (docs/items/ITEM_SYSTEM.md).

    python3 tools/item-census/census.py [--game <path to the game's Java folder>]

Without --game the Steam library folders are searched. The AFTERFALL columns
(afterfall_id, status) are filled afterwards by
`dotnet run --project tools/dotnet/ArtPreview -- catalog docs/items`.
"""
import argparse
import collections
import csv
import glob
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pzscript  # noqa: E402
import classify  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
DOCS = os.path.join(REPO, 'docs', 'items')
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out')


def find_game():
    candidates = []
    home = os.path.expanduser('~')
    libs = [os.path.join(home, 'Library', 'Application Support', 'Steam'),
            os.path.join(home, '.steam', 'steam'), os.path.join(home, '.local', 'share', 'Steam'),
            'C:\\Program Files (x86)\\Steam']
    for lib in list(libs):
        vdf = os.path.join(lib, 'steamapps', 'libraryfolders.vdf')
        if os.path.exists(vdf):
            with open(vdf, encoding='utf-8', errors='replace') as f:
                for m in re.finditer(r'"path"\s+"([^"]+)"', f.read()):
                    libs.append(m.group(1).replace('\\\\', '\\'))
    for lib in libs:
        base = os.path.join(lib, 'steamapps', 'common', 'ProjectZomboid')
        candidates += [os.path.join(base, 'Project Zomboid.app', 'Contents', 'Java'), os.path.join(base, 'projectzomboid'), base]
    for c in candidates:
        if os.path.isdir(os.path.join(c, 'media', 'scripts')):
            return c
    return None


def game_version(game):
    for p in [os.path.expanduser('~/Zomboid/version.txt')]:
        if os.path.exists(p):
            with open(p) as f:
                first = f.readline().split()
            if first:
                # "42.22.2 3d39148846": version and build revision
                return f'{first[0]} (revision {first[1]})' if len(first) > 1 else first[0]
    return 'unknown'


# ----------------------------------------------------------------------------- recipes

_ITEM_LINE = re.compile(r'^\s*item\s+(\d+(?:\.\d+)?)\s+(.*?),?\s*$')


def recipe_refs(body):
    """(inputs, outputs, kept tools) as lists of 'Base.X' ids or 'tag:x' references."""
    section = None
    ins, outs, keep = [], [], []
    depth = 0
    for line in body:
        s = line.strip()
        if depth == 0 and s in ('inputs', 'outputs'):
            section = s
        if depth == 0 and s.startswith('itemMapper'):
            section = 'mapper'
        depth += line.count('{') - line.count('}')
        if section in ('inputs', 'outputs'):
            m = _ITEM_LINE.match(line)
            if not m:
                continue
            rest = m.group(2)
            ids = []
            br = re.search(r'\[([^\]]*)\]', rest)
            if rest.startswith('tags['):
                ids = ['tag:' + t for t in re.search(r'tags\[([^\]]*)\]', rest).group(1).split(';') if t]
            elif br and not rest.startswith('mapper'):
                ids = [x.strip() for x in br.group(1).split(';') if x.strip()]
            elif not rest.startswith('mapper'):
                ids = [rest.split()[0]]
            if section == 'inputs':
                (keep if 'mode:keep' in rest else ins).extend(ids)
            else:
                outs.extend(ids)
        if section == 'mapper':
            m = re.match(r'^\s*([\w.]+)\s*=\s*([\w.]+)', line)
            if m:
                if m.group(1) != 'default':
                    outs.append(m.group(1))
                ins.append(m.group(2))
        if depth == 0 and s == '}':
            section = None
    return ins, outs, keep


# ----------------------------------------------------------------------------- loot

def loot_lists(game):
    """item name -> set of distribution list names it appears in."""
    found = collections.defaultdict(set)
    files = glob.glob(os.path.join(game, 'media', 'lua', 'server', 'Items', '*.lua'))
    files += glob.glob(os.path.join(game, 'media', 'lua', 'server', 'Vehicles', '*.lua'))
    for path in files:
        with open(path, encoding='utf-8', errors='replace') as f:
            text = f.read()
        current = []
        depth = 0
        for line in text.splitlines():
            code = line.split('--')[0]
            m = re.match(r'^\s*\[?"?([A-Za-z0-9_]+)"?\]?\s*=\s*\{', code)
            if m:
                current = current[:depth] + [m.group(1)]
            for name in re.findall(r'"([A-Za-z0-9_.]+)"\s*,\s*[0-9.]+', code):
                ctx = [c for c in current if c not in ('items', 'junk', 'list', 'ProceduralDistributions', 'procList', 'all', 'distributionTable', 'Distributions')]
                found[name.split('.')[-1]].add(ctx[-1] if ctx else os.path.basename(path))
            depth += code.count('{') - code.count('}')
            depth = max(depth, 0)
            current = current[:depth]
    return found


# ----------------------------------------------------------------------------- main

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--game', help="the game's Java folder (holds media/scripts)")
    args = ap.parse_args()
    game = args.game or find_game()
    if not game:
        print('Reference installation not found; pass --game.', file=sys.stderr)
        return 2
    scripts = os.path.join(game, 'media', 'scripts')
    version = game_version(game)
    print('reference', version, 'at', game)

    items = collections.OrderedDict()
    duplicates = []
    blocks = collections.Counter()
    recipes, fixings, evolved, vehicles, fluids = [], [], [], [], []
    for path in pzscript.walk(scripts):
        rel = os.path.relpath(path, scripts)
        for kind, module, name, props, body in pzscript.parse_blocks(path):
            blocks[kind] += 1
            if kind == 'item':
                rid = f'{module}.{name}'
                if rid in items:
                    duplicates.append(rid)
                items[rid] = {'id': rid, 'name': name, 'module': module, 'file': rel, 'props': props, 'body': body}
            elif kind == 'craftRecipe':
                ins, outs, keep = recipe_refs(body)
                recipes.append({'id': f'{module}.{name}', 'category': props.get('category', ''), 'time': props.get('time', ''),
                                'tags': props.get('Tags', props.get('tags', '')), 'inputs': ins, 'outputs': outs, 'tools': keep, 'file': rel})
            elif kind == 'fixing':
                fixings.append({'id': name, 'require': props.get('Require', ''), 'file': rel})
            elif kind == 'evolvedrecipe':
                evolved.append({'id': name, 'base': props.get('BaseItem', ''), 'result': props.get('ResultItem', ''), 'file': rel})
            elif kind == 'vehicle':
                vehicles.append({'id': f'{module}.{name}', 'file': rel})
            elif kind == 'fluid':
                fluids.append({'id': f'{module}.{name}', 'file': rel})

    names_path = os.path.join(game, 'media', 'lua', 'shared', 'Translate', 'EN', 'ItemName.json')
    display = {}
    if os.path.exists(names_path):
        with open(names_path, encoding='utf-8') as f:
            display = json.load(f)

    # Tags -> items (recipes often ask for a tag rather than an id).
    by_tag = collections.defaultdict(set)
    for rid, it in items.items():
        for t in (it['props'].get('Tags', '') or '').split(';'):
            t = t.strip().lower()
            if t:
                by_tag[t].add(rid)
                if ':' in t:
                    by_tag[t.split(':', 1)[1]].add(rid)

    def resolve(ref):
        if ref.startswith('tag:'):
            t = ref[4:].lower()
            return by_tag.get(t, set()) | by_tag.get(t.split(':', 1)[-1], set())
        rid = ref if '.' in ref else 'Base.' + ref
        return {rid} if rid in items else set()

    used_in = collections.Counter()
    tool_in = collections.Counter()
    made_by = collections.Counter()
    for r in recipes:
        for ref in set(r['inputs']):
            for rid in resolve(ref):
                used_in[rid] += 1
        for ref in set(r['tools']):
            for rid in resolve(ref):
                tool_in[rid] += 1
        for ref in set(r['outputs']):
            for rid in resolve(ref):
                made_by[rid] += 1
    repaired = collections.Counter()
    for fx in fixings:
        for ref in fx['require'].split(';'):
            for rid in resolve(ref.strip()):
                repaired[rid] += 1

    loot = loot_lists(game)

    rows = []
    for rid, it in items.items():
        c = classify.classify(it['name'], it['props'], it.get('body', []))
        contexts = sorted({classify.loot_context(l) for l in loot.get(it['name'], ())} - {''})
        rows.append({
            'ref_version': version.split()[0],
            'ref_id': rid,
            'ref_item_type': it['props'].get('ItemType', '').replace('base:', ''),
            'ref_display_category': it['props'].get('DisplayCategory', ''),
            'hidden': 'yes' if (it['props'].get('hidden', '').lower() == 'true' or it['props'].get('OBSOLETE', '').lower() == 'true') else '',
            'has_display_name': 'yes' if rid in display else '',
            'family': c.family,
            'subfamily': c.subfamily,
            'concept': c.concept,
            'variant_tokens': ';'.join(c.tokens),
            'runtime_states': ';'.join(c.states),
            'in_scope': c.scope,
            'recipe_uses': used_in[rid],
            'recipe_tool_uses': tool_in[rid],
            'recipe_outputs': made_by[rid],
            'repair_recipes': repaired[rid],
            'loot_lists': len(loot.get(it['name'], ())),
            'spawn_contexts': ';'.join(contexts),
            'source_file': it['file'],
            'verification': 'local-scripts',
            'afterfall_id': '',
            'status': 'DISCOVERED',
        })

    # Keep the AFTERFALL columns of an earlier run (the catalog tool fills them).
    out_csv = os.path.join(DOCS, 'REFERENCE_ITEMS.csv')
    if os.path.exists(out_csv):
        with open(out_csv, newline='', encoding='utf-8') as f:
            old = {r['ref_id']: r for r in csv.DictReader(f)}
        for r in rows:
            o = old.get(r['ref_id'])
            if o:
                r['afterfall_id'] = o.get('afterfall_id', '')
                r['status'] = o.get('status', 'DISCOVERED') or 'DISCOVERED'

    os.makedirs(DOCS, exist_ok=True)
    with open(out_csv, 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator='\n')
        w.writeheader()
        w.writerows(rows)

    groups = collections.OrderedDict()
    for r in rows:
        groups.setdefault((r['family'], r['concept']), []).append(r)
    variant_rows = []
    for (family, concept), members in groups.items():
        axes = sorted({tok.split('=')[0] for m in members for tok in m['variant_tokens'].split(';') if tok})
        variant_rows.append({'family': family, 'subfamily': members[0]['subfamily'], 'concept': concept,
                             'definitions': len(members), 'variant_axes': ';'.join(axes),
                             'runtime_states': members[0]['runtime_states'],
                             'members': ';'.join(m['ref_id'] for m in members)})
    with open(os.path.join(DOCS, 'REFERENCE_VARIANTS.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=list(variant_rows[0].keys()), lineterminator='\n')
        w.writeheader()
        w.writerows(variant_rows)

    # Local research index (not committed).
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, 'reference_items_full.json'), 'w', encoding='utf-8') as f:
        json.dump([{**{k: v for k, v in it.items() if k != 'body'}, 'display_name': display.get(rid, ''), 'loot_lists': sorted(loot.get(it['name'], ()))}
                   for rid, it in items.items()], f, indent=1)
    with open(os.path.join(OUT, 'reference_recipes_full.json'), 'w', encoding='utf-8') as f:
        json.dump({'craft': recipes, 'fixing': fixings, 'evolved': evolved, 'vehicles': vehicles, 'fluids': fluids}, f, indent=1)

    write_census(version, game, blocks, items, rows, variant_rows, duplicates, recipes, fixings, evolved, vehicles, fluids, display)
    print(f'{len(rows)} items, {len(variant_rows)} concepts, {len(recipes)} craft recipes, {len(fixings)} fixings, '
          f'{len(evolved)} evolved recipes, {len(vehicles)} vehicles, {len(fluids)} fluids')
    unclassified = [r['ref_id'] for r in rows if r['family'] == 'unclassified']
    if unclassified:
        print(len(unclassified), 'unclassified:', ' '.join(unclassified[:80]))
    return 0


def write_census(version, game, blocks, items, rows, variant_rows, duplicates, recipes, fixings, evolved, vehicles, fluids, display):
    fam = collections.Counter(r['family'] for r in rows)
    sub = collections.Counter((r['family'], r['subfamily']) for r in rows)
    concepts_by_family = collections.Counter(v['family'] for v in variant_rows)
    types = collections.Counter(r['ref_item_type'] for r in rows)
    scope = collections.Counter(r['in_scope'] for r in rows)
    multi = [v for v in variant_rows if v['definitions'] > 1]
    axes = collections.Counter(a for v in multi for a in v['variant_axes'].split(';') if a)
    states = collections.Counter(s for r in rows for s in r['runtime_states'].split(';') if s)
    rcat = collections.Counter(r['category'] or '(none)' for r in recipes)
    hidden = sum(1 for r in rows if r['hidden'])
    named = sum(1 for r in rows if r['has_display_name'])
    with_recipes = sum(1 for r in rows if int(r['recipe_uses']) or int(r['recipe_outputs']) or int(r['recipe_tool_uses']))
    with_loot = sum(1 for r in rows if int(r['loot_lists']))

    L = []
    L.append('# Reference census (generated)')
    L.append('')
    L.append('_Generated by `tools/item-census/census.py`; do not edit by hand. The method, the licensing stance and how '
             'AFTERFALL uses this census are in [ITEM_SYSTEM.md](ITEM_SYSTEM.md); progress is in '
             '[ITEM_COVERAGE_REPORT.md](ITEM_COVERAGE_REPORT.md)._')
    L.append('')
    L.append('## Snapshot')
    L.append('')
    L.append('| | |')
    L.append('|---|---|')
    L.append(f'| Reference version | **{version}** (read from the locally installed game; the selected stable snapshot) |')
    L.append('| Source | The installed game\'s `media/scripts` (item, recipe, fixing, vehicle and fluid scripts), '
             '`media/lua/server/Items` and `Vehicles` (loot distribution tables) and the English item names, read '
             'locally. Public indexes were used only to cross-check the counts (below). |')
    L.append(f'| Item blocks | {blocks["item"]} |')
    L.append(f'| Unique item ids | **{len(items)}** ({len(duplicates)} ids are defined twice; the later definition wins, as in the game) |')
    L.append(f'| Ids with an English display name | {named} |')
    L.append(f'| Ids flagged hidden or obsolete | {hidden} |')
    L.append(f'| Craft recipes | {len(recipes)} |')
    L.append(f'| Repair (fixing) recipes | {len(fixings)} |')
    L.append(f'| Evolved (open-ended cooking) recipes | {len(evolved)} |')
    L.append(f'| Vehicle scripts | {len(vehicles)} |')
    L.append(f'| Fluid definitions | {len(fluids)} |')
    L.append(f'| Concepts (variant groups) | {len(variant_rows)}, of which {len(multi)} have more than one definition |')
    L.append(f'| Ids used by at least one recipe | {with_recipes} |')
    L.append(f'| Ids found in a loot table | {with_loot} |')
    L.append('')
    L.append('Cross-check with public indexes: pzmodwiki.net lists about 4,881 item entries and 1,057 crafting/repair '
             f'records for 42.22.2. Here {named} ids have an English display name and {len(recipes) + len(fixings) + len(evolved)} '
             'craft, fixing and evolved recipes were found: the same order, with the small gap explained by inclusion rules '
             '(the wiki skips some internal ids). The older 4,489-definition count for 42.20.4 (bamboogaming.net) is '
             'superseded. The 42.23 pre-release is **not** inspected: it is not installed and is kept out of the stable census.')
    L.append('')
    L.append('## By reference item type')
    L.append('')
    L.append('| Type | Ids |')
    L.append('|---|---:|')
    for t, n in types.most_common():
        L.append(f'| {t} | {n} |')
    L.append('')
    L.append('## By AFTERFALL family')
    L.append('')
    L.append('`in_scope` says whether a reference id is a player-facing item AFTERFALL must cover (`item`), a placeable '
             'furniture or fixture item (`placeable`), or engine-internal (`internal`: wound and zombie-damage overlays, '
             'body parts used to dress characters, test items). Internal ids are accounted for and excluded with a reason, '
             'never silently dropped.')
    L.append('')
    L.append('| Scope | Ids |')
    L.append('|---|---:|')
    for s, n in scope.most_common():
        L.append(f'| {s} | {n} |')
    L.append('')
    L.append('| Family | Ids | Concepts | Subfamilies (ids) |')
    L.append('|---|---:|---:|---|')
    for f, n in fam.most_common():
        subs = ', '.join(f'{s} {c}' for (ff, s), c in sorted(sub.items(), key=lambda kv: -kv[1]) if ff == f)
        L.append(f'| {f} | {n} | {concepts_by_family[f]} | {subs} |')
    L.append('')
    L.append('## Explicit variants')
    L.append('')
    L.append('A concept groups ids that are the same kind of object and differ only on an explicit axis the reference '
             'gives its own id (colour, pattern, material, size, sealed or opened, crafted or manufactured, ...). Every '
             'member keeps its own row: ids are never merged. `REFERENCE_VARIANTS.csv` lists the members of each concept.')
    L.append('')
    L.append('| Variant axis | Concepts using it |')
    L.append('|---|---:|')
    for a, n in axes.most_common():
        L.append(f'| {a} | {n} |')
    L.append('')
    L.append('## Runtime states (not separate definitions)')
    L.append('')
    L.append('States an individual item passes through at runtime are modelled as persistent instance state in AFTERFALL '
             '(`ItemState`), not as more definitions. Where the reference gives a state its own id (an opened can, a '
             'sliced loaf), that id stays a separate row above.')
    L.append('')
    L.append('| State | Ids it applies to |')
    L.append('|---|---:|')
    for s, n in states.most_common():
        L.append(f'| {s} | {n} |')
    L.append('')
    L.append('## Recipes by category')
    L.append('')
    L.append('| Category | Craft recipes |')
    L.append('|---|---:|')
    for c, n in rcat.most_common():
        L.append(f'| {c} | {n} |')
    L.append('')
    L.append('## Duplicate ids')
    L.append('')
    L.append(', '.join(f'`{d}`' for d in duplicates) or 'None.')
    L.append('')
    L.append('## Limitations')
    L.append('')
    L.append('- The classification into families and concepts is AFTERFALL\'s own, made by rules in '
             '`tools/item-census/classify.py` from each id, its type, display category, tags and body location. '
             'It is reviewed by family, not item by item; rows can be corrected by improving the rules.')
    L.append('- Loot contexts are mapped from the names of the reference\'s distribution lists to AFTERFALL\'s room '
             'contexts by keywords; lists that match no keyword give no context.')
    L.append('- Recipe relationships count recipes that name an id or one of its tags. Tags resolve to every id '
             'carrying them, so tool counts are generous.')
    L.append('- Reference numbers (weights, calories, damage, capacities) are kept only in the local research index '
             '(`tools/item-census/out/`, ignored by Git). They are not copied into AFTERFALL.')
    L.append('')
    with open(os.path.join(DOCS, 'REFERENCE_CENSUS.md'), 'w', encoding='utf-8') as f:
        f.write('\n'.join(L))


if __name__ == '__main__':
    sys.exit(main())
