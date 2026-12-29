#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Optional. Only for rebuilding the helper APK. No packages are installed.
set -euo pipefail
cd "$(dirname "$0")/.."
tools=${PHONE_TOOLS:-"$PWD/phone-tools"}
mkdir -p "$tools"
cd "$tools"
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
get_jar(){
    local name=$1 digest=$2 url=$3
    if [ -f "$name" ]; then
        echo "$digest  $name" | sha256sum -c -
        return
    fi
    curl --proto '=https' --proto-redir '=https' -fsSL --max-time 240 --retry 2 "$url" -o "$temp/input"
    if [ "$name" = android.jar ]; then
        base64 -d "$temp/input" > "$temp/output"
    else
        mv "$temp/input" "$temp/output"
    fi
    echo "$digest  $temp/output" | sha256sum -c -
    mv -n "$temp/output" "$name"
    echo "$digest  $name" | sha256sum -c -
}
get_jar android.jar 17ec5ec253c45463160c5a37e9bae5f41b35184010cbdd9240749c7d30e1afd7 'https://android.googlesource.com/platform/prebuilts/sdk/+/refs/heads/main/29/public/android.jar?format=TEXT'
get_jar ecj.jar 97c566b120009c203a2fc8b291f4a9adbc171cf1ccb70f06f6b4e1828c00ce8e 'https://repo.maven.apache.org/maven2/org/eclipse/jdt/ecj/3.38.0/ecj-3.38.0.jar'
get_jar r8.jar 59753e70a74f918389cc87f1b7d66b5c0862932559167425708ded159e3de439 'https://dl.google.com/dl/android/maven2/com/android/tools/r8/8.3.37/r8-8.3.37.jar'
