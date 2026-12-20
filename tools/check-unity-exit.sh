#!/usr/bin/env bash
# Measure the pinned Editor in a fresh, package-free project. No game assembly
# is loaded. Compare these logs with the complete game test and player logs.
set -eu
cd "$(dirname "$0")/.."
version=$(awk '/^m_EditorVersion: / {print $2; exit}' ProjectSettings/ProjectVersion.txt)
editor="${UNITY:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
if [[ ! -x "$editor" ]]; then
    echo "Set UNITY to the Unity $version Editor executable." >&2
    exit 1
fi
mkdir -p Logs
output=$(mktemp -d "$PWD/Logs/editor-exit.XXXXXX")
project="$output/control"
mkdir -p "$project/Assets" "$project/Packages" "$project/ProjectSettings"
cp ProjectSettings/ProjectVersion.txt "$project/ProjectSettings/"
printf '%s\n' '{"dependencies":{}}' > "$project/Packages/manifest.json"
echo "Raw logs in $output"

measure_exit() {
    local label=$1
    shift
    local log="$output/$label.log"
    "$editor" -batchmode -quit -projectPath "$project" -logFile "$log" -disableManagedDebugger "$@"
    if ! grep -q 'Exiting batchmode successfully' "$log"; then
        echo "$label did not finish a clean batch command. Inspect $log." >&2
        return 1
    fi
    printf '%s   Mono thread notices %s   temporary allocator diagnostics %s\n' "$label" \
        "$(grep -c 'may have been prematurely finalized' "$log" || true)" \
        "$(grep -Ec 'JobTempAlloc|TLS Allocator .*unfreed' "$log" || true)"
}

# Recheck the warm project without changing any interactive Editor preference.
measure_exit cold -job-worker-count 0
measure_exit workers -job-worker-count 3
measure_exit serial -job-worker-count 0
measure_exit headless -job-worker-count 0 -nographics
