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
    apk=${1:-IslandCoop-Framework-Fix-test3.apk}
else
    apk=${1:-IslandCoop-Offline-Installer-test3.apk}
fi
python3 "$src/package.py" "$apk"
dotnet tools/Builder.dll work/Packaged.dll
cp work/Packaged.dll "$fixture/MelonLoader.Installer.App.dll"
cp work/{Newtonsoft.Json,AssetRipper.Primitives,AssetsTools.NET,Microsoft.Maui,BouncyCastle.Crypto}.dll "$fixture/"
cp work/Packaged.Core.dll "$fixture/MelonLoader.Installer.Core.dll"
test_compile -target:library -define:ANDROID_MODEL -out:"$fixture/Mono.Android.dll" "$src/Fixture.cs" "$src/InstallFixture.cs"
test_compile -target:library -define:ANDROIDX_MODEL -r:"$fixture/Mono.Android.dll" -out:"$fixture/Xamarin.AndroidX.Core.dll" "$src/Fixture.cs"
test_compile -target:library -define:CONTROLS -r:work/Microsoft.Maui.dll -out:"$fixture/Microsoft.Maui.Controls.dll" "$src/Fixture.cs"
test_compile -target:library -define:ESSENTIALS -r:"$fixture/Mono.Android.dll" -out:"$fixture/Microsoft.Maui.Essentials.dll" "$src/Fixture.cs"
test_compile -out:"$fixture/Test.dll" -r:work/Microsoft.Maui.dll -r:work/MelonLoader.Installer.Core.dll -r:"$fixture/Mono.Android.dll" -r:"$fixture/Microsoft.Maui.Controls.dll" -r:"$fixture/Microsoft.Maui.Essentials.dll" -r:"$fixture/AssetRipper.Primitives.dll" "$src/TestRuntime.cs" "$src/InstallTests.cs"
cp tools/Builder.runtimeconfig.json "$fixture/Test.runtimeconfig.json"
args=("$apk" "$fixture/MelonLoader.Installer.App.dll")
if [ "${CSTI_TEST_PIPELINE:-0}" = 1 ] && [ -n "${CSTI_TEST_APK:-}" ]; then
    echo "Unset CSTI_TEST_APK before running the synthetic pipeline" >&2
    exit 2
fi
if [ -n "${CSTI_TEST_APK:-}" ]; then args+=("$CSTI_TEST_APK"); fi
dotnet "$fixture/Test.dll" "${args[@]}"
if [ -n "${CSTI_SECOND_RUNTIME:-}" ]; then
    export OFFLINE_TEST_ROOT="$fixture/second"
    mkdir "$OFFLINE_TEST_ROOT"
    "$CSTI_SECOND_RUNTIME" "$fixture/Test.dll" "${args[@]}"
fi
bash "$src/Startup/test.sh" "$fixture"

# Exercise the real pipeline and validate disposable APKs without installing.
test_compile -out:"$fixture/CoreTests.dll" -r:"$fixture/MelonLoader.Installer.Core.dll" -r:"$fixture/AssetRipper.Primitives.dll" "$src/CoreTests.cs"
cp tools/Builder.runtimeconfig.json "$fixture/CoreTests.runtimeconfig.json"
tools=${PHONE_TOOLS:-}
if command -v apksigner >/dev/null; then
    verifier=(apksigner)
else
    verifier=("$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java" -Xmx160m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -cp "$tools/unpacked/usr/share/java/apksigner.jar:$tools/unpacked/usr/share/java/apksig.jar" com.android.apksigner.ApkSignerTool)
fi
check_fixture_packages() {
    local cli=$1 dir="$fixture/$2" item report cert split="" single="" mixed="" count=0
    mkdir "$dir"
    "$cli" "$fixture/CoreTests.dll" "$dir" "$fixture/$3/lemon_data" "$fixture/MelonLoader.Installer.App.dll"
    for item in "$dir"/{single,multi,mixed}/output/*.apk; do
        count=$((count + 1))
        zipalign -c -p 4 "$item"
        report=$("${verifier[@]}" verify --min-sdk-version 29 --verbose --print-certs "$item")
        grep -Fq "Verified using v2 scheme (APK Signature Scheme v2): true" <<<"$report"
        grep -Fq "key size (bits): 2048" <<<"$report"
        cert=$(sed -n 's/^Signer #1 certificate SHA-256 digest: //p' <<<"$report")
        [[ "$cert" =~ ^[a-fA-F0-9]{64}$ ]]
        if [[ "$item" == "$dir/single/"* ]]; then single=$cert
        elif [[ "$item" == "$dir/mixed/"* ]]; then
            if [ -z "$mixed" ]; then mixed=$cert; else [ "$mixed" = "$cert" ]; fi
        elif [ -z "$split" ]; then split=$cert
        else [ "$split" = "$cert" ]; fi
        aapt dump xmltree "$item" AndroidManifest.xml > "$dir/manifest"
        if grep -Eq 'android[.]permission[.]RECORD_AUDIO|android:debuggable' "$dir/manifest"; then exit 1; fi
        if [[ "$item" != */split_arm64_notes.apk ]]; then
            grep -Fq 'android:extractNativeLibs(0x010104ea)=(type 0x12)0xffffffff' "$dir/manifest"
        fi
    done
    [ "$count" = 6 ] && [ -n "$single" ] && [ -n "$split" ] && [ -n "$mixed" ] &&
        [ "$split" != "$single" ] && [ "$mixed" != "$single" ] && [ "$mixed" != "$split" ] || exit 1
    echo "FIXTURE_APKS_PASS $2 count=6 signatures=6 installed=0"
    if [ "${CSTI_TEST_PIPELINE:-0}" = 1 ]; then
        local key="" app="$fixture/$3/patch_temp/com.winterspringgames.survivaljourney/output"
        for item in "$app"/{base,split_config.arm64_v8a}.apk; do
            zipalign -c -p 4 "$item"
            report=$("${verifier[@]}" verify --min-sdk-version 29 --verbose --print-certs "$item")
            grep -Fq "Verified using v2 scheme (APK Signature Scheme v2): true" <<<"$report"
            cert=$(sed -n 's/^Signer #1 certificate SHA-256 digest: //p' <<<"$report")
            [[ "$cert" =~ ^[a-fA-F0-9]{64}$ ]]
            if [ -z "$key" ]; then key=$cert; else [ "$key" = "$cert" ]; fi
        done
        echo "PIPELINE_SIGNATURES_PASS $2 count=2 installed=0"
    fi
}
check_fixture_packages dotnet sdk-signing files
if [ -n "${CSTI_SECOND_RUNTIME:-}" ]; then check_fixture_packages "$CSTI_SECOND_RUNTIME" loader-signing second; fi
