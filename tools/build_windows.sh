#!/usr/bin/env bash
set -e
source "$(dirname "$0")/unity_env.sh"
"$UNITY" -batchmode -quit -nographics -projectPath "$ROOT" \
  -executeMethod LaoWu.EditorTools.BuildScript.BuildWindows \
  -logFile "$ROOT/temp/logs/build_win.log"
grep -E "error CS|Build Finished|Windows build OK" "$ROOT/temp/logs/build_win.log" | head -5
