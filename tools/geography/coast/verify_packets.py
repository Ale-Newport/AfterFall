"""Rebuild every released coast in isolation and compare it with the shipped packet."""

import subprocess
import sys
import tempfile
from pathlib import Path


def verify():
    here = Path(__file__).resolve().parent
    world = here.parents[2] / "Assets/_Afterfall/Scripts/Domain/World"
    with tempfile.TemporaryDirectory() as output:
        for name, flags in (
            ("Coast", []),
            ("Northbridge", ["--northbridge"]),
            ("Hillside", ["--hillside"]),
        ):
            target = Path(output) / f"{name}Geography.cs"
            subprocess.run(
                [
                    sys.executable,
                    "-B",
                    here / "compile.py",
                    here / "south.json.gz",
                    target,
                    *flags,
                ],
                check=True,
            )
            if target.read_bytes() != (world / target.name).read_bytes():
                raise SystemExit(
                    f"{target.name} changed. Check the terrain and placement inputs."
                )
            print(f"{target.name} matches the shipped packet.", flush=True)


if __name__ == "__main__":
    verify()
