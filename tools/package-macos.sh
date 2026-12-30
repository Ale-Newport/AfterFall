#!/usr/bin/env bash
# Packages the macOS player (Builds/macOS/AFTERFALL.app) as a zip with a SHA-256 checksum.
# Package only the signed, universal IL2CPP player. See docs/TESTING.md.
# Usage: tools/package-macos.sh <version-tag> [--upload]
#   --upload attaches both files to the existing GitHub Release for <version-tag> (needs gh).
set -euo pipefail
cd "$(dirname "$0")/.." || exit 1

tag="${1:?usage: tools/package-macos.sh vX.Y.Z [--upload]}"
app="${AFTERFALL_BUILD_DIRECTORY:-Builds/macOS}/AFTERFALL.app"
[ -d "$app" ] || { echo "missing $app: run tools/run-unity-checks.sh build first" >&2; exit 1; }
assembly="$app/Contents/Frameworks/GameAssembly.dylib"
if [[ ! -f "$assembly" || -d "$app/Contents/MonoBleedingEdge" ]]; then
  echo "Expected a native IL2CPP player at $app. Rebuild with tools/run-unity-checks.sh build." >&2
  exit 1
fi
for binary in "$app/Contents/MacOS/AFTERFALL" "$app/Contents/Frameworks/UnityPlayer.dylib" "$assembly"; do
  archs=$(xcrun lipo -archs "$binary")
  if [[ " $archs " != *" arm64 "* || " $archs " != *" x86_64 "* ]]; then
    echo "Expected arm64 and x86_64 in $binary, found $archs" >&2
    exit 1
  fi
done
codesign --verify --deep --strict "$app"

zip="Builds/AFTERFALL-${tag}-macOS-universal.zip"
rm -f "$zip" "$zip.sha256"
# ditto keeps the bundle's symlinks, permissions and code signature intact.
ditto -c -k --sequesterRsrc --keepParent "$app" "$zip"
(cd Builds && shasum -a 256 "$(basename "$zip")" > "$(basename "$zip").sha256")
ls -lh "$zip"
cat "$zip.sha256"

if [ "${2:-}" = "--upload" ]; then
  gh release upload "$tag" "$zip" "$zip.sha256" --clobber
fi
