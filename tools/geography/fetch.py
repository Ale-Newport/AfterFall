"""Freeze small source extracts. No network calls in the game or the compiler."""
import concurrent.futures as futures
import datetime
import gzip
import hashlib
import json
import pathlib
import sys
import time
import requests
from overturemaps.core import record_batch_reader

RELEASE = "2026-11-18.0"
SITES = {
    "market": ("York, Micklegate", -1.0877, 53.9572),
    "row": ("York, South Bank", -1.0886, 53.9464),
    "garden": ("York, Heworth", -1.0556, 53.9682),
    "green": ("Haxby", -1.0739, 54.0167),
    "works": ("York, Clifton Moor", -1.0995, 53.9875),
    "quay": ("Whitby, West Cliff", -0.6213, 54.4876),
    "fields": ("Askham Richard", -1.1906, 53.9249),
}
CACHE = pathlib.Path(sys.argv[1])
CACHE.mkdir(exist_ok=True, parents=True)


def fetch(site):
    key, (place, lon, lat) = site
    bounds = [round(v, 6) for v in (lon-.003, lat-.0018, lon+.003, lat+.0018)]
    url = "https://api.openstreetmap.org/api/0.6/map?bbox=" + ",".join(map(str, bounds))
    for kind in ("osm", "building", "building_part"):
        path = CACHE / f"{key}.{kind}.gz"
        if path.is_file():
            continue
        for attempt in range(3):
            try:
                if kind == "osm":
                    response = requests.get(url, headers={"User-Agent": "AfterfallWorld/2 github.com/Ale-Newport/AfterFall"}, timeout=40)
                    response.raise_for_status()
                    raw = response.content
                    assert b"<osm " in raw
                else:
                    reader = record_batch_reader(kind, bounds, RELEASE, 15, 60)
                    if reader is None:
                        raise ValueError("Missing Overture reader")
                    table = reader.read_all()
                    columns = ("id", "version", "sources", "geometry", "class", "subtype", "height",
                               "num_floors", "building_id", "has_parts", "is_underground", "roof_shape")
                    rows = table.select([c for c in columns if c in table.column_names]).to_pylist()
                    for row in rows:
                        row["geometry"] = row["geometry"].hex()
                    raw = json.dumps(sorted(rows, key=lambda r: r["id"]), sort_keys=True).encode()
                path.write_bytes(gzip.compress(raw, mtime=0))
                print(path, len(raw), flush=True)
                break
            except Exception as exc:
                print(key, kind, str(exc)[:300], flush=True)
                if attempt == 2:
                    raise
                time.sleep(4 * (attempt+1))
    return dict(place=place, bbox=bounds, osm=url, date=datetime.datetime.now(datetime.timezone.utc).date().isoformat(),
                release=RELEASE, sha256={p.name: hashlib.sha256(gzip.decompress(p.read_bytes())).hexdigest()
                                        for p in sorted(CACHE.glob(key+".*.gz"))})


with futures.ThreadPoolExecutor(max_workers=2) as pool:
    manifest = dict(zip(SITES, pool.map(fetch, SITES.items())))
(CACHE / "sources.json").write_text(json.dumps(manifest, indent=2)+"\n")
