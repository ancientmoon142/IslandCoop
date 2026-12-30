#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")/.."
tools=${PHONE_TOOLS:-"$PWD/phone-tools"}
java_bin=${JAVA_BIN:-"$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java"}
if [ ! -x "$java_bin" ]; then java_bin=${JAVA_BIN:-java}; fi
jvm=("$java_bin" -Xmx160m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -Dfile.encoding=UTF-8)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
"${jvm[@]}" -jar "$tools/ecj.jar" -8 -encoding UTF-8 -proc:none -d "$tmp" Phone/src/Install.java Phone/src/Export.java Phone/test/Check.java
"${jvm[@]}" -cp "$tmp" local.island.coop.Check
