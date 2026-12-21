#!/usr/bin/env bash
# Keep the Mac player's frame timer responsive when its window is obscured.
# This argument lasts only for this process. No change to system preferences.
set -eu
cd "$(dirname "$0")"
exec ./AFTERFALL.app/Contents/MacOS/AFTERFALL -NSAppSleepDisabled YES "$@"
