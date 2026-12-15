#!/usr/bin/env bash
# Runs the Unity editor in batch mode on this project and prints the useful log lines.
#   ci/unity.sh <log-name> [--graphics] <unity arguments...>
set -uo pipefail
NAME="$1"; shift
GRAPHICS=0
if [ "${1:-}" = "--graphics" ]; then GRAPHICS=1; shift; fi
mkdir -p Logs
LOG="Logs/$NAME.log"
ARGS=(-batchmode -projectPath "$GITHUB_WORKSPACE" -buildTarget "${UNITY_BUILD_TARGET:-Android}" -logFile "$LOG")
if [ $GRAPHICS -eq 1 ]; then
  xvfb-run -a -s "-screen 0 1920x1080x24" "$UNITY_EDITOR_PATH" "${ARGS[@]}" -force-glcore "$@"
else
  "$UNITY_EDITOR_PATH" "${ARGS[@]}" -nographics "$@"
fi
CODE=$?
echo "---- $NAME: Unity exit code $CODE ----"
grep -E "error CS[0-9]+|warning CS0618|Exception:|\[Bootstrap\]|\[Build\]|\[Test\]|\[City\]|\[Screenshots\]|Compilation failed|Scripts have compiler errors|Build completed|Error building" "$LOG" | head -250 || true
if [ $CODE -ne 0 ]; then
  echo "---- error details ----"
  grep -n -A 45 -E "What went wrong|FAILURE: Build failed|CommandInvokationFailure|BuildFailedException" "$LOG" | head -200 || true
  echo "---- last lines of $LOG ----"
  tail -40 "$LOG"
fi
exit $CODE
