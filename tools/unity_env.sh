#!/usr/bin/env bash
# Shared environment for local tools: keep temp/caches on D drive.
ROOT="D:/UnityProjectLaoWu"
UNITY="/d/Unity/2022.3.62f2c1/Editor/Unity.exe"
export TEMP="D:\\UnityProjectLaoWu\\temp\\unity_tmp"
export TMP="D:\\UnityProjectLaoWu\\temp\\unity_tmp"
export DOTNET_CLI_HOME="D:\\UnityProjectLaoWu\\temp\\dotnet_home"
export NUGET_PACKAGES="D:\\UnityProjectLaoWu\\temp\\nuget_packages"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export GRADLE_USER_HOME="D:\\UnityProjectLaoWu\\temp\\gradle_home"
export ANDROID_USER_HOME="D:\\UnityProjectLaoWu\\temp\\android_home"
mkdir -p "$ROOT/temp/logs" "$ROOT/temp/unity_tmp" "$ROOT/temp/dotnet_home" "$ROOT/temp/nuget_packages" "$ROOT/temp/gradle_home" "$ROOT/temp/android_home"
