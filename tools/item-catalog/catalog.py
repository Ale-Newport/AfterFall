#!/usr/bin/env python3
"""AFTERFALL item catalogue generator.

    python3 tools/item-catalog/catalog.py build     # census -> Content/Items/<family>.json + item_packs.json
    python3 tools/item-catalog/catalog.py report    # evidence -> statuses in REFERENCE_ITEMS.csv, coverage report, family docs

`build` reads only the committed census classification (docs/items/REFERENCE_ITEMS.csv: reference ids,
family, subfamily, concept, variant and context columns) and AFTERFALL's own templates (templates.py,
vocab.py, names.py). It makes one AFTERFALL item per cleaned concept; concepts that differ only in looks, brand or
numbering share an item. `report` combines that with two evidence files written by the checks:

- docs/items/evidence/item_visuals.json: the art preview tool's model check
  (`dotnet ArtPreview.dll catalog docs/items/evidence`);
- docs/items/evidence/item_sweep.json: the catalogue sweep test
  (`AFTERFALL_ITEM_EVIDENCE=docs/items/evidence dotnet test ... --filter CatalogSweep`).

Statuses are cumulative (see docs/items/ITEM_SYSTEM.md); only TESTED counts as complete.
"""

import collections
import csv
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import names  # noqa: E402
import templates  # noqa: E402
from templates import Ctx, CRAFT_TOOL_ACTIONS, FAMILY_BUILDERS, IMPLEMENTED_SYSTEMS, SHARPENING_ACTIONS, TOOL_ACTIONS_IMPLEMENTED  # noqa: E402
from vocab import EXCLUDE, EXISTING, check_clean, clean_tail, display_name, key_tail  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CENSUS = os.path.join(ROOT, "docs/items/REFERENCE_ITEMS.csv")
CONTENT = os.path.join(ROOT, "Assets/_Afterfall/Resources/Content")
SHAPES = os.path.join(ROOT, "Assets/_Afterfall/Scripts/Presentation/Art/Items")
EVIDENCE = os.path.join(ROOT, "docs/items/evidence")
DOCS = os.path.join(ROOT, "docs/items")

STATUSES = ["DISCOVERED", "SPECIFIED", "REGISTERED", "VISUALIZED", "IMPLEMENTED", "INTEGRATED", "TESTED"]

# When one cleaned concept is classified into several families, the item goes to the first of these.
FAMILY_PRIORITY = ["farming", "food", "drink", "medical", "firearm", "ammunition", "weapon_part", "explosive", "melee_weapon", "tool",
                   "cookware", "bag", "armor", "clothing", "accessory", "electronics", "light_fire", "camping", "fishing_hunting",
                   "vehicle_part", "construction_material", "industrial_material", "animal_product", "security", "literature",
                   "household", "salvage", "furniture"]

SYSTEM_NOTES = {
    "wear": "equipment slots (worn items)", "container": "bags with their own contents", "readable": "reading",
    "firearm": "firearms", "ammo": "ammunition and magazines", "attachment": "firearm accessories", "explosive": "thrown and placed devices", "farming": "crops, fertiliser and sprays",
    "animals": "animal husbandry", "fishing": "fishing", "trapping": "trapping", "sleep": "sleeping gear", "camp": "tents", "deploy": "set up from the backpack",
    "light": "hand-held lights", "fire_start": "lighting fires with tools", "radio": "radios", "power": "portable power",
    "electronics": "electrical devices", "vehicle_parts": "fitting vehicle parts", "locks": "padlocks and spare keys",
    "music": "playing instruments", "smoking": "smoking", "cosmetics": "cosmetics", "utility": "the item's own action", "extinguish": "putting out fires", "camera": "taking photographs", "umbrella": "keeping the rain off", "furniture": "furniture set down at a settlement",
    "paint": "painting", "finish": "wall finishes", "charge": "battery charging", "first_aid": "first aid", "gas": "gas bottles", "navigation": "compasses",
}


def registered_shapes():
    names = set()
    for fn in os.listdir(SHAPES):
        if fn.startswith("ItemShapes.") and fn.endswith(".cs"):
            with open(os.path.join(SHAPES, fn), encoding="utf-8") as f:
                names.update(re.findall(r'Add\(g, "([a-z0-9_]+)"', f.read()))
    return names


def load_census():
    with open(CENSUS, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def existing_items():
    with open(os.path.join(CONTENT, "items.json"), encoding="utf-8") as f:
        return {i["id"]: i for i in json.load(f)}


def build(write=True):
    rows = load_census()
    shapes = registered_shapes()
    existing = existing_items()
    groups = collections.OrderedDict()
    outside = {}  # ref id -> (status note, reason)
    furniture_keys = set()
    for r in rows:
        ref = r["ref_id"]
        if r["in_scope"] == "internal":
            outside[ref] = "internal: engine-internal (wound, damage overlay, body part or placeholder)"
            continue
        tail = r["concept"].split(".", 1)[1]
        if r["in_scope"] == "placeable" or r["family"] == "furniture":
            # Furniture: the reference's moveable keys are grouped into AFTERFALL's own pieces (templates.FURNITURE_IDS);
            # a key not yet listed stays deferred to a later batch.
            fkey = clean_tail(key_tail(tail, r["variant_tokens"]))
            if fkey in templates.FURNITURE_INTERNAL:
                outside[ref] = "internal: " + templates.FURNITURE_INTERNAL[fkey]
                continue
            if fkey in templates.FURNITURE_MATERIALS:
                # A salvaged window or broken glass is a material, not a piece set down: grouped under its own key.
                groups.setdefault(templates.FURNITURE_MATERIALS[fkey], []).append(dict(r, family="construction_material", subfamily="glass"))
                continue
            fid = templates.FURNITURE_IDS.get(fkey)
            if fid is None:
                outside[ref] = "deferred: placeable furniture (a later batch)"
                continue
            furniture_keys.add(fid)
            groups.setdefault(fid, []).append(dict(r, family="furniture"))
            continue
        if tail in EXCLUDE:
            outside[ref] = "internal: " + EXCLUDE[tail]
            continue
        key = clean_tail(key_tail(tail, r["variant_tokens"]))
        if not key:
            key = r["subfamily"]
        assert key not in furniture_keys, f"{key} is both a furniture piece and another item"
        groups.setdefault(key, []).append(r)

    # Every furniture piece is its own group: no other item shares its id.
    for fid in furniture_keys:
        assert fid not in existing and all(m["family"] == "furniture" for m in groups[fid]), fid
    packs = collections.defaultdict(list)
    meta = {}          # afterfall id -> {family, needs, refs}
    ref_to_id = {}
    used_ids = set(existing)
    for key, members in groups.items():
        refs = [m["ref_id"] for m in members]
        if key in EXISTING:
            for ref in refs:
                ref_to_id[ref] = EXISTING[key]
            meta.setdefault(EXISTING[key], {"family": "", "needs": [], "refs": [], "existing": True})["refs"].extend(refs)
            continue
        fams = collections.Counter(m["family"] for m in members)
        family = sorted(fams, key=lambda f: (FAMILY_PRIORITY.index(f) if f in FAMILY_PRIORITY else 99))[0]
        subs = collections.Counter(m["subfamily"] for m in members if m["family"] == family)
        sub = subs.most_common(1)[0][0]
        name = display_name(key, family)  # the words of the key as filed; names.settle has the last word
        item_id = key
        if item_id in used_ids:
            item_id = key + "_" + family.split("_")[0]
        n = 2
        while item_id in used_ids:
            item_id = f"{key}_{n}"
            n += 1
        used_ids.add(item_id)
        loot_lists = sum(int(m["loot_lists"] or 0) for m in members)
        contexts = set(t for m in members for t in m["spawn_contexts"].split(";") if t)
        ctx = Ctx(item_id, name, family, sub, key.split("_"), refs, loot_lists, contexts)
        built = FAMILY_BUILDERS[family](ctx)
        if built is None:
            for ref in refs:
                outside[ref] = "deferred: placeable furniture (a later batch)"
            continue
        it, needs = built
        needs = templates.finish(ctx, it, needs)
        it["family"] = family if it.get("family") in (None, "", family) else it["family"]
        resolve_art(it, shapes)
        needs = templates.salvage(ctx, it, needs)
        names.settle(it)
        check_clean(key, it["name"])
        tidy(it)
        packs[it["family"]].append(it)
        meta[item_id] = {"family": it["family"], "needs": sorted(set(needs)), "refs": refs, "existing": False}
        for ref in refs:
            ref_to_id[ref] = item_id

    names.check(list(existing.values()) + [i for p in packs.values() for i in p])

    # Food that leaves an empty tin behind only does so when the tin is in the catalogue.
    all_ids = set(existing) | {i["id"] for p in packs.values() for i in p}
    for p in packs.values():
        for it in p:
            if "food" in it and it["food"].get("returns") and it["food"]["returns"] not in all_ids:
                it["food"]["returns"] = ""

    if write:
        folder = os.path.join(CONTENT, "Items")
        os.makedirs(folder, exist_ok=True)
        pack_names = []
        for family in sorted(packs):
            name = "catalog_" + family
            pack_names.append(name)
            with open(os.path.join(folder, name + ".json"), "w", encoding="utf-8") as f:
                json.dump(sorted(packs[family], key=lambda i: i["id"]), f, indent=1, ensure_ascii=False)
                f.write("\n")
        for fn in os.listdir(folder):
            if fn.endswith(".json") and fn[:-5] not in pack_names:
                os.remove(os.path.join(folder, fn))
                meta_path = os.path.join(folder, fn + ".meta")
                if os.path.exists(meta_path):
                    os.remove(meta_path)
        with open(os.path.join(CONTENT, "item_packs.json"), "w", encoding="utf-8") as f:
            json.dump(pack_names, f, indent=1)
            f.write("\n")
        print(f"{sum(len(p) for p in packs.values())} catalogue items in {len(packs)} packs; "
              f"{len(ref_to_id)} reference ids covered, {len(outside)} outside the catalogue")
    return rows, packs, meta, ref_to_id, outside


def resolve_art(it, shapes):
    a = it.get("art")
    if not a:
        return
    cands = a["shape"] if isinstance(a["shape"], list) else [a["shape"]]
    chosen = next((s for s in cands if s in shapes), cands[0])
    a["shape"] = chosen
    a["colors"] = [c for c in a.get("colors", [])]
    if not a.get("p"):
        a.pop("p", None)
    if not a["colors"]:
        a.pop("colors")


def tidy(it):
    for l in it.get("loot", []):
        l["max"] = min(l["max"], it["maxStack"])
        l["min"] = min(l["min"], l["max"])
    for k in ("description",):
        it[k] = re.sub(r"\s+", " ", it[k]).strip()
    for k in [k for k, v in it.items() if v in ("", [], None) and k not in ("id", "name", "description")]:
        del it[k]


# ----------------------------------------------------------------------------------------------- report

def load_json(path):
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as f:
        return json.load(f)


# The sweep check (CatalogSweepTests) that proves each need works for an item.
NEED_EVIDENCE = {"wear": "wear", "salvage": "salvage", "readable": "readable", "container": "container", "food": "food", "fluid": "fluid", "consumable": "consumable", "melee": "melee", "harvest": "harvest",
                 "fuel": "fuel", "material": "material", "tool:chop": "harvest", "tool:mine": "harvest", "tool:hammer": "hammer",
                 "tool:cut": "harvest", "firearm": "firearm", "ammo": "ammo", "attachment": "attachment", "light": "light",
                 "fire_start": "fire_start", "farming": "farming", "tool:till": "till", "tool:dig": "dig", "tool:reap": "reap",
                 "comfort": "comfort", "tool:open_can": "open_can"}
# A crafting tool is proven by crafting a recipe that names it (and wearing it); a whetstone or file by sharpening a blade.
NEED_EVIDENCE.update({f"tool:{a}": a for a in CRAFT_TOOL_ACTIONS | SHARPENING_ACTIONS})
NEED_EVIDENCE.update({"fishing": "fishing", "trapping": "trapping", "sleep": "sleep", "camp": "camp", "navigation": "navigation", "deploy": "deploy"})
# Paint and wallpaper are proven by finishing a wall with them; brushes and trowels by finishing a wall with each.
NEED_EVIDENCE.update({"paint": "finish", "finish": "finish", "tool:paint": "paint", "tool:plaster": "plaster"})
# Vehicle parts are proven by fitting each to a vehicle; the jack by lifting one for a wheel, the foot pump by pumping tyres,
# the charger by charging a battery from a powered network.
NEED_EVIDENCE.update({"vehicle_parts": "vehicle_part", "charge": "charge", "tool:lift": "lift", "tool:inflate": "inflate"})
NEED_EVIDENCE.update({"first_aid": "first_aid", "tool:extract": "extract", "tool:suture": "suture", "tool:lance": "lance",
                      "tool:examine": "examine", "tool:cut_dressing": "cut_dressing"})
# Padlocks are proven by going on a store and coming off; keys by opening a lock; blanks by being cut; cards by a latch;
# bolt cutters by cutting a padlock off.
NEED_EVIDENCE.update({"locks": "lock", "tool:cut_lock": "cut_lock"})
# Radios are proven by being switched on and doing their kind's work (the forecast, a call, the settlement's set); a car
# battery by being swapped into a car; a hose by siphoning a tank.
NEED_EVIDENCE.update({"radio": "radio", "power": "battery_swap", "tool:siphon": "siphon"})
# A funnel is proven by a jerrycan pouring faster through it.
NEED_EVIDENCE.update({"tool:pour": "pour"})
# A tow chain by hitching a car behind another that pulls it, and unhitching it again.
NEED_EVIDENCE.update({"tool:tow": "tow"})
# A smoke mask by breathing clean in smoke while its filter lasts; a filter by being fitted into a clogged mask.
NEED_EVIDENCE.update({"mask": "mask", "filter": "filter"})
NEED_EVIDENCE.update({"whistle": "whistle", "purify": "purify", "device": "device", "extinguish": "extinguish"})
NEED_EVIDENCE.update({"camera": "camera", "umbrella": "umbrella", "furniture": "furniture"})
# Animal supplies are proven at a pasture: a leash leads a sheep home, feed and a water dish set down feed and water it, a bow
# tie makes it a prize; shears by shearing a grown fleece off as wool.
NEED_EVIDENCE.update({"animals": "animals", "tool:shear": "shear"})


def implemented(m, caps=None):
    """Whether every need of an item is backed by a system and, given the sweep's capabilities, was exercised."""
    if m.get("existing"):
        return True, []
    missing = []
    for n in m["needs"]:
        if n.startswith("tool:"):
            if n[5:] not in TOOL_ACTIONS_IMPLEMENTED:
                missing.append(n)
                continue
        elif n not in IMPLEMENTED_SYSTEMS:
            missing.append(n)
            continue
        if caps is not None and NEED_EVIDENCE.get(n) not in caps and n not in ("fuel_can", "keys"):
            missing.append(n + " (not exercised)")
    return not missing, missing


def report():
    rows, packs, meta, ref_to_id, outside = build(write=False)
    visuals = load_json(os.path.join(EVIDENCE, "item_visuals.json")) or {"items": {}}
    sweep = load_json(os.path.join(EVIDENCE, "item_sweep.json")) or {"items": {}}
    vis = visuals.get("items", {})
    swp = sweep.get("items", {})

    item_status = {}
    item_missing = {}
    for item_id, m in meta.items():
        s = "SPECIFIED"
        e = swp.get(item_id)
        v = vis.get(item_id)
        ok_impl, missing = implemented(m, set(e.get("capabilities", [])) if e else set())
        item_missing[item_id] = missing
        if e and e.get("registered"):
            s = "REGISTERED"
            if v and (not v.get("standIn") or v.get("handDrawn")) and not v.get("problem"):
                s = "VISUALIZED"
                if ok_impl:
                    s = "IMPLEMENTED"
                    if e.get("integrated"):
                        s = "INTEGRATED"
                        if e.get("inventory") and e.get("save") and not e.get("errors"):
                            s = "TESTED"
        item_status[item_id] = s

    # Reference rows: status, AFTERFALL id.
    out_rows = []
    counts = collections.Counter()
    fam_counts = collections.defaultdict(collections.Counter)
    for r in rows:
        ref = r["ref_id"]
        if ref in ref_to_id:
            r["afterfall_id"] = ref_to_id[ref]
            r["status"] = item_status.get(ref_to_id[ref], "SPECIFIED")
        else:
            r["afterfall_id"] = ""
            note = outside.get(ref, "")
            r["status"] = "OUT_OF_SCOPE" if note.startswith("internal") else "DISCOVERED"
        counts[r["status"]] += 1
        fam_counts[r["family"]][r["status"]] += 1
        out_rows.append(r)
    with open(CENSUS, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator="\n")
        w.writeheader()
        w.writerows(out_rows)

    write_coverage(counts, fam_counts, item_status, item_missing, meta, packs, outside, visuals, sweep)
    write_family_docs(packs, item_status, item_missing)
    print("Reference ids by status: " + ", ".join(f"{s} {counts[s]}" for s in STATUSES + ["OUT_OF_SCOPE"] if counts[s]))
    ic = collections.Counter(item_status.values())
    print("AFTERFALL items by status: " + ", ".join(f"{s} {ic[s]}" for s in STATUSES if ic[s]))


def at_least(counter, status):
    i = STATUSES.index(status)
    return sum(v for k, v in counter.items() if k in STATUSES and STATUSES.index(k) >= i)


def write_coverage(counts, fam_counts, item_status, item_missing, meta, packs, outside, visuals, sweep):
    total_scope = sum(v for k, v in counts.items() if k != "OUT_OF_SCOPE")
    ic = collections.Counter(item_status.values())
    lines = [
        "# Item coverage report (generated)", "",
        "_Generated by `tools/item-catalog/catalog.py report` from the census, the catalogue packs and the evidence files in "
        "`docs/items/evidence/`; do not edit by hand. Statuses are defined in [ITEM_SYSTEM.md](ITEM_SYSTEM.md#statuses); "
        "only **TESTED** counts as complete, and no status means a human has play-tested the item._", "",
        "## Reference ids", "",
        f"{total_scope} reference ids are in scope ({counts['OUT_OF_SCOPE']} engine-internal ids are out of scope).", "",
        "| Status (at least) | Reference ids | Share |", "|---|---:|---:|",
    ]
    for s in STATUSES[1:]:
        n = at_least(counts, s)
        lines.append(f"| {s} | {n} | {100.0 * n / max(1, total_scope):.1f} % |")
    lines += ["", f"Exactly DISCOVERED (no AFTERFALL item yet): {counts['DISCOVERED']}. "
              f"Of those, {sum(1 for v in outside.values() if v.startswith('deferred'))} are placeable furniture, deferred to a later batch.", ""]
    lines += ["## AFTERFALL items", "",
              f"{len(item_status)} AFTERFALL items cover these ids ({sum(1 for m in meta.values() if m.get('existing'))} existing items, "
              f"{sum(len(p) for p in packs.values())} catalogue items).", "",
              "| Status (exactly) | Items |", "|---|---:|"]
    for s in STATUSES[1:]:
        lines.append(f"| {s} | {ic[s]} |")
    lines += ["", "## By family (reference ids)", "",
              "| Family | In scope | Specified | Registered | Visualized | Implemented | Integrated | Tested |",
              "|---|---:|---:|---:|---:|---:|---:|---:|"]
    for fam in sorted(fam_counts):
        c = fam_counts[fam]
        scope = sum(v for k, v in c.items() if k != "OUT_OF_SCOPE")
        if not scope:
            continue
        lines.append(f"| {fam} | {scope} | " + " | ".join(str(at_least(c, s)) for s in STATUSES[1:]) + " |")
    missing = collections.Counter(n for ms in item_missing.values() for n in ms)
    lines += ["", "## What holds items back", "",
              "Items stop at VISUALIZED while a system their real function needs is missing:", "",
              "| Missing system | Items waiting |", "|---|---:|"]
    for n, k in missing.most_common():
        label = SYSTEM_NOTES.get(n, n.replace("tool:", "tool action: "))
        lines.append(f"| {label} (`{n}`) | {k} |")
    vis_items = visuals.get("items", {})
    broken = sorted(i for i, v in vis_items.items() if v.get("problem") and i in meta)
    stand = sorted(i for i, v in vis_items.items() if v.get("standIn") and not v.get("handDrawn") and i in meta)
    errs = {i: e.get("errors") for i, e in sweep.get("items", {}).items() if e.get("errors")}
    lines += ["", "## Evidence", "",
              f"- Model check: {len(vis_items)} items checked; {len(broken)} broken, {len(stand)} on the generic stand-in model."
              + (f" Stand-ins: {', '.join(stand[:40])}{' …' if len(stand) > 40 else ''}." if stand else ""),
              f"- Catalogue sweep: {len(sweep.get('items', {}))} items exercised; {len(errs)} with errors."
              + (" " + "; ".join(f"{k}: {', '.join(v)}" for k, v in list(errs.items())[:20]) if errs else ""),
              "- Visual review: the generated icon sheets and the Unity gallery (`tools/gallery.sh items`) are looked at by a person or "
              "the agent; a passing check is not proof that a model looks right.", ""]
    with open(os.path.join(DOCS, "ITEM_COVERAGE_REPORT.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))


def recipe_uses():
    """Recipe ids that make and that use each item, over recipes.json and the catalogue's recipe packs."""
    made, used = collections.defaultdict(list), collections.defaultdict(list)
    files = [os.path.join(CONTENT, "recipes.json")]
    manifest = load_json(os.path.join(CONTENT, "recipe_packs.json")) or []
    files += [os.path.join(CONTENT, "Recipes", p + ".json") for p in manifest]
    for fn in files:
        for r in load_json(fn) or []:
            for o in r.get("outputs", []):
                made[o.split(":")[0]].append(r["id"])
            for a in r.get("inputs", []):
                used[a.split(":")[0]].append(r["id"])
    return made, used


def short_list(ids, n=3):
    ids = sorted(set(ids))
    return ", ".join(ids[:n]) + (f" (+{len(ids) - n})" if len(ids) > n else "")


def write_family_docs(packs, item_status, item_missing):
    made, used = recipe_uses()
    folder = os.path.join(DOCS, "catalog")
    os.makedirs(folder, exist_ok=True)
    for fn in os.listdir(folder):
        if fn.endswith(".md"):
            os.remove(os.path.join(folder, fn))
    index = ["# Catalogue items by family (generated)", "", "_Generated by `tools/item-catalog/catalog.py report`._", "",
             "| Family | Items | Tested |", "|---|---:|---:|"]
    for fam in sorted(packs):
        items = sorted(packs[fam], key=lambda i: (i.get("subcategory", ""), i["name"]))
        tested = sum(1 for i in items if item_status.get(i["id"]) == "TESTED")
        index.append(f"| [{fam}]({fam}.md) | {len(items)} | {tested} |")
        lines = [f"# {fam.replace('_', ' ').title()} (generated)", "", "_Generated by `tools/item-catalog/catalog.py report`; "
                 "the source is `Assets/_Afterfall/Resources/Content/Items/catalog_" + fam + ".json`._", "",
                 "| Item | Id | Sub | Capabilities | Model | Loot | Made by | Used in | Status | Waiting for |",
                 "|---|---|---|---|---|---|---|---|---|---|"]
        for i in items:
            caps = [k for k in ("food", "fluid", "consumable", "tool", "wear", "container", "readable") if k in i]
            loot = ", ".join(l["in"] for l in i.get("loot", []))
            waiting = ", ".join(item_missing.get(i["id"], []))
            lines.append(f"| {i['name']} | `{i['id']}` | {i.get('subcategory', '')} | {', '.join(caps)} | {i.get('art', {}).get('shape', '')} | "
                         f"{loot} | {short_list(made.get(i['id'], []))} | {short_list(used.get(i['id'], []))} | "
                         f"{item_status.get(i['id'], '')} | {waiting} |")
        with open(os.path.join(folder, fam + ".md"), "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
    with open(os.path.join(folder, "README.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(index) + "\n")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "build"
    if cmd == "build":
        build()
    elif cmd == "report":
        report()
    else:
        print(__doc__)
        sys.exit(2)
