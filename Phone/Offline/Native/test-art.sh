#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
# Direct Android test of the JNI entry guard. This never starts the game.
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
tools=${PHONE_TOOLS:?Set PHONE_TOOLS}
java_bin=${JAVA_BIN:-"$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java"}
if [ ! -x "$java_bin" ]; then java_bin=${JAVA_BIN:-java}; fi
jvm=("$java_bin" -Xmx180m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -Dfile.encoding=UTF-8)
tmp=$(mktemp -d "$PWD/.test-art-XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp"/{classes,dex}
"${jvm[@]}" -jar "$tools/ecj.jar" -8 -encoding UTF-8 -proc:none -classpath "$tools/android.jar" -d "$tmp/classes" "$src/UnityPlayer.java"
(cd "$tmp/classes" && zip -q "$tmp/test.jar" com/unity3d/player/UnityPlayer.class)
"${jvm[@]}" -cp "$tools/r8.jar" com.android.tools.r8.D8 --release --min-api 29 --lib "$tools/android.jar" --output "$tmp/dex" "$tmp/test.jar"
(cd "$tmp/dex" && zip -q "$tmp/tests.jar" classes.dex)
echo '1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6  downloads/official-melon.zip' | sha256sum -c -
unzip -p downloads/official-melon.zip native/libdobby.so > "$tmp/libdobby.so"
cp work/Island.Bootstrap.so "$tmp/libBootstrap.so"
chmod 444 "$tmp/tests.jar" "$tmp"/*.so
LD_LIBRARY_PATH="$tmp:${LD_LIBRARY_PATH:-}" dalvikvm -Djava.library.path="$tmp" -Xmx96m -cp "$tmp/tests.jar" com.unity3d.player.UnityPlayer "$tmp/libBootstrap.so"
