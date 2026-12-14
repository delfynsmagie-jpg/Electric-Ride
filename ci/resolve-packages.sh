#!/usr/bin/env bash
# Resolves Unity package versions for the installed editor (first run only).
set -euo pipefail
mkdir -p Logs
if [ -f Packages/manifest.json ] && grep -q '"com.unity.render-pipelines.universal"' Packages/manifest.json \
   && grep -q '"com.unity.inputsystem"' Packages/manifest.json; then
  echo "Packages already resolved:"
  cat Packages/manifest.json
  exit 0
fi
TMP="${RUNNER_TEMP:-/tmp}/er-resolver"
rm -rf "$TMP"
mkdir -p "$TMP/Assets/Editor"
cp ci/PackageResolver.cs "$TMP/Assets/Editor/"
set +e
"$UNITY_EDITOR_PATH" -batchmode -nographics -projectPath "$TMP" \
  -executeMethod PackageResolver.Run -logFile Logs/resolver.log
CODE=$?
set -e
grep -E "\[Resolver\]|error|Error" Logs/resolver.log | head -60 || true
if [ $CODE -ne 0 ]; then
  echo "::error::Package resolution failed (exit $CODE)"
  tail -80 Logs/resolver.log
  exit $CODE
fi
mkdir -p Packages
cp "$TMP/Packages/manifest.json" Packages/manifest.json
if [ -f "$TMP/Packages/packages-lock.json" ]; then cp "$TMP/Packages/packages-lock.json" Packages/; fi
echo "Resolved manifest:"
cat Packages/manifest.json
echo "PACKAGES_RESOLVED=1" >> "$GITHUB_ENV"
