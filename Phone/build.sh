#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
export TZ=UTC LC_ALL=C.UTF-8
cd "$(dirname "$0")/.."
version=$(cat VERSION)
case "${1:-}" in
    --full) output="IslandCoop-$version-android-full.apk" ;;
    --fix) output="IslandCoop-Android-403-test3.apk" ;;
    "") output="IslandCoop-$version-android.apk" ;;
    *) echo "Usage  bash Phone/build.sh [--full or --fix]" >&2; exit 2 ;;
esac
tools=${PHONE_TOOLS:-"$PWD/phone-tools"}
java_bin=${JAVA_BIN:-"$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java"}
if [ ! -x "$java_bin" ]; then java_bin=${JAVA_BIN:-java}; fi
aaptjar=${AAPT_JAR:-"$tools/android.jar"}
sign_cp=${SIGN_CP:-"$tools/unpacked/usr/share/java/apksigner.jar:$tools/unpacked/usr/share/java/apksig.jar"}
jvm=("$java_bin" -Xmx240m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -Dfile.encoding=UTF-8)
p="$PWD/Phone/out"
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp"/{classes,dex,assets} "$p"
(cd Build && sha256sum -c checks.sha256)
cp Build/{CSTIModLoader,IslandCoop}.dll "$tmp/assets/"
cp LICENSE "$tmp/assets/LICENSE.txt"
sources=""
fix_sha=""
if [ "${1:-}" = --fix ]; then
    python3 Phone/Offline/bundle.py --write "$tmp/assets"
    fix_sha=$(sha256sum "$tmp/assets/IslandCoop-Framework-Fix-test3.apk" | cut -d' ' -f1)
    sources=$(sha256sum "$tmp/assets/Sources.zip" | cut -d' ' -f1)
elif [ "${1:-}" = --full ]; then
    python3 Phone/full.py --write "$tmp/assets"
    sources=$(sha256sum "$tmp/assets/Sources.zip" | cut -d' ' -f1)
fi
cat > "$tmp/Hashes.java" <<JAVA
package local.island.coop;
final class Hashes {
  static final String SOURCES="$sources";
  static final String FIX_SHA="$fix_sha";
  static final String LOADER="$(sha256sum Build/CSTIModLoader.dll|cut -d' ' -f1)";
  static final String MOD="$(sha256sum Build/IslandCoop.dll|cut -d' ' -f1)";
}
JAVA
ecj=("${jvm[@]}" -jar "$tools/ecj.jar" -8 -encoding UTF-8 -proc:none -warn:+unusedImport)
"${ecj[@]}" -bootclasspath "$tools/android.jar" -d "$tmp/classes" Phone/src/*.java "$tmp/Hashes.java"
# Stable class order and ZIP metadata keep rebuilds comparable.
(cd "$tmp/classes" && find . -type f -name '*.class' -exec touch -t 200001010000 {} + &&
    find . -type f -name '*.class' | LC_ALL=C sort | zip -X -q "$tmp/input.jar" -@)
"${jvm[@]}" -cp "$tools/r8.jar" com.android.tools.r8.D8 --release --min-api 29 --lib "$tools/android.jar" --output "$tmp/dex" "$tmp/input.jar"
aapt2_bin=${AAPT2_BIN:-"$tools/unpacked/usr/bin/aapt2"}
if [ ! -x "$aapt2_bin" ]; then aapt2_bin=${AAPT2_BIN:-aapt2}; fi
run_aapt2(){
    LD_LIBRARY_PATH="$tools/unpacked/usr/lib/aarch64-linux-gnu/android:$tools/unpacked/usr/lib/aarch64-linux-gnu:${LD_LIBRARY_PATH:-}" "$aapt2_bin" "$@"
}
run_aapt2 compile --dir Phone/res -o "$tmp/resources.zip"
manifest=Phone/AndroidManifest.xml
if [ "${1:-}" = --fix ]; then
    sed 's/android:versionCode="6001"/android:versionCode="6003"/' "$manifest" > "$tmp/AndroidManifest.xml"
    manifest="$tmp/AndroidManifest.xml"
fi
run_aapt2 link -o "$tmp/base.apk" --manifest "$manifest" -I "$aaptjar" -A "$tmp/assets" "$tmp/resources.zip"
(cd "$tmp/dex" && touch -t 200001010000 classes.dex && zip -X -q "$tmp/base.apk" classes.dex)
zipalign -f -p 4 "$tmp/base.apk" "$tmp/aligned.apk"
keydir=${COOP_KEY_DIR:-"$HOME/.csti-coop-sign"}
(
    umask 077
    mkdir -p "$keydir"
    if [ -L "$keydir" ] || [ -L "$keydir/private.pk8" ] || [ -L "$keydir/public.pem" ]; then
        echo "Refusing to sign using a symlinked key or directory." >&2
        exit 1
    fi
    if [ ! -e "$keydir/private.pk8" ] && [ ! -e "$keydir/public.pem" ]; then
        openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out "$tmp/key.pem" 2>/dev/null
        openssl pkcs8 -topk8 -nocrypt -in "$tmp/key.pem" -outform DER -out "$keydir/private.pk8"
        openssl req -new -x509 -key "$tmp/key.pem" -out "$keydir/public.pem" -days 7300 -sha256 -subj '/CN=Island Coop local Android build/'
    fi
)
apksigner=("${jvm[@]}" -cp "$sign_cp" com.android.apksigner.ApkSignerTool)
if [ -z "${SIGN_CP:-}" ] && [ ! -f "$tools/unpacked/usr/share/java/apksigner.jar" ]; then apksigner=(apksigner); fi
"${apksigner[@]}" sign --key "$keydir/private.pk8" --cert "$keydir/public.pem" --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false --out "$tmp/Coop.apk" "$tmp/aligned.apk"
"${apksigner[@]}" verify --min-sdk-version 29 --verbose --print-certs "$tmp/Coop.apk"
"${apksigner[@]}" verify --min-sdk-version 29 --max-sdk-version 29 --verbose "$tmp/Coop.apk" > "$tmp/api29"
grep -q '^Verifies' "$tmp/api29"
echo API29_SIGNATURE_PASS
zipalign -c -p 4 "$tmp/Coop.apk"
run_aapt2 dump badging "$tmp/Coop.apk" > "$tmp/manifest"
grep -E "^(package:|sdkVersion:|targetSdkVersion:|launchable-activity:)" "$tmp/manifest"
grep -q "^sdkVersion:'29'" "$tmp/manifest"
grep -q "launchable-activity: name='local.island.coop.Main'" "$tmp/manifest"
run_aapt2 dump permissions "$tmp/Coop.apk" > "$tmp/permissions"
if grep -q '^uses-permission' "$tmp/permissions"; then echo "Unexpected permission"; exit 1; fi
unzip -tq "$tmp/Coop.apk"
unzip -p "$tmp/Coop.apk" assets/LICENSE.txt | cmp - LICENSE
grep -Fq "versionName='$version'" "$tmp/manifest"
for name in CSTIModLoader IslandCoop; do unzip -p "$tmp/Coop.apk" "assets/$name.dll" | cmp - "Build/$name.dll"; done
if [ "${1:-}" = --full ]; then
    python3 Phone/full.py --check "$tmp/Coop.apk"
elif [ "${1:-}" = --fix ]; then
    grep -Fq "versionCode='6003'" "$tmp/manifest"
    python3 Phone/Offline/bundle.py --check "$tmp/Coop.apk"
fi
cp "$tmp/Coop.apk" "$p/$output"
sha256sum "$p/$output"
echo 'PHONE_BUILD_PASS'
