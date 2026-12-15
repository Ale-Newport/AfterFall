"""Export Kesselmouth pavement from Material Maker into the Unity Resources folder."""
import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

SOURCE = Path(__file__).resolve().parent / "KesselPaving.ptex"
DEST = SOURCE.parents[2] / "Assets/_Afterfall/Resources/Materials/KesselPaving"

def import_maps(directory):
    maps = [directory / f"KesselPaving_{name}.png" for name in ("albedo", "normal", "metal_smoothness")]
    for texture in maps:
        header = texture.read_bytes()[:24]
        if header[:8] != b"\x89PNG\r\n\x1a\n" or header[16:24] != (512).to_bytes(4, "big") * 2:
            raise ValueError(f"Expected a 512 px PNG texture at {texture}")
    DEST.mkdir(parents=True, exist_ok=True)
    for texture in maps:
        shutil.copyfile(texture, DEST / texture.name)

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("material_maker", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as out:
        subprocess.run([str(args.material_maker.resolve()), "--export-material", "--target", "Unity/URP",
                        "--size", "512", "-o", out, str(SOURCE)], check=True)
        import_maps(Path(out))
