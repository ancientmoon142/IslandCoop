#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Android only. Read the DEX of the signed installer without installing it.
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
tools=${PHONE_TOOLS:-"$src/../../phone-tools"}
java_bin=${JAVA_BIN:-"$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java"}
if [ ! -x "$java_bin" ]; then java_bin=${JAVA_BIN:-java}; fi
jvm=("$java_bin" -Xmx180m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -Dfile.encoding=UTF-8)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp"/{classes,dex}
mode=${CSTI_DIRECT:-1}
case "$mode" in
    1) apk=IslandCoop-Framework-Fix-test3.apk ;;
    0) apk=IslandCoop-Offline-Installer-test3.apk ;;
    *) exit 2 ;;
esac
"${jvm[@]}" -jar "$tools/ecj.jar" -8 -encoding UTF-8 -proc:none -classpath "$tools/android.jar" -d "$tmp/classes" "$src/ApkBindings.java"
(cd "$tmp/classes" && zip -q "$tmp/test.jar" local/island/check/ApkBindings.class)
"${jvm[@]}" -cp "$tools/r8.jar" com.android.tools.r8.D8 --release --min-api 27 --lib "$tools/android.jar" --output "$tmp/dex" "$tmp/test.jar"
(cd "$tmp/dex" && zip -q "$tmp/tests.jar" classes.dex)
cp "$apk" "$tmp/installer.apk"
chmod 444 "$tmp/tests.jar" "$tmp/installer.apk"
# Standalone ART does not initialize the application framework system property JNI bridge.
sdk=$(getprop ro.build.version.sdk)
[[ "$sdk" =~ ^[0-9]+$ ]]
dalvikvm -Xmx96m -cp "$tmp/installer.apk:$tmp/tests.jar" local.island.check.ApkBindings "$tmp/installer.apk" "$mode" "$sdk"
