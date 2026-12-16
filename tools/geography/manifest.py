"""Audit versioned inputs and shipped exports used by the active basin contract. Run at the repository root."""
from hashlib import sha256
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parents[2]
files = []


def include(path, version, source, license_name, purpose):
    p = ROOT / path
    files.append(dict(path=str(path), version=version, source=source, license=license_name, purpose=purpose,
                      sha256=sha256(p.read_bytes()).hexdigest(), bytes=p.stat().st_size))


mm = "https://github.com/RodZill4/material-maker"
for name in ("ArcadeCeramic", "QuayBrick"):
    include(f"tools/materials/{name}.ptex", "1.8", mm, "MIT", "Modified floor2 source graph")
    for channel in ("albedo", "metal_smoothness", "normal"):
        include(f"Assets/_Afterfall/Resources/Materials/{name}/{name}_{channel}.png", "1.8", mm, "MIT",
                "Smoothness reference for scalar" if channel == "metal_smoothness" else "AfterfallSurface " + channel)

for name in ("BasinAtlas.Data.cs",):
    include("Assets/_Afterfall/Scripts/Domain/World/" + name, "yorkshire-20261118-v1",
            "tools/geography/extracts/sources.json", "ODbL-1.0", "Compiled road edges and fitted envelopes")
for key, meta in json.loads((ROOT / "tools/geography/extracts/sources.json").read_text()).items():
    for name in sorted(meta["extracts"]):
        osm = name.endswith(".osm.gz")
        include("tools/geography/extracts/" + name, meta["date"] if osm else meta["release"],
                meta["osm"] if osm else "https://stac.overturemaps.org/" + meta["release"] + "/catalog.json",
                "ODbL-1.0", "Frozen " + key + " extract")

out = dict(contract="basin3.3/plan3/catalogue3/yorkshire-20261118-v1",
           previous="basin3.2/plan2/catalogue2/yorkshire-20261118-v1",
           credits=["© OpenStreetMap contributors", "Overture Maps Foundation", "Microsoft ML Buildings",
                    "Material Maker, see tools/materials/LICENSE-Material-Maker.md"],
           files=files)
(ROOT / "tools/geography/manifest.json").write_text(json.dumps(out, indent=2, ensure_ascii=False)+"\n")
