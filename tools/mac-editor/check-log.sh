#!/usr/bin/env bash
# Inspect the complete log only after the Editor process has exited.
set -eu
log=${1:?Pass the Editor log}
[[ -s "$log" ]] || { echo "Missing Editor log: $log" >&2; exit 1; }
notices=$(grep -cF 'may have been prematurely finalized' "$log" || true)
echo "$log: $notices Mono thread finalization notices"
[[ "$notices" == 0 ]] || exit 1
if grep -Fq 'debugger-agent: Unable to listen on' "$log"; then
    echo "Mono debugger listener failed in $log" >&2
    exit 1
fi
grep -Fq 'Cleanup mono' "$log" || { echo "Missing Mono cleanup in $log" >&2; exit 1; }
if [[ ${2:-} == --interactive ]]; then
    grep -Eq '^Batch mode:[[:space:]]+NO' "$log" || { echo "Expected graphical Editor in $log" >&2; exit 1; }
else
    grep -Fq 'PlayerConnection::Cleanup' "$log" || { echo "Missing connection cleanup in $log" >&2; exit 1; }
fi
if [[ "$(uname -sm)" == 'Darwin arm64' ]]; then
    grep -Fq '[Afterfall] Mac Editor thread callbacks registered.' "$log" ||
        { echo "Mac Editor plug-in did not register. Inspect $log" >&2; exit 1; }
fi
