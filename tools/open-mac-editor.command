#!/usr/bin/env bash
# Interactive editing without a C# debugger listener. Use Hub to attach a debugger.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(awk '/^m_EditorVersion: / {print $2; exit}' ProjectSettings/ProjectVersion.txt)
editor="${UNITY:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
if [[ ! -x "$editor" ]]; then
    echo "Set UNITY to the Unity $version Editor executable." >&2
    exit 1
fi
tools/mac-editor/prepare.sh "${editor%/MacOS/Unity}"
mkdir -p Logs
log="${AFTERFALL_EDITOR_LOG:-$(mktemp "$PWD/Logs/interactive-editor.XXXXXX")}"
echo "Opening AFTERFALL without the managed debugger. Editor log: $log"
"$editor" -projectPath "$PWD" -disableManagedDebugger -logFile "$log" "$@"
tools/mac-editor/check-log.sh "$log" --interactive
