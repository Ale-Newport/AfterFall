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
    "$editor" -batchmode -quit -projectPath "$project" -logFile "$output/$label.log" -disableManagedDebugger "$@"
    report_exit "$label"
}

report_exit() {
    local label=$1
    local log="$output/$label.log"
    # EditorApplication.Exit(0) completes cleanup without the -quit banner.
    local marker='Exiting batchmode successfully'
    if [[ "$label" = reload ]]; then marker='PlayerConnection::Cleanup'; fi
    if ! grep -Fq "$marker" "$log"; then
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

# Exercise both Play Mode transitions in the same project with a single
# Editor-only script. SessionState survives the two assembly reloads.
mkdir -p "$project/Assets/Editor"
cat > "$project/Assets/Editor/ExitControl.cs" <<'CS'
using UnityEditor;

[InitializeOnLoad]
public static class ExitControl
{
    const string Key = "ExitControl.Start";

    static ExitControl()
    {
        EditorApplication.playModeStateChanged += Transition;
        EditorApplication.update += CheckTimeout;
    }

    public static void Run()
    {
        SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    static void CheckTimeout()
    {
        float start = SessionState.GetFloat(Key, -1);
        if (start >= 0 && EditorApplication.timeSinceStartup - start > 120)
            EditorApplication.Exit(2);
    }

    static void Transition(PlayModeStateChange state)
    {
        if (SessionState.GetFloat(Key, -1) < 0) return;
        UnityEngine.Debug.Log("[ExitControl] " + state);
        if (state == PlayModeStateChange.EnteredPlayMode)
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseFloat(Key);
            EditorApplication.delayCall += () => EditorApplication.Exit(0);
        }
    }
}
CS
log="$output/reload.log"
"$editor" -batchmode -projectPath "$project" -logFile "$log" -disableManagedDebugger \
    -job-worker-count 0 -executeMethod ExitControl.Run
for phase in EnteredPlayMode EnteredEditMode; do
    if ! grep -Fq "[ExitControl] $phase" "$log"; then
        echo "Missing $phase. Inspect $log." >&2
        exit 1
    fi
done
report_exit reload
