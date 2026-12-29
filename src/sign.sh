#!/usr/bin/env bash
set -euo pipefail
umask 077
tools="${PHONE_TOOLS:-$PWD/../IslandCoop-0.5/phone-tools}"
out=LemonLoader-A10-Local-test1.apk
keydir="${SIGN_DIR:-$PWD/.signing}"
mkdir -p "$keydir"
if [ ! -e "$keydir/private.pk8" ] && [ ! -e "$keydir/public.pem" ]; then
    openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -outform DER -out "$keydir/private.pk8" 2>/dev/null
    openssl pkcs8 -topk8 -nocrypt -inform DER -in "$keydir/private.pk8" -outform DER -out "$keydir/android-key.pk8"
    openssl req -new -x509 -keyform DER -key "$keydir/private.pk8" -out "$keydir/public.pem" -days 7300 -sha256 -subj '/CN=IslandCoop unofficial A10 test build/'
fi
if command -v apksigner >/dev/null; then
    signer=(apksigner)
else
    signer=("$tools/unpacked/usr/lib/jvm/java-21-openjdk-arm64/bin/java" -Xmx240m -XX:ActiveProcessorCount=2 -XX:+UseSerialGC -cp "$tools/unpacked/usr/share/java/apksigner.jar:$tools/unpacked/usr/share/java/apksig.jar" com.android.apksigner.ApkSignerTool)
fi
"${signer[@]}" verify --min-sdk-version 29 --max-sdk-version 29 --verbose Official.apk
python3 src/package.py
zipalign -f -p 4 work/unsigned.apk work/aligned.apk
"${signer[@]}" sign --key "$keydir/android-key.pk8" --cert "$keydir/public.pem" --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false --out "$out" work/aligned.apk
"${signer[@]}" verify --min-sdk-version 29 --max-sdk-version 29 --verbose --print-certs "$out"
zipalign -c -p 4 "$out"
python3 src/package.py "$out"
dotnet tools/Build.dll work/Packaged.dll
aapt dump badging "$out" > work/badging.txt
grep -E '^(package:|application-label:|targetSdkVersion|sdkVersion|launchable-activity:|native-code:)' work/badging.txt
grep -q "package: name='local.island.a10.lemoninstallerapp'" work/badging.txt
grep -q "application-label:'LemonLoader A10 Local'" work/badging.txt
aapt dump permissions Official.apk | sed 's/com\.lavagang\.melonloader\.installer/local.island.a10.lemoninstallerapp/g' > work/original.permissions
aapt dump permissions "$out" > work/local.permissions
diff -u work/original.permissions work/local.permissions
sha256sum "$out"
