"""Export the basin terrain materials from Material Maker into Unity Resources."""
import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

SOURCE = Path(__file__).resolve().parent
MATERIALS = ("KesselPaving", "HighwayAsphalt", "BasinEarth", "ArcadeCeramic", "QuayBrick")
DEST = SOURCE.parents[1] / "Assets/_Afterfall/Resources/Materials"

def import_maps(directory, material):
    maps = [directory / f"{material}_{name}.png" for name in ("albedo", "normal", "metal_smoothness")]
    for texture in maps:
        header = texture.read_bytes()[:24]
        if header[:8] != b"\x89PNG\r\n\x1a\n" or header[16:24] != (512).to_bytes(4, "big") * 2:
            raise ValueError(f"Expected a 512 px PNG texture at {texture}")
    dest = DEST / material
    dest.mkdir(parents=True, exist_ok=True)
    for texture in maps:
        shutil.copyfile(texture, dest / texture.name)

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("material_maker", type=Path)
    parser.add_argument("--material", choices=MATERIALS)
    args = parser.parse_args()
    for material in (args.material,) if args.material else MATERIALS:
        with tempfile.TemporaryDirectory() as out:
            subprocess.run([str(args.material_maker.resolve()), "--export-material", "--target", "Unity/URP",
                            "--size", "512", "-o", out, str(SOURCE / (material + ".ptex"))], check=True)
            import_maps(Path(out), material)
