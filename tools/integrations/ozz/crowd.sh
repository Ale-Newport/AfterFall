#!/usr/bin/env bash
# Builds release tools and converts the same controls that GaitClips samples.
set -euo pipefail
src="$(cd "${1:?Usage: crowd.sh <ozz source> <build directory> <output directory>}" && pwd)"
mkdir -p "${2:?Provide a build directory}" "${3:?Provide an output directory}"
build="$(cd "$2" && pwd)"
out="$(cd "$3" && pwd)"
here="$(cd "$(dirname "$0")" && pwd)"
motion="$here/../../../Assets/_Afterfall/Resources/Characters/Motion"
cmake -S "$src" -B "$build" -DCMAKE_BUILD_TYPE=Release -Dozz_build_samples=OFF -Dozz_build_tests=OFF -Dozz_build_howtos=OFF -Dozz_build_fbx=OFF -Dozz_build_data=OFF -Dozz_build_gltf=ON
cmake --build "$build" --target gltf2ozz --parallel
c++ -O3 -std=c++17 -I"$src/include" "$here/sample_crowd.cc" "$build/src/animation/runtime/libozz_animation_r.a" "$build/src/base/libozz_base_r.a" -o "$out/sample_crowd"
for clip in walk run idle limp; do
    mkdir -p "$out/$clip"
    cd "$out/$clip"
    python3 "$here/gait_gltf.py" "$motion/$clip.json" "$clip.gltf"
    "$build/src/animation/offline/gltf/gltf2ozz" "--file=$clip.gltf"
    "$out/sample_crowd" skeleton.ozz "$clip.ozz"
done
