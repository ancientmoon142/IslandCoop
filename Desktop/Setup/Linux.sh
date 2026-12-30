#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Optional desktop installer. The release packer embeds a fixed file list below.
set -euo pipefail
initial=$PWD
cd -P -- "$(dirname -- "$0")"
bundle=$PWD
title="IslandCoop"
game_exe="Card Survival - Tropical Island.exe"
assembly="Card Survival - Tropical Island_Data/Managed/Assembly-CSharp.dll"
plugin=BepInEx/plugins/IslandCoop
mod="$plugin/IslandCoop.Desktop.dll"
bep=BepInEx/core/BepInEx.dll
old=e5ffcb4a4b89f6cf29a316c5fab033c6bcf8f0203297ddcfe3f8a13697efdd5a
prior_bep=475f794330ff7da4e70f892694498cf516d41eb9b064faa5797e09a1dd546b33
options='WINEDLLOVERRIDES="winhttp.dll=n,b" %command%'
mode=ask
dialog=terminal
if [[ ! -t 0 ]]; then
    if command -v kdialog >/dev/null; then dialog=kdialog
    elif command -v zenity >/dev/null; then dialog=zenity
    fi
fi
say() {
    if [[ ${LC_ALL:-${LC_MESSAGES:-${LANG:-}}} == zh* ]]; then printf '%s' "$2"; else printf '%s' "$1"; fi
}
inform() {
    if [[ $mode == ask && $dialog == kdialog ]]; then kdialog --title "$title" --msgbox "$1"
    elif [[ $mode == ask && $dialog == zenity ]]; then zenity --info --no-markup --title="$title" --text="$1"
    else printf '%s\n' "$1"
    fi
}
stop_install() {
    inform "$(say 'Setup stopped    Check the game folder and existing files' '安装已停止    请核对游戏目录和已有文件')"
    exit 1
}
is_game() {
    [[ -f $1/$game_exe && -f $1/$assembly ]]
}
find_game() {
    local steam manifest library name path
    for steam in "$@"; do
        [[ -d $steam ]] || continue
        local -a folders=("$steam")
        if [[ -f $steam/steamapps/libraryfolders.vdf ]]; then
            while IFS= read -r path; do
                [[ $path == /* ]] && folders+=("$path")
            done <<< "$(awk -F'"' '$2=="path" {print $4}' "$steam/steamapps/libraryfolders.vdf")"
        fi
        for library in "${folders[@]}"; do
            manifest="$library/steamapps/appmanifest_1694420.acf"
            [[ -f $manifest ]] || continue
            name=$(awk -F'"' '$2=="installdir" {print $4; exit}' "$manifest")
            [[ -n $name && $name != */* && $name != *..* ]] || continue
            path="$library/steamapps/common/$name"
            if is_game "$path"; then printf '%s\n' "$path"; return 0; fi
        done
    done
    return 1
}
cd -P -- "$initial"
case ${1:-} in
    --find) [[ $# == 2 ]] || exit 2; find_game "$2"; exit ;;
    --check|--install) [[ $# == 2 ]] || exit 2; mode=$1; game=$2 ;;
    "") if is_game "$bundle"; then game=$bundle
        else
            game=$(find_game "$HOME/.steam/steam" "$HOME/.local/share/Steam" \
                "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam" || true)
        fi
        if [[ -z $game ]]; then
            prompt=$(say 'Choose the Steam game folder' '请选择 Steam 游戏目录')
            case $dialog in
                kdialog) game=$(kdialog --title "$prompt" --getexistingdirectory "$HOME") || exit 0 ;;
                zenity) game=$(zenity --title="$prompt" --file-selection --directory) || exit 0 ;;
                *) printf '%s\n' "$prompt"; IFS= read -r game || exit 2 ;;
            esac
        fi ;;
    *) [[ $# == 1 ]] || exit 2; game=$1 ;;
esac
is_game "$game" || stop_install
game=$(cd -P -- "$game" && pwd -P)
read_number() { od -v -An -t "u$2" -j "$1" -N "$2" -- "$game/$game_exe" | tr -d '[:space:]'; }
[[ $(read_number 0 2) == 23117 ]] || stop_install
pe=$(read_number 60 4)
[[ $pe =~ ^[0-9]+$ && $(read_number "$pe" 4) == 17744 && $(read_number "$((pe+4))" 2) == 34404 ]] || stop_install

hash_file() { sha256sum < "$1" | cut -d' ' -f1; }
missing() { [[ ! -e $1 && ! -L $1 ]]; }
plain_path() {
    local root=$1 path=$2
    while [[ -n $path ]]; do
        [[ ! -L "$root/$path" ]] || stop_install
        if [[ $path != */* ]]; then break; fi
        path=${path%/*}
        [[ ! -e "$root/$path" || -d "$root/$path" ]] || stop_install
    done
}
declare -A sums
declare -a payload=() needed=() changed=() created=()
while read -r sha rel; do
    [[ $sha =~ ^[0-9a-f]{64}$ && $rel != *..* ]] || stop_install
    case $rel in
        BepInEx/core/*|"$plugin"/*|.doorstop_version|doorstop_config.ini|winhttp.dll) ;;
        *) stop_install ;;
    esac
    sums["$rel"]=$sha
    if [[ $rel != "$mod" && $rel != winhttp.dll ]]; then payload+=("$rel"); fi
done <<'CHECKSUMS'
# INSTALL_FILES
CHECKSUMS
payload+=("$mod" winhttp.dll)
plain_path "$game" "$bep"
existing=0
upgrade=0
if [[ -f $game/$bep ]]; then
    known=$(hash_file "$game/$bep")
    [[ $known == "$prior_bep" || $known == "${sums[$bep]}" ]] || stop_install
    [[ -f $game/BepInEx/core/BepInEx.Preloader.dll && -f $game/winhttp.dll && -f $game/doorstop_config.ini ]] || stop_install
    existing=1
else
    for rel in BepInEx/core MelonLoader version.dll dinput8.dll; do missing "$game/$rel" || stop_install; done
fi
missing "$game/BepInEx/plugins/IslandCoop.Desktop.dll" || stop_install
for rel in "${payload[@]}"; do
    if [[ $existing == 1 && $rel != "$plugin"/* ]]; then continue; fi
    plain_path "$bundle" "$rel"
    plain_path "$game" "$rel"
    [[ -f $bundle/$rel && $(hash_file "$bundle/$rel") == "${sums[$rel]}" ]] || stop_install
    if ! missing "$game/$rel"; then
        [[ -f $game/$rel ]] || stop_install
        previous=$(hash_file "$game/$rel")
        if [[ $rel == "$plugin"/* && $previous == "${sums[$rel]}" ]]; then continue; fi
        [[ $rel == "$mod" && $previous == "$old" && $existing == 1 ]] || stop_install
        upgrade=1
    fi
    needed+=("$rel")
done
if [[ $mode == --check ]]; then printf '%s\n' "${#needed[@]}"; exit 0; fi
if [[ $mode == ask && ${#needed[@]} != 0 ]]; then
    prompt="$(say 'Exit the game and back up your saves first' '请先退出游戏并备份存档')"$'\n'
    prompt+="$(say 'Finish pending transfers before updating' '升级前请先完成交接并取回自建角色仓库物资')"$'\n\n'
    prompt+="$(say 'Install IslandCoop here' '安装到此处')"$'\n'"$game"
    case $dialog in
        kdialog) kdialog --title "$title" --yesno "$prompt" || exit 0 ;;
        zenity) zenity --question --no-markup --title="$title" --text="$prompt" || exit 0 ;;
        *) printf '%s\n' "$prompt" "$(say 'Type Y to continue' '输入 Y 继续')"; IFS= read -r answer; [[ $answer == [Yy] ]] || exit 0 ;;
    esac
fi
temp=
backup=
rollback() {
    local rel i
    set +e
    if [[ -n $temp ]]; then rm -f -- "$temp"; fi
    for ((i=${#changed[@]}-1;i>=0;i--)); do
        rel=${changed[i]}
        [[ -f $game/$rel && ! -L $game/$rel && $(hash_file "$game/$rel") == "${sums[$rel]}" ]] || continue
        if [[ $rel == "$mod" && $upgrade == 1 ]]; then
            [[ -n $backup && $(hash_file "$backup") == "$old" ]] && mv -fT -- "$backup" "$game/$rel"
        else rm -f -- "$game/$rel"
        fi
    done
    for ((i=${#created[@]}-1;i>=0;i--)); do rmdir -- "${created[i]}" 2>/dev/null || true; done
}
make_parent() {
    local parent=${1%/*}
    if [[ ! -d $parent ]]; then
        make_parent "$parent"
        mkdir -- "$parent"
        created+=("$parent")
    fi
}
trap rollback EXIT
trap 'exit 1' INT TERM
for rel in "${needed[@]}"; do
    dest=$game/$rel
    make_parent "$dest"
    temp=$(mktemp -- "$dest.XXXXXXXX.new")
    cp -- "$bundle/$rel" "$temp"
    [[ $(hash_file "$temp") == "${sums[$rel]}" ]] || stop_install
    if [[ $rel == "$mod" && $upgrade == 1 ]]; then
        plain_path "$game" BepInEx/IslandCoopBackups/test
        make_parent "$game/BepInEx/IslandCoopBackups/test"
        backup=$(mktemp -- "$game/BepInEx/IslandCoopBackups/IslandCoop.XXXXXXXX.dll.bak")
        cp -- "$dest" "$backup"
        [[ $(hash_file "$backup") == "$old" && $(hash_file "$dest") == "$old" ]] || stop_install
        mv -fT -- "$temp" "$dest"
    else
        mv -nT -- "$temp" "$dest"
        missing "$temp" || stop_install
    fi
    changed+=("$rel")
    temp=
    [[ $(hash_file "$dest") == "${sums[$rel]}" ]] || stop_install
done
trap - EXIT INT TERM
prompt=$(say 'Verified    Enable Proton and copy this line to Steam launch options' '已核对    启用 Proton 后把下面一行复制到 Steam 启动选项')
if [[ $mode == ask && $dialog == kdialog ]]; then kdialog --title "$title" --inputbox "$prompt" "$options" >/dev/null || true
elif [[ $mode == ask && $dialog == zenity ]]; then zenity --entry --title="$title" --text="$prompt" --entry-text="$options" >/dev/null || true
else printf '%s\n' "$prompt" "$options"
fi
