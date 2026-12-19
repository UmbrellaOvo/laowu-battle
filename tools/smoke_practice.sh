#!/usr/bin/env bash
set -e
source "$(dirname "$0")/unity_env.sh"
mkdir -p "$ROOT/temp/smoke"
rm -f "$ROOT/temp/smoke/smoke.txt"
timeout 40 "$ROOT/Builds/Windows/LaoWu.exe" \
  -smoketest "D:\\UnityProjectLaoWu\\temp\\smoke\\smoke.txt" -ai 30 \
  -screen-width 1280 -screen-height 720 -screen-fullscreen 0 \
  -logFile "D:\\UnityProjectLaoWu\\temp\\logs\\player_smoke.log" >/dev/null 2>&1
cat "$ROOT/temp/smoke/smoke.txt"
