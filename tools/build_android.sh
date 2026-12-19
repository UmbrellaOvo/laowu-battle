#!/usr/bin/env bash
set -e
source "$(dirname "$0")/unity_env.sh"
"$UNITY" -batchmode -quit -nographics -projectPath "$ROOT" \
  -executeMethod LaoWu.EditorTools.BuildScript.BuildAndroid \
  -logFile "$ROOT/temp/logs/build_android.log"
grep -E "error CS|Build Finished|Android build OK|Error building" "$ROOT/temp/logs/build_android.log" | head -8
ls -la "$ROOT/Builds/Android" 2>/dev/null || true
