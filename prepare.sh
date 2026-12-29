#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p refs Build
archive=refs/melon_data.zip
digest=1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6
source_url=https://github.com/LemonLoader/MelonLoader/releases/download/0.6.5.1/melon_data.zip
if [ ! -f "$archive" ]; then
    temp=$(mktemp refs/.download.XXXXXXXX)
    trap 'rm -f -- "$temp"' EXIT
    if [ -n "${CSTI_MELON_ARCHIVE:-}" ]; then
        cp "$CSTI_MELON_ARCHIVE" "$temp"
    else
        curl --proto '=https' --proto-redir '=https' --max-time 240 -fsSL --retry 2 "$source_url" -o "$temp"
    fi
    echo "$digest  $temp" | sha256sum -c -
    mv -n "$temp" "$archive"
fi
echo "$digest  $archive" | sha256sum -c -
for name in 0Harmony MelonLoader AssetRipper.VersionUtilities; do
    if [ ! -e "refs/$name.dll" ]; then
        unzip -p "$archive" "MelonLoader/net8/$name.dll" > "refs/$name.dll.tmp"
        mv "refs/$name.dll.tmp" "refs/$name.dll"
    fi
done
sha256sum -c <<'SUM'
5cd70450db040884645cc87694335eb2defbb8ce840fc149eed709ead3d2b03f  refs/MelonLoader.dll
eca2ca748bbb311544535ca8da12657c7a683c524e23e26daa22c7b611def41d  refs/0Harmony.dll
4c5dd1306c7508090bb352c3c78ff19e558f1121a5bc88ba095a38d81c0035a6  refs/AssetRipper.VersionUtilities.dll
SUM
