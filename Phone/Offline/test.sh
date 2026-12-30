#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
runtime=${DOTNET_ROOT:?Set DOTNET_ROOT}
csc=("$runtime"/sdk/8.*/Roslyn/bincore/csc.dll)
shared=("$runtime"/shared/Microsoft.NETCore.App/8.*/)
# The Android AssetRipper build references System.Private.CoreLib directly.
refs=("${shared[0]}"*.dll)
fixture=$(mktemp -d)
trap 'rm -rf -- "$fixture"' EXIT
mkdir "$fixture/files"
export OFFLINE_TEST_ROOT="$fixture/files"
test_compile() {
    dotnet "${csc[0]}" -nologo -deterministic -optimize+ -nostdlib -warnaserror+ "${refs[@]/#/-r:}" "$@"
}
if [ "${CSTI_DIRECT:-1}" = 1 ]; then
    apk=${1:-IslandCoop-Framework-Fix-test2.apk}
else
    apk=${1:-IslandCoop-Offline-Installer-test2.apk}
fi
python3 "$src/package.py" "$apk"
dotnet tools/Builder.dll work/Packaged.dll
cp work/Packaged.dll "$fixture/MelonLoader.Installer.App.dll"
cp work/{Newtonsoft.Json,AssetRipper.Primitives,AssetsTools.NET,MelonLoader.Installer.Core,Microsoft.Maui}.dll "$fixture/"
test_compile -target:library -define:ANDROID_MODEL -out:"$fixture/Mono.Android.dll" "$src/Fixture.cs"
test_compile -target:library -define:CONTROLS -r:work/Microsoft.Maui.dll -out:"$fixture/Microsoft.Maui.Controls.dll" "$src/Fixture.cs"
test_compile -target:library -define:ESSENTIALS -out:"$fixture/Microsoft.Maui.Essentials.dll" "$src/Fixture.cs"
test_compile -out:"$fixture/Test.dll" -r:work/Microsoft.Maui.dll -r:work/MelonLoader.Installer.Core.dll -r:"$fixture/Mono.Android.dll" -r:"$fixture/Microsoft.Maui.Controls.dll" -r:"$fixture/Microsoft.Maui.Essentials.dll" -r:"$fixture/AssetRipper.Primitives.dll" "$src/TestRuntime.cs"
cp tools/Builder.runtimeconfig.json "$fixture/Test.runtimeconfig.json"
args=("$apk" "$fixture/MelonLoader.Installer.App.dll")
if [ -n "${CSTI_TEST_APK:-}" ]; then args+=("$CSTI_TEST_APK"); fi
dotnet "$fixture/Test.dll" "${args[@]}"
if [ -n "${CSTI_SECOND_RUNTIME:-}" ]; then
    export OFFLINE_TEST_ROOT="$fixture/second"
    mkdir "$OFFLINE_TEST_ROOT"
    "$CSTI_SECOND_RUNTIME" "$fixture/Test.dll" "${args[@]}"
fi
bash "$src/Startup/test.sh" "$fixture"
