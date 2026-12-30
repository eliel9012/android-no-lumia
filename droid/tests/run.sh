#!/bin/sh
# Builds and runs the tests on the Mac. usage: run.sh [file.apk]   (BUILD=dir for the output; DOTNET=path)
set -e
cd "$(dirname "$0")"
DOTNET=${DOTNET:-dotnet}
BUILD=${BUILD:-"$PWD/bin"}
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
"$DOTNET" build Tests.csproj -v q --artifacts-path "$BUILD" ${COUNT:+-p:Count=1} >"${TMPDIR:-/tmp}/droid-build.log" || { grep -E 'error' "${TMPDIR:-/tmp}/droid-build.log" | sed 's|.*/src/Droid/||;s|\[.*||' | sort -u | head -40; exit 1; }
"$DOTNET" "$BUILD/bin/Tests/debug/Tests.dll" "$@"
