#!/data/data/com.termux/files/usr/bin/bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")"
base=/sdcard/MelonLoader/com.winterspringgames.survivaljourney
host="$base/MelonLoader/net8/MelonLoader.dll"
mods="$base/Mods"
root="$base/UserData/TideMods"
plugins="$root/Plugins"
if [ "$#" -gt 1 ] || { [ "$#" -eq 1 ] && [ "$1" != status ]; }; then
    echo "用法  bash deploy.sh [status]"
    exit 1
fi
for path in "$base" "$mods" "$base/UserData" "$root" "$plugins" "$root/Backups" "$base/MelonLoader" "$base/MelonLoader/net8" "$host"; do
    if [ -L "$path" ]; then echo "路径是符号链接 已停止 "; exit 4; fi
done
if [ ! -d "$mods" ] || [ ! -f "$host" ]; then
    echo "还没找到本游戏的 LemonLoader 目录 未复制 配置框架前先备份存档 手机端 Patch 会清除应用数据 "
    exit 2
fi
if ! echo "5cd70450db040884645cc87694335eb2defbb8ce840fc149eed709ead3d2b03f  $host" | sha256sum -c -; then
    echo "框架版本不符 没有修改文件 "; exit 3
fi
if [ "${1-}" = status ]; then
    for f in "$mods/CSTIModLoader.dll" "$plugins/IslandCoop.dll"; do
        if [ -L "$f" ]; then echo "已跳过符号链接 $f"
        elif [ ! -f "$f" ]; then echo "缺少 $f"
        elif cmp -s "$f" "Build/$(basename "$f")"; then echo "与发布包一致 $f"
        else echo "文件不同 $f"; fi
    done
    if [ ! -L "$root/loader.log" ] && [ -f "$root/loader.log" ]; then grep -E 'IslandCoop|CSTI_LOADER_READY|MOD ERROR|CSTI_COOP' "$root/loader.log" | tail -n 10 || :; fi
    trial="$root/IslandCoop/runtime.txt"
    if [ ! -L "$root/IslandCoop" ] && [ ! -L "$trial" ] && [ -f "$trial" ]; then head -c 320 "$trial"; else echo "还未生成原游戏接口检测结果 进入存档后打开 Coop "; fi
    exit 0
fi
(cd Build && sha256sum -c checks.sha256)
# Inspect both destinations and all needed backups before creating any directory.
names=(CSTIModLoader IslandCoop)
dst=("$mods/CSTIModLoader.dll" "$plugins/IslandCoop.dll")
src=(Build/CSTIModLoader.dll Build/IslandCoop.dll)
backup=("" "")
stage=("" "")
version=("" "")
changed=(0 0)
needed=(1 1)
refuse() { echo "文件与预期不符 已停止并保留原文件 $1"; exit 4; }
same_file() { [ -f "$1" ] && [ ! -L "$1" ] && cmp -s "$1" "$2"; }
missing() { [ ! -e "$1" ] && [ ! -L "$1" ]; }
for i in 0 1; do
    target=${dst[i]}
    if missing "$target"; then continue; fi
    if same_file "$target" "${src[i]}"; then needed[i]=0; continue; fi
    [ -f "$target" ] && [ ! -L "$target" ] || refuse "$target"
    case "$i/$(sha256sum "$target" | cut -d' ' -f1)" in
        0/5e25a3919a06b50b20514ad1e058ad958cb7e169f218083858436346309cfbef) version[i]=0.2 ;;
        1/608875f112722754327bfc90351824ade7b2284543717f00a1e449d53861f5f9) version[i]=0.3 ;;
        1/38d2ac767f345ab20068e9b1457392db153c61e7656926d6933c6add9e03dee9) version[i]=0.4 ;;
        0/e04d986e0a0ff1f6f86cdbba99b19a24b8162293552ede15cc94f2bd4fa2180b) version[i]=0.5.0-rc.1 ;;
        1/c81b82c9c9b664154fceac3cfe0c7f573095b9d0c54aeffbd8d7904dfe6947e1) version[i]=0.5.0-rc.1 ;;
        *) refuse "$target" ;;
    esac
    backup[i]="$root/Backups/${names[i]}-${version[i]}.dll.bak"
    missing "${backup[i]}" || same_file "${backup[i]}" "$target" || refuse "${backup[i]}"
done
finish_deployment() {
    local rc=$? i tmp
    trap - EXIT
    set +e
    for i in 1 0; do
        if [ "$rc" != 0 ] && [ "${changed[i]}" = 1 ]; then
            if same_file "${dst[i]}" "${src[i]}"; then
                if [ -n "${backup[i]}" ]; then
                    tmp=$(mktemp "$(dirname "${dst[i]}")/.restore-XXXXXXXX") &&
                        cp "${backup[i]}" "$tmp" && cmp -s "${backup[i]}" "$tmp" &&
                        mv -f "$tmp" "${dst[i]}" && same_file "${dst[i]}" "${backup[i]}" ||
                        echo "还原失败 请检查备份 ${backup[i]}"
                else
                    rm -- "${dst[i]}"
                fi
            else
                echo "安装期间文件有改动 请手动检查 ${dst[i]}"
            fi
        fi
        if [ -n "${stage[i]}" ]; then rm -f -- "${stage[i]}"; fi
    done
    exit "$rc"
}
trap finish_deployment EXIT
mkdir -p "$plugins"
for i in 0 1; do
    [ "${needed[i]}" = 1 ] || continue
    stage[i]=$(mktemp "$(dirname "${dst[i]}")/.cooptmp-XXXXXXXX")
    cp "${src[i]}" "${stage[i]}"
    same_file "${stage[i]}" "${src[i]}" || exit 5
    if [ -n "${backup[i]}" ]; then
        mkdir -p "$root/Backups"
        if missing "${backup[i]}"; then
            cp -n "${dst[i]}" "${backup[i]}"
        fi
        same_file "${backup[i]}" "${dst[i]}" || refuse "${backup[i]}"
        echo "已保留 ${version[i]} 备份 ${backup[i]}"
    fi
done
for i in 0 1; do
    [ "${needed[i]}" = 1 ] || continue
    if [ -n "${backup[i]}" ]; then
        same_file "${dst[i]}" "${backup[i]}" || refuse "${dst[i]}"
        mv -f "${stage[i]}" "${dst[i]}"
    else
        missing "${dst[i]}" || refuse "${dst[i]}"
        mv -n "${stage[i]}" "${dst[i]}"
        missing "${stage[i]}" || refuse "${dst[i]}"
    fi
    changed[i]=1
done
for i in 0 1; do
    same_file "${dst[i]}" "${src[i]}" || { echo "安装后校验失败"; exit 6; }
done
echo "复制并校验成功 重启游戏 点 Mods 切换到 IslandCoop 核对校验值 再点 Load once 和 Run trusted DLL "
sha256sum Build/IslandCoop.dll
