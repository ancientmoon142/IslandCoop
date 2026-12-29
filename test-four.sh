#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_PROCESSOR_COUNT=1 DOTNET_gcServer=0
runtime=${COOP_DOTNET:-dotnet}
dll=Test/bin/Release/net8.0/IslandCoop.Tests.dll
[ -f "$dll" ]
d=$(mktemp -d)
extra=""
cleanup(){
    rm -rf -- "$d"
    if [ -n "$extra" ]; then rm -rf -- "$extra"; fi
}
trap cleanup EXIT
unset COOP_TEST_SAVES
if [ "${COOP_EXTERNAL:-0}" = 1 ]; then
    extra=$(mktemp -d /sdcard/Download/.coop-storage.XXXXXXXX)
    export COOP_TEST_SAVES="$extra"
fi
pids=()
for i in 0 1 2 3; do
    timeout 150 "$runtime" "$dll" four "$d" "$i" > "$d/$i.log" 2>&1 &
    pids+=("$!")
done
rc=0
for pid in "${pids[@]}"; do wait "$pid" || rc=1; done
cat "$d"/*.log
[ "$rc" -eq 0 ] && [ "$(grep -h -c '^PLAYER_OK ' "$d"/*.log|grep -c '^1$')" -eq 4 ] || exit 1
if [ -n "$extra" ]; then
    test "$(find "$extra" -name 'camp-1.json' -type f |wc -l)" -eq 1
    test "$(find "$extra" -name 'runtime.txt' -type f |wc -l)" -eq 4
    test "$(find "$extra" -name 'last-transfer.json' -type f |wc -l)" -eq 2
    test -z "$(find "$extra" \( -name '*.new' -o -name 'order-*.json' \) -print -quit)"
    echo "EXTERNAL_STORAGE_PASS"
fi
echo PROCESS_TEAM_PASS
