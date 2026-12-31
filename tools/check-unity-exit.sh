#!/usr/bin/env bash
# Exercise the Editor-only fix in a package-free project. Use --baseline to
# measure the same Editor without the plug-in or any AFTERFALL code.
set -eu
cd "$(dirname "$0")/.."
baseline=0
case "${1:-}" in
    --baseline) baseline=1 ;;
    ""|--interactive) ;;
    *) echo "usage: $0 [--baseline|--interactive]" >&2; exit 2 ;;
esac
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
if [[ $baseline == 0 ]]; then
    mkdir -p "$project/Assets/_Afterfall/Scripts/Editor" "$project/tools"
    cp Assets/_Afterfall/Scripts/Editor/MacEditorThreads.cs "$project/Assets/_Afterfall/Scripts/Editor/"
    cp -R tools/mac-editor "$project/tools/"
fi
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
    if [[ $baseline == 1 ]]; then
        echo "$label baseline: $(grep -c 'may have been prematurely finalized' "$log" || true) Mono thread notices"
    else
        tools/mac-editor/check-log.sh "$log"
    fi
    if grep -Eq 'JobTempAlloc|TLS Allocator .*unfreed' "$log"; then
        echo "Temporary allocator diagnostic in $log" >&2
        return 1
    fi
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
check_transitions() {
    local phase
    for phase in ExitingEditMode EnteredPlayMode ExitingPlayMode EnteredEditMode; do
        if ! grep -Fq "[ExitControl] $phase" "$1"; then
            echo "Missing $phase. Inspect $1." >&2
            return 1
        fi
    done
}
log="$output/reload.log"
"$editor" -batchmode -projectPath "$project" -logFile "$log" -disableManagedDebugger \
    -job-worker-count 0 -executeMethod ExitControl.Run
check_transitions "$log"
report_exit reload

if [[ ${1:-} == --interactive ]]; then
    cp tools/open-mac-editor.command "$project/tools/"
    log="$output/interactive.log"
    AFTERFALL_EDITOR_LOG="$log" "$project/tools/open-mac-editor.command" -executeMethod ExitControl.Run
    check_transitions "$log"
fi
