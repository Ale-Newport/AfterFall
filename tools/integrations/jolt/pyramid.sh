#!/usr/bin/env bash
# Run against a local, unmodified Jolt v5.7.0 checkout and keep the release build outside Assets.
set -euo pipefail
src="${1:?Usage: pyramid.sh <JoltPhysics-5.7.0 source> <build directory> [threads]}"
build="${2:?Provide a build directory}"
cmake -S "$src/Build" -B "$build" -DCMAKE_BUILD_TYPE=Release -DINTERPROCEDURAL_OPTIMIZATION=OFF -DTARGET_PERFORMANCE_TEST=ON -DTARGET_UNIT_TESTS=OFF -DTARGET_HELLO_WORLD=OFF -DTARGET_SAMPLES=OFF -DTARGET_VIEWER=OFF
cmake --build "$build" --config Release --target PerformanceTest --parallel
"$build/PerformanceTest" -s=Pyramid -q=Discrete "-t=${3:-1}" -i=600 -repeat=3
