#!/usr/bin/env bash
# Runs the headless EditMode suite in parallel parts (Release build, one process per part) and reports one total.
# Usage: tools/test.sh [filter]
#   filter   run only test classes whose name contains one of these words: tools/test.sh "Coast|Threat"
#   AFTERFALL_TEST_PARTS=4   how many parts run at once (lower it on a busy machine)
# Every test runs exactly once whatever the split; the exit code is non-zero if any part fails.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=1
if [ -z "${DOTNET_ROOT:-}" ] && [ -d /opt/homebrew/opt/dotnet/libexec ]; then export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec; fi
project=tools/dotnet/AfterfallSim.Tests/AfterfallSim.Tests.csproj
parts="${AFTERFALL_TEST_PARTS:-4}"
want="${1:-.}"
out="$(mktemp -d "${TMPDIR:-/tmp}/afterfall-tests.XXXXXX")"

if ! dotnet build "$project" -c Release --nologo -v q -clp:ErrorsOnly > "$out/build.log" 2>&1; then
  grep -E "error" "$out/build.log" | sort -u | head -40
  echo "tests: BUILD FAILED"
  exit 1
fi

classes="$(grep -hoE "class [A-Za-z0-9_]+Tests\b" Assets/Tests/EditMode/*.cs | awk '{print $2}' | sort -u | grep -E "$want")"
[ -n "$classes" ] || { echo "tests: nothing matches '$want'"; exit 1; }

# Heaviest first, dealt to the part with the least work so far. The weights file holds rough seconds per class, and
# for the slowest tests also "seconds Class.Method": those run apart from the rest of their class.
weights="tools/dotnet/test-weights.txt"
touch "$out/items"
for c in $classes; do
  rest="FullyQualifiedName~.$c."
  while read -r w m; do
    [ -n "$m" ] || continue
    echo "$w (FullyQualifiedName~.$m)" >> "$out/items"
    rest="$rest&FullyQualifiedName!~.$m"
  done < <(awk -v c="$c." 'index($2, c) == 1' "$weights" 2>/dev/null)
  w="$(awk -v c="$c" '$2==c{print $1}' "$weights" 2>/dev/null)"
  echo "${w:-2} ($rest)" >> "$out/items"
done
for i in $(seq 1 "$parts"); do : > "$out/part$i"; load[$i]=0; done
while read -r w item; do
  best=1
  for ((i = 2; i <= parts; i++)); do [ "${load[$i]}" -lt "${load[$best]}" ] && best=$i; done
  echo "$item" >> "$out/part$best"
  load[$best]=$((load[best] + w))
done < <(sort -rn "$out/items")

pids=()
for i in $(seq 1 "$parts"); do
  [ -s "$out/part$i" ] || continue
  filter="$(paste -sd'|' - < "$out/part$i")"
  dotnet test "$project" -c Release --no-build --nologo --filter "$filter" --logger "trx;LogFileName=$out/part$i.trx" > "$out/part$i.log" 2>&1 &
  pids+=($!)
done
code=0
for p in "${pids[@]}"; do wait "$p" || code=1; done
python3 - "$out" <<'PY'
import glob, re, sys, collections
import xml.etree.ElementTree as ET
total = passed = 0
bad, spent = [], collections.Counter()
for f in sorted(glob.glob(sys.argv[1] + "/part*.trx")):
    for r in ET.parse(f).getroot().iter():
        if not r.tag.endswith("}UnitTestResult"): continue
        total += 1
        h, m, s = (r.get("duration") or "0:0:0").split(":")
        spent[r.get("testName").split("(")[0]] += int(h) * 3600 + int(m) * 60 + float(s)
        if r.get("outcome") == "Passed": passed += 1
        elif r.get("outcome") != "NotExecuted":
            msg = next((e.text for e in r.iter() if e.tag.endswith("}Message")), "") or ""
            bad.append(r.get("testName") + "\n    " + msg.strip()[:900].replace("\n", "\n    "))
for b in bad: print("FAIL", b)
print("slowest:", ", ".join(f"{k} {v:.0f}s" for k, v in spent.most_common(6)))
print(f"tests: {passed} of {total} passed, {len(bad)} failed")
PY
for f in "$out"/part*.log; do
  grep -qE "Passed!|Failed!" "$f" || { echo "tests: ${f##*/} did not finish:"; tail -5 "$f"; code=1; }
done
[ $code -eq 0 ] && rm -rf "$out" || echo "tests: logs in $out"
exit $code
