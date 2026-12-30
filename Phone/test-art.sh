#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(cat VERSION)
tools=${PHONE_TOOLS:-"$PWD/phone-tools"}
java_bin=${JAVA_BIN:-"$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java"}
if [ ! -x "$java_bin" ]; then java_bin=${JAVA_BIN:-java}; fi
jvm=("$java_bin" -Xmx180m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -Dfile.encoding=UTF-8)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp"/{classes,dex}
"${jvm[@]}" -jar "$tools/ecj.jar" -8 -encoding UTF-8 -proc:none -classpath "$tools/android.jar" -d "$tmp/classes" Phone/src/Install.java Phone/src/Export.java Phone/src/LocalTree.java Phone/test/*.java
(cd "$tmp/classes" && zip -q "$tmp/test.jar" local/island/coop/{OnDevice,Check,StorageTest}*.class && zip -q "$tmp/main.jar" local/island/coop/{Install,LocalTree,Export}*.class)
"${jvm[@]}" -cp "$tools/r8.jar" com.android.tools.r8.D8 --release --min-api 29 --lib "$tools/android.jar" --classpath "$tmp/main.jar" --output "$tmp/dex" "$tmp/test.jar"
(cd "$tmp/dex" && zip -q "$tmp/tests.jar" classes.dex)
cp "${COOP_TEST_HELPER:-Phone/out/IslandCoop-$version-android.apk}" "$tmp/coop.apk"
chmod 444 "$tmp/tests.jar" "$tmp/coop.apk"
dalvikvm -Xmx96m -cp "$tmp/coop.apk:$tmp/tests.jar" local.island.coop.OnDevice "$tmp/coop.apk"
