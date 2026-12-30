#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")"
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
base="$temp/MelonLoader/com.winterspringgames.survivaljourney"
sed "s|^base=/sdcard/|base=$temp/|" deploy.sh > "$temp/test.sh"
cp -r Build "$temp/"
test_run() {
    local code=0
    bash "$temp/test.sh" "${@:2}" > "$temp/test.txt" 2>&1 || code=$?
    if [ "$code" != "$1" ]; then cat "$temp/test.txt"; exit 1; fi
}
test_run 2
test ! -e "$base"
echo "PASS no writes when host is absent"
mkdir -p "$base/Mods" "$base/MelonLoader/net8"
host="$base/MelonLoader/net8/MelonLoader.dll"
echo "wrong host" > "$host"
test_run 3
test ! -e "$base/UserData"
echo "PASS incompatible host blocked"
cp refs/MelonLoader.dll "$host"
echo "keep" > "$base/Mods/CSTIModLoader.dll"
test_run 4
test "$(cat "$base/Mods/CSTIModLoader.dll")" = "keep"
test ! -e "$base/UserData"
echo "PASS existing files preserved"
rm "$base/Mods/CSTIModLoader.dll"
test_run 0
cmp Build/CSTIModLoader.dll "$base/Mods/CSTIModLoader.dll"
cmp Build/IslandCoop.dll "$base/UserData/TideMods/Plugins/IslandCoop.dll"
echo "PASS both copies verified"
test_run 0
test_run 0 status
echo "PASS repeat deployment and status"
addon="$base/UserData/TideMods/Plugins/IslandCoop.dll"
printf 'external' > "$addon"
test_run 4
test "$(cat "$addon")" = external
echo "PASS unknown plugin preserved"
for v in 0.3 0.4; do
    prev="../IslandCoop-$v/Build/IslandCoop.dll"
    if [ -f "$prev" ]; then
        cp "$prev" "$addon"
        mkdir -p "$base/UserData/TideMods/Backups"
        backup="$base/UserData/TideMods/Backups/IslandCoop-$v.dll.bak"
        echo "do not replace" > "$backup"
        test_run 4
        test "$(cat "$backup")" = "do not replace"
        cmp "$addon" "$prev"
        echo "PASS conflicting $v backup stops update"
        rm "$backup"
        test_run 0
        cmp "$backup" "$prev"
        cmp Build/IslandCoop.dll "$addon"
        echo "PASS known $v upgrade with backup"
        test_run 0 status
        grep -q '与发布包一致' "$temp/test.txt"
    fi
done
loader="$base/Mods/CSTIModLoader.dll"
backup_dir="$base/UserData/TideMods/Backups"
known_loader=../TideLoader-0.2/Build/CSTIModLoader.dll
known_mod=../IslandCoop-0.4/Build/IslandCoop.dll
if [ ! -f "$known_loader" ] || [ ! -f "$known_mod" ]; then
    # Standalone source archives contain no previous binaries. Simulate the
    # same update paths by replacing only the digests in the temporary copy.
    known_loader="$temp/previous-loader"
    known_mod="$temp/previous-mod"
    printf 'old-test-loader' > "$known_loader"
    printf 'old-test-mod' > "$known_mod"
    sed -i -e "s|5e25a3919a06b50b20514ad1e058ad958cb7e169f218083858436346309cfbef|$(sha256sum "$known_loader"|cut -d' ' -f1)|" \
           -e "s|38d2ac767f345ab20068e9b1457392db153c61e7656926d6933c6add9e03dee9|$(sha256sum "$known_mod"|cut -d' ' -f1)|" "$temp/test.sh"
fi
mkdir -p "$backup_dir"
cp "$known_loader" "$loader"
cp "$known_mod" "$addon"
loader_backup="$backup_dir/CSTIModLoader-0.2.dll.bak"
printf 'keep backup' > "$loader_backup"
test_run 4
cmp "$loader" "$known_loader"
cmp "$addon" "$known_mod"
test "$(cat "$loader_backup")" = "keep backup"
echo "PASS conflicting loader backup stops both upgrades"
rm "$loader_backup"
cp "$temp/test.sh" "$temp/retry"
sed -i '/^    changed\[i\]=1/a\    if [ "$i" = 0 ]; then exit 7; fi' "$temp/test.sh"
test_run 7
cmp "$loader" "$known_loader"
cmp "$addon" "$known_mod"
echo "PASS rollback after interrupted paired upgrade"
cp "$temp/retry" "$temp/test.sh"
test_run 0
cmp "$loader_backup" "$known_loader"
cmp "$backup_dir/IslandCoop-0.4.dll.bak" "$known_mod"
cmp "$loader" Build/CSTIModLoader.dll
cmp "$addon" Build/IslandCoop.dll
echo "PASS paired upgrade keeps both old files"
test_run 0
cmp "$loader_backup" "$known_loader"
echo "PASS repeated upgrade keeps original loader backup"
previous=Phone/out/IslandCoop-0.5.0-rc.1-android.apk
if [ -f "$previous" ]; then
    unzip -p "$previous" assets/CSTIModLoader.dll > "$temp/prior-loader"
    unzip -p "$previous" assets/IslandCoop.dll > "$temp/prior-mod"
    cp "$temp/prior-loader" "$loader"
    cp "$temp/prior-mod" "$addon"
    sed -i '/^    changed\[i\]=1/a\    if [ "$i" = 0 ]; then exit 7; fi' "$temp/test.sh"
    test_run 7
    cmp "$loader" "$temp/prior-loader"
    cmp "$addon" "$temp/prior-mod"
    cp "$temp/retry" "$temp/test.sh"
    test_run 0
    cmp "$backup_dir/CSTIModLoader-0.5.0-rc.1.dll.bak" "$temp/prior-loader"
    cmp "$backup_dir/IslandCoop-0.5.0-rc.1.dll.bak" "$temp/prior-mod"
    cmp "$loader" Build/CSTIModLoader.dll
    cmp "$addon" Build/IslandCoop.dll
    echo "PASS upgrade from 0.5.0-rc.1 APK payloads with rollback and both backups"
fi
mv "$loader" "$temp/saved-loader"
ln -s "$temp/saved-loader" "$loader"
test_run 4
cmp "$temp/saved-loader" Build/CSTIModLoader.dll
rm "$loader"
mv "$temp/saved-loader" "$loader"
echo "PASS linked loader refused"
test_run 1 wrong
test_run 1 status extra
echo "PASS invalid arguments blocked"
mv "$base/UserData/TideMods/Plugins" "$temp/other"
ln -s "$temp/other" "$base/UserData/TideMods/Plugins"
test_run 4
echo "PASS linked destination refused"
rm "$base/UserData/TideMods/Plugins"
mv "$temp/other" "$base/UserData/TideMods/Plugins"
cp "$addon" "$temp/snapshot"
printf 'corruption' >> "$temp/Build/IslandCoop.dll"
test_run 1
cmp "$addon" "$temp/snapshot"
echo "PASS damaged package refused before writing"
echo DEPLOY_TEST_PASS
