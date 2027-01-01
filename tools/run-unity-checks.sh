#!/usr/bin/env bash
# Runs the in-Unity checks: EditMode tests, PlayMode tests, a macOS build and the scripted tour.
# Building needs Unity 6000.3.28f1 with macOS IL2CPP support and the Xcode command line tools.
# Usage: tools/run-unity-checks.sh [editmode|playmode|build|tour|scene <names> ...]   (default: the first four)
#   scene combat,streets               only those tour scenes, on the coast (AFTERFALL_TOUR_WORLD=valley|region|basin for another world)
#   AFTERFALL_BUILD_DIRECTORY=<dir>    where the app is built and toured (default Builds/macOS)
#   AFTERFALL_TOUR_BACKGROUND=1       launch the tour without bringing it to the front
#   AFTERFALL_TOUR_QUIET_MINUTES=20    how long the tour's report may stand still before the app is taken for frozen and closed
# A failed build ends the run: the app from an earlier build is never toured in its place.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1

UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity}"
# Keep unattended Editor checks at the same worker count across runs.
editor_args=(-batchmode)
if [[ "$(uname -s)" == Darwin ]]; then
  editor_args+=(-job-worker-count "${AFTERFALL_EDITOR_WORKERS:-0}" -disableManagedDebugger)
fi
OUT="Logs/unity-checks"
APP="${AFTERFALL_BUILD_DIRECTORY:-Builds/macOS}/AFTERFALL.app"
mkdir -p "$OUT"
steps=("$@")
[ ${#steps[@]} -eq 0 ] && steps=(editmode playmode build tour)
status=0

# Refresh before launch so a previously imported binary cannot be preloaded
# for the entire test run after a source update.
prepare_editor() {
  if [[ "$(uname -s)" == Darwin ]]; then
    tools/mac-editor/prepare.sh "${UNITY%/MacOS/Unity}"
  fi
}

run_tests() {
  local platform="$1" name="$2"
  # A run that does not compile writes no results: never report the previous run's file instead.
  rm -f "$OUT/$name.xml" "$OUT/$name.log"
  prepare_editor || return 1
  "$UNITY" "${editor_args[@]}" -projectPath . -runTests -testPlatform "$platform" \
    -testResults "$PWD/$OUT/$name.xml" -logFile "$OUT/$name.log"
  local code=$?
  if [[ "$(uname -s)" == Darwin ]]; then
    tools/mac-editor/check-log.sh "$OUT/$name.log" || code=1
  fi
  if [ -f "$OUT/$name.xml" ]; then
    python3 - "$OUT/$name.xml" <<'EOF' || return 1
import sys, xml.etree.ElementTree as ET
run = ET.parse(sys.argv[1]).getroot()
print(f"{sys.argv[1]}: {run.get('passed')} passed, {run.get('failed')} failed, {run.get('skipped')} skipped of {run.get('total')}")
for case in run.iter('test-case'):
    if case.get('result') == 'Failed':
        msg = case.find('./failure/message')
        print(f"  FAILED {case.get('fullname')}: {(msg.text or '').strip()[:300] if msg is not None else ''}")
if run.get('result') != 'Passed' or not int(run.get('passed', 0)):
    sys.exit(1)
EOF
  else
    echo "$name: no results file (exit $code); see $OUT/$name.log"
    return 1
  fi
  return $code
}

# Plays the built app through a tour and prints its report: run_tour <name> [player arguments...]
run_tour() {
  local name="$1"
  shift
  local dir="$PWD/$OUT/$name" quiet="${AFTERFALL_TOUR_QUIET_MINUTES:-20}"
  local report="$dir/tour-report.txt" started=$SECONDS waiter fails errors notices
  local log="$PWD/$OUT/$name-player.log"
  if [ ! -d "$APP" ]; then
    echo "$name: no app at $APP, run the build step first"
    return 1
  fi
  rm -rf "$dir"
  rm -f "$log"
  # The tour's checks are timed by the clock: keep the display (and so the frame rate) awake while it runs.
  local launch=(-W -n)
  if [[ "${AFTERFALL_TOUR_BACKGROUND:-0}" == 1 ]]; then launch+=(-g -j); fi
  caffeinate -diu open "${launch[@]}" "$APP" --args -afterfall-tour "$dir" "$@" \
    -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$log" &
  waiter=$!
  while kill -0 "$waiter" 2>/dev/null; do
    sleep 2
    # The tour gives up a scene that hangs by itself; an app that froze altogether has to be closed from here.
    if [ -f "$report" ]; then
      [ -n "$(find "$report" -mmin "+$quiet")" ] || continue
    else
      [ $((SECONDS - started)) -gt $((quiet * 60)) ] || continue
    fi
    echo "$name: nothing reported for $quiet minutes, closing the app"
    pkill -f -- "-afterfall-tour $dir "
    break
  done
  wait "$waiter" || return 1
  # Unity writes thread teardown diagnostics after the last line of the tour report.
  if [ ! -s "$log" ]; then
    echo "$name: no player log at $log"
    return 1
  fi
  notices=$(grep -c 'may have been prematurely finalized' "$log" || true)
  echo "$name: $notices Mono thread finalization notices"
  if [ "$notices" != 0 ]; then return 1; fi
  if [ ! -f "$report" ]; then
    echo "$name: no report, see $OUT/$name-player.log"
    return 1
  fi
  sed -n '1,/^Errors logged/p' "$report" | grep -v "^Captured"
  fails=$(grep -c "^FAIL" "$report")
  errors=$(sed -n 's/^Errors logged: //p' "$report" | tail -1)
  if [ -z "$errors" ]; then
    echo "$name: the app ended before the tour did, after the last line above; see $OUT/$name-player.log"
    return 1
  fi
  if [ "$fails" -gt 0 ] || [ "$errors" -gt 0 ]; then
    echo "$name: $fails failed check(s), $errors error(s) logged (details in $report)"
    return 1
  fi
}

while [ ${#steps[@]} -gt 0 ]; do
  step="${steps[0]}"
  steps=("${steps[@]:1}")
  case "$step" in
    editmode) run_tests EditMode editmode || status=1 ;;
    playmode) run_tests PlayMode playmode || status=1 ;;
    build)
      rm -f "$OUT/build.log"
      prepare_editor || exit 1
      "$UNITY" "${editor_args[@]}" -quit -projectPath . -executeMethod Afterfall.EditorTools.BuildCommands.BuildMacOS -logFile "$OUT/build.log" \
        || { echo "build: FAILED, see $OUT/build.log"; exit 1; }
      if [[ "$(uname -s)" == Darwin ]]; then
        tools/mac-editor/check-log.sh "$OUT/build.log" || exit 1
        if grep -F 'Shader warning in ' "$OUT/build.log"; then
          echo "build: shader warnings in $OUT/build.log" >&2
          exit 1
        fi
      fi
      echo "build: $APP" ;;
    tour) run_tour tour || status=1 ;;
    scene)
      names="${steps[0]:-}"
      if [ -z "$names" ]; then
        echo "scene: name one or more scenes, separated by commas"
        exit 2
      fi
      steps=("${steps[@]:1}")
      run_tour "scene-${names//,/-}" -afterfall-tour-scene "$names" -afterfall-tour-world "${AFTERFALL_TOUR_WORLD:-coast}" || status=1 ;;
    *) echo "unknown step: $step"; status=2 ;;
  esac
done
exit $status
