#!/usr/bin/env bash
# Finalize our local IL2CPP build before packaging. The entry point is part of
# the application and calls PlayerMain directly, with the original arguments.
set -euo pipefail
app="${AFTERFALL_MAC_APP:?Pass the freshly built macOS bundle via AFTERFALL_MAC_APP}"
binary="$app/Contents/MacOS/AFTERFALL"
framework="$app/Contents/Frameworks/UnityPlayer.dylib"
test -x "$binary" && test -f "$framework" || { echo "Incomplete Mac player at $app" >&2; exit 1; }

stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
targets=()
for arch in $(xcrun lipo -archs "$binary"); do
    targets+=(-arch "$arch")
done
minimum=$(/usr/libexec/PlistBuddy -c 'Print :LSMinimumSystemVersion' "$app/Contents/Info.plist")
xcrun clang++ "${targets[@]}" -mmacosx-version-min="$minimum" -O2 -Wall -Wextra -Werror \
    -fobjc-arc "$(dirname "$0")/MacPlayer.mm" -framework Foundation "$framework" -o "$stage/AFTERFALL"

# This build is ad hoc. Preserve Unity's entitlements and finish the embedded
# plugin before signing the outer bundle. Distribution signing comes later.
codesign --display --entitlements - "$app" > "$stage/entitlements.plist"
options=()
if [[ -s "$stage/entitlements.plist" ]]; then
    options=(--entitlements "$stage/entitlements.plist")
fi
plugin="$app/Contents/PlugIns/EffekseerUnity.dylib"
if [[ -f "$plugin" ]]; then
    codesign --force --sign - --timestamp=none --preserve-metadata=identifier,flags "$plugin"
fi
# Keep navigation and rendering from competing for every available core.
# Preserve project overrides. A command-line worker count still takes priority.
boot="$app/Contents/Resources/Data/boot.config"
if ! grep -q '^job-worker-count=' "$boot"; then
    awk '1; END { print "job-worker-count=3" }' "$boot" > "$stage/boot.config"
    mv -f "$stage/boot.config" "$boot"
fi
# Replace this build's entry file without writing through any build cache links.
mv -f "$stage/AFTERFALL" "$binary"
codesign --force --sign - --timestamp=none ${options[@]+"${options[@]}"} "$app"
codesign --verify --deep --strict "$app"
