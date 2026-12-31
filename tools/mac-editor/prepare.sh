#!/usr/bin/env bash
# Build the pinned Editor's native plug-in locally. Unity imports it on the next refresh.
set -euo pipefail
cd "$(dirname "$0")/../.."
[[ "$(uname -sm)" == "Darwin arm64" ]] || exit 0
version=$(awk '/^m_EditorVersion: / {print $2; exit}' ProjectSettings/ProjectVersion.txt)
[[ "$version" = "6000.3.28f1" ]] || exit 0
contents="${1:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents}"
src=tools/mac-editor/MonoThreadExit
plugin=Assets/_Afterfall/Scripts/Editor/AfterfallMonoExit.dylib
if [[ "$plugin" -nt "$src.cpp" && "$plugin" -nt "$0" && "$plugin.meta" -nt "$src.meta" ]] &&
   cmp -s "$src.meta" "$plugin.meta" && codesign --verify --strict "$plugin"; then
    exit 0
fi
mkdir -p Library
stage=$(mktemp -d Library/mono-exit.XXXXXX)
trap 'rm -rf "$stage"' EXIT
xcrun clang++ -std=c++17 -arch arm64 -O2 -Wall -Wextra -Werror -fvisibility=hidden \
    -isystem "$contents/PluginAPI" -dynamiclib "$src.cpp" -install_name @rpath/AfterfallMonoExit.dylib \
    -o "$stage/AfterfallMonoExit.dylib"
codesign --verify --strict "$stage/AfterfallMonoExit.dylib"
cp "$src.meta" "$stage/plugin.meta"
mv "$stage/plugin.meta" "$plugin.meta"
mv "$stage/AfterfallMonoExit.dylib" "$plugin"
