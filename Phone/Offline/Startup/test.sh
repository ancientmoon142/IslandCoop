#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Compare upstream startup behavior with files extracted by the real reader
# during test.sh. The HTTP handler and the MelonLoader environment are doubles.
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
runtime=${DOTNET_ROOT:?Set DOTNET_ROOT}
csc=("$runtime"/sdk/8.*/Roslyn/bincore/csc.dll)
refs=("$runtime"/packs/Microsoft.NETCore.App.Ref/8.*/ref/net8.0/*.dll)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
startup_compile() {
    dotnet "${csc[0]}" -nologo -deterministic -optimize+ -nostdlib -warnaserror+ -nowarn:1701 "${refs[@]/#/-r:}" "$@"
}
echo '1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6  downloads/official-melon.zip' | sha256sum -c -
unzip -p downloads/official-melon.zip MelonLoader/net8/AssetRipper.VersionUtilities.dll > "$tmp/AssetRipper.VersionUtilities.dll"
pkg=MelonLoader/Dependencies/Il2CppAssemblyGenerator
unzip -p downloads/official-melon.zip "$pkg/Il2CppAssemblyGenerator.dll" > "$tmp/Il2CppAssemblyGenerator.dll"
startup_compile -target:library -out:"$tmp/MelonLoader.dll" -r:"$tmp/AssetRipper.VersionUtilities.dll" "$src/Fixture.cs"
startup_compile -out:"$tmp/Probe.dll" -r:"$tmp/MelonLoader.dll" "$src/Probe.cs"
cp tools/Builder.runtimeconfig.json "$tmp/Probe.runtimeconfig.json"
run_probes() {
    local cli=$1 name=$2 dir="$3/lemon_data/$pkg"
    local archive="$dir/UnityDependencies_2019.4.38.zip"
    cmp "$dir/Il2CppAssemblyGenerator.dll" work/Island.Generator.dll
    echo "b33c40a830cc29c0816176ec509c1ad7ec08241ad7a65b1679984954b079342a  $archive" | sha256sum -c -
    mkdir "$tmp/$name-original" "$tmp/$name-local"
    "$cli" "$tmp/Probe.dll" "$tmp/Il2CppAssemblyGenerator.dll" "$archive" "$tmp/$name-original"
    "$cli" "$tmp/Probe.dll" "$dir/Il2CppAssemblyGenerator.dll" "$archive" "$tmp/$name-local"
}
run_probes dotnet sdk "$1/files"
if [ -n "${CSTI_SECOND_RUNTIME:-}" ]; then run_probes "$CSTI_SECOND_RUNTIME" loader "$1/second"; fi
