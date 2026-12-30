#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Optional on ARM64 Termux. Run our own code with the exact runtime from LemonLoader.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_PROCESSOR_COUNT=2 DOTNET_gcServer=0
: "${PREFIX:=/data/data/com.termux/files/usr}"
export PREFIX
archive=refs/melon_data.zip
echo "1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6  $archive" | sha256sum -c -
dll=Test/bin/Release/net8.0/IslandCoop.Tests.dll
cmp Build/IslandCoop.dll Test/bin/Release/net8.0/IslandCoop.dll
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
unzip -q "$archive" 'dotnet/*' native/libssl.so native/libcrypto.so -d "$temp"
cp "$PREFIX/lib/dotnet/dotnet" "$temp/dotnet/dotnet"
chmod 700 "$temp/dotnet/dotnet"
cat > "$temp/run" <<'RUN'
#!/data/data/com.termux/files/usr/bin/bash
set -eu
base=$(cd "$(dirname "$0")" && pwd)
export DOTNET_ROOT="$base/dotnet" DOTNET_MULTILEVEL_LOOKUP=0
export LD_LIBRARY_PATH="$base/native:$DOTNET_ROOT/shared/Microsoft.NETCore.App/8.0.6:$PREFIX/lib"
exec "$DOTNET_ROOT/dotnet" "$@"
RUN
chmod 700 "$temp/run"
"$temp/run" --info > "$temp/host"
grep -E '(Version:|RID:|Architecture:)' "$temp/host" |head -3
grep -q '8.0.6' "$temp/host"
grep -q 'linux-bionic-arm64' "$temp/host"
cmp Build/CSTIModLoader.dll loader/Test/bin/Release/net8.0/CSTIModLoader.dll
(cd loader && "$temp/run" Test/bin/Release/net8.0/Test.dll)
"$temp/run" "$dll"
COOP_DOTNET="$temp/run" bash test-four.sh
if [ "${COOP_FLOW:-0}" = 1 ]; then
    COOP_DOTNET="$temp/run" python3 tools/test_flow.py
fi
if [ "${COOP_DESKTOP:-0}" = 1 ]; then
    team=(--mixed)
    if [ -n "${COOP_DESKTOP_APK:-}" ]; then
        team=(--apk "$COOP_DESKTOP_APK")
    fi
    COOP_DOTNET="$temp/run" python3 Desktop/team.py "${team[@]}"
    if [ -n "${CSTI_TEST_APK:-}" ] && [ -n "${CSTI_PC_MANAGED:-}" ]; then
        COOP_DOTNET="$temp/run" python3 tools/check_content.py "$CSTI_TEST_APK" "$CSTI_PC_MANAGED"
    fi
fi
echo MOBILE_RUNTIME_PASS
