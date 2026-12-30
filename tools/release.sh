#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
# Clean rebuild of both platforms. This never creates a remote or uploads data.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
version=$(cat VERSION)
name=IslandCoop-$version
python3 tools/audit.py --release
revision=$(git rev-parse HEAD)
if git rev-parse -q --verify "refs/tags/v$version" >/dev/null; then
    test "$(git rev-list -1 "v$version")" = "$revision" || { echo "Tag points to a different revision"; exit 2; }
fi
test -s "Phone/out/$name-android.apk" && test -s "Phone/out/$name-android-full.apk" &&\
    test -s "dist/desktop/$name-win-linux.zip" && test -s Build/IslandCoop.dll && test -s Build/CSTIModLoader.dll ||
    { echo "First run bash tools/check.sh --all"; exit 2; }
export CSTI_INSTALLER=$(realpath "${CSTI_INSTALLER:?Provide the original LemonLoader installer}")
export ISLAND_DESKTOP_CACHE=$(realpath "${ISLAND_DESKTOP_CACHE:-Desktop/refs/downloads}")
export PHONE_TOOLS=$(realpath "${PHONE_TOOLS:-phone-tools}")
export CSTI_MELON_ARCHIVE="$PWD/refs/melon_data.zip"
export COOP_KEY_DIR=$(realpath "${COOP_KEY_DIR:-$HOME/.csti-coop-sign}")
cmp docs/SIGNING-CERT.crt "$COOP_KEY_DIR/public.pem"
mkdir -p dist .local
target="$PWD/dist/$name"
if [ -e "$target" ]; then echo "Release directory already exists. Verify it or move it aside."; exit 2; fi
stage=$(mktemp -d "$PWD/.local/release.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
git archive --format=zip --prefix="$name/" -o "$stage/source.zip" "$revision"
unzip -tq "$stage/source.zip"
unzip -q "$stage/source.zip" -d "$stage"
(cd "$stage/$name" && bash tools/check.sh --all)
test "$(git rev-parse HEAD)" = "$revision"
python3 tools/audit.py --release
python3 tools/pack.py "$stage"
python3 tools/test_distribution.py "$stage/release"
mv -T -n "$stage/release" "$target"
test ! -e "$stage/release"
python3 tools/verify_release.py "$target"
echo "Release files in dist/$name"
