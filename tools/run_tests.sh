#!/usr/bin/env bash
set -e
source "$(dirname "$0")/unity_env.sh"
cd "$ROOT/LaoWuCore.Tests"
dotnet run --project LaoWuCore.Tests.csproj -c Release
