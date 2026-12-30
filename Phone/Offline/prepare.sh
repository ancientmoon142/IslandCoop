#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Run in a separate build directory. Fetch pinned inputs without the
# GitHub API. No Unity binary is fetched by this script in either mode.
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
case "${CSTI_DIRECT:-1}" in
    0|1) ;;
    *) echo "CSTI_DIRECT must be 0 or 1" >&2; exit 2 ;;
esac
mkdir -p downloads work
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
fetch_pinned() {
    local file=$1 expected=$2 url=$3
    if [ ! -e "$file" ]; then
        curl -fLsS --max-time 300 --retry 2 --proto '=https' --proto-redir '=https' "$url" -o "$tmp/part"
        echo "$expected  $tmp/part" | sha256sum -c -
        mv -n "$tmp/part" "$file"
    fi
    echo "$expected  $file" | sha256sum -c -
}
release=https://github.com/LemonLoader/MelonLoader/releases/download/0.6.5.1
source=https://raw.githubusercontent.com/LemonLoader/MelonLoader/0.6.5.1
app=https://raw.githubusercontent.com/LemonLoader/MelonLoaderInstaller/39cddc6e6d4c736d5210f1e7ea15c89d09963c5f
fetch_pinned Official.apk fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78 "$release/com.lavagang.melonloader.installer.apk"
fetch_pinned downloads/official-melon.zip 1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6 "$release/melon_data.zip"
fetch_pinned downloads/warnings.json bd456ac56b3f5e9b5b49be49681f260277326c3b13cebf313eff1b283fc2e984 "$app/package_warnings.json"
fetch_pinned downloads/loader-license 308825e57df5967a1317e39eb02b497605827409e23b1011530d91260de61e24 "$source/LICENSE.md"
fetch_pinned downloads/loader-notice fa8a41e3af296d32953080d3aef628898d4c0c0b3d02f612aa4a96a54c8cea18 "$source/NOTICE.txt"
if [ ! -e Mono.Cecil.dll ]; then
    fetch_pinned downloads/cecil.nupkg 9cf1706f35b4f209c28da7417608bed7a307621b0f0179c52258af78bc4668d0 \
        https://api.nuget.org/v3-flatcontainer/mono.cecil/0.11.5/mono.cecil.0.11.5.nupkg
    unzip -p downloads/cecil.nupkg lib/netstandard2.0/Mono.Cecil.dll > "$tmp/Mono.Cecil.dll"
    mv -n "$tmp/Mono.Cecil.dll" Mono.Cecil.dll
fi
if [ "${CSTI_DIRECT:-1}" = 0 ]; then
    if [ ! -f downloads/libunity.so.arm64-v8a ]; then
        echo "Private build requires your local file in downloads/libunity.so.arm64-v8a" >&2
        exit 2
    fi
    if [ ! -f downloads/UnityDependencies_2019.4.38.zip ]; then
        echo "Private build requires your local file in downloads/UnityDependencies_2019.4.38.zip" >&2
        exit 2
    fi
    fetch_pinned downloads/unity-license f412d80541036fc696650727795bb4af0dfbe4e2ed4d70ebeee1dd009d7cd266 \
        https://raw.githubusercontent.com/LavaGang/MelonLoader.UnityDependencies/3b210a83b6dad468c59d5a31789f77bfafcc161b/LICENSE.md
fi
python3 "$src/package.py" --inputs
python3 "$src/unpack.py" Official.apk work
