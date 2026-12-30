#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Sign the installer only. No installed package or game APK is an input.
set -euo pipefail
umask 077
src=$(cd "$(dirname "$0")" && pwd)
tools=${PHONE_TOOLS:-}
keydir=${INSTALL_SIGN_DIR:?Set INSTALL_SIGN_DIR to your private build credentials directory}
if [ "${CSTI_DIRECT:-1}" = 1 ]; then
    out=IslandCoop-Framework-Fix-test2.apk
    id=local.island.coop.frameworkinstall
    label="岛屿联机框架助手  LemonLoader"
    permissions=()
else
    out=IslandCoop-Offline-Installer-test2.apk
    id=local.island.coop.offlineinstaller
    label="岛屿联机离线框架  LemonLoader"
    permissions=(-e '/android.permission.INTERNET/d' -e '/android.permission.ACCESS_NETWORK_STATE/d')
fi
if command -v apksigner >/dev/null; then
    signer=(apksigner)
else
    signer=("$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java" -Xmx240m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -cp "$tools/unpacked/usr/share/java/apksigner.jar:$tools/unpacked/usr/share/java/apksig.jar" com.android.apksigner.ApkSignerTool)
fi
"${signer[@]}" verify --min-sdk-version 29 --max-sdk-version 29 --verbose Official.apk
python3 "$src/package.py"
zipalign -f -p 4 work/unsigned.apk work/aligned.apk
"${signer[@]}" sign --key "$keydir/android-key.pk8" --cert "$keydir/public.pem" --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false --out "$out" work/aligned.apk
"${signer[@]}" verify --min-sdk-version 27 --verbose --print-certs "$out"
"${signer[@]}" verify --min-sdk-version 29 --max-sdk-version 29 --verbose "$out"
zipalign -c -p 4 "$out"
python3 "$src/package.py" "$out"
dotnet tools/Builder.dll work/Packaged.dll
aapt dump badging "$out" > work/badging.txt
grep -E '^(package:|application-label:|targetSdkVersion|sdkVersion|launchable-activity:|native-code:)' work/badging.txt
grep -Fq "package: name='$id' versionCode='2' versionName='1.0.1'" work/badging.txt
grep -Fq "application-label:'$label'" work/badging.txt
aapt dump permissions Official.apk | sed -e "s/com[.]lavagang[.]melonloader[.]installer/$id/g" "${permissions[@]}" > work/expected.permissions
aapt dump permissions "$out" > work/final.permissions
diff -u work/expected.permissions work/final.permissions
echo OFFLINE_MANIFEST_PASS
sha256sum "$out"
