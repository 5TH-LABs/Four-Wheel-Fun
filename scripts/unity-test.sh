#!/usr/bin/env bash
# Headless test runner.  Usage: ./scripts/unity-test.sh [EditMode|PlayMode|all]
# Refuses to run while the editor has the project open (use the MCP run_tests tool then).
set -uo pipefail
cd "$(git rev-parse --show-toplevel)"
MODE="${1:-all}"
VER="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)"

UNITY="${UNITY_PATH:-}"
[ -z "$UNITY" ] && for c in "$HOME/Unity/Hub/Editor/$VER/Editor/Unity" \
  "/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity" \
  "/opt/unity/Editor/Unity"; do [ -x "$c" ] && UNITY="$c" && break; done
[ -x "${UNITY:-/nonexistent}" ] || { echo "Unity $VER not found. Set UNITY_PATH."; exit 2; }

if [ -f Temp/UnityLockfile ] && pgrep -f "Unity.*-projectpath|Unity.*$(basename "$PWD")" >/dev/null 2>&1; then
  echo "The Unity editor has this project open. Use the MCP 'run_tests' tool, or close the editor."; exit 3
fi

mkdir -p TestResults
run() {
  local plat="$1"
  "$UNITY" -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform "$plat" \
    -testResults "$PWD/TestResults/$plat.xml" -logFile "TestResults/$plat.log"
  local rc=$?
  echo "== $plat exit=$rc  (log: TestResults/$plat.log)"
  python3 - "$PWD/TestResults/$plat.xml" <<'PY' 2>/dev/null || true
import sys, xml.etree.ElementTree as E
r = E.parse(sys.argv[1]).getroot()
print({k: r.get(k) for k in ("total", "passed", "failed", "skipped")})
PY
  return $rc
}
rc=0
[ "$MODE" = "all" ] || [ "$MODE" = "EditMode" ] && { run EditMode || rc=1; }
[ "$MODE" = "all" ] || [ "$MODE" = "PlayMode" ] && { run PlayMode || rc=1; }
exit $rc
