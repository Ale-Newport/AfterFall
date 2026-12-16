#!/bin/sh
# From the scratch directory containing Carto's binary export. Keep the atlas beside the HTML map.
set -eu
src=$(CDPATH='' cd "$(dirname "$0")" && pwd)
dest=${1:?Pass the absolute output directory containing atlas.html and addresses.json}
python=${PYTHON:-python3}
test -f "$dest/atlas.html"
test -f "$dest/addresses.json"
test "$(wc -c < terrain)" -eq 201326592
test "$(wc -c < trees)" -eq 16777216
clang++ -O3 -std=c++17 "$src/draw.cpp" -o draw $(pkg-config --cflags --libs cairo libpng)
"$python" "$src/land.py"
./draw 4096 base.png
"$python" "$src/poster.py"
"$python" "$src/pack.py"
"$python" "$src/assemble.py" "$dest"
cp Kessel-Basin-zoom.html Kessel-Basin.jpg "$dest/"
cp proof.jpg "$dest/Kessel-Basin-vista.jpg"
./draw 16384 "$dest/Kessel-Basin-16K.png"
