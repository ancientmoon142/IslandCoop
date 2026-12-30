#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
runtime="${DOTNET_ROOT:?Set DOTNET_ROOT to the directory with the .NET 8 SDK}"
csc=("$runtime"/sdk/8.*/Roslyn/bincore/csc.dll)
refs=("$runtime"/packs/Microsoft.NETCore.App.Ref/8.*/ref/net8.0/*.dll)
android=(work/{System.Private.CoreLib,System.Runtime,Mono.Android,Java.Interop,Microsoft.Maui.Essentials,Xamarin.AndroidX.Core,AssetRipper.Primitives,System.IO.Compression,System.Security.Cryptography,MelonLoader.Installer.App}.dll)
compile_offline() {
    dotnet "${csc[0]}" -nologo -deterministic -optimize+ -nostdlib -warnaserror+ -langversion:12 "$@"
}
extra=()
if [ "${CSTI_DIRECT:-1}" = 1 ]; then
    extra=(-define:DIRECT -r:work/System.Net.Http.dll -r:work/System.Private.Uri.dll "$src/Direct.cs")
fi
compile_offline -target:library -out:work/Island.Input.dll "${android[@]/#/-r:}" "$src/Storage.cs" "$src/Assets.cs" "${extra[@]}"
if [ "${1:-}" = --bindings ]; then exit 0; fi
mkdir -p tools
cp Mono.Cecil.dll tools/
compile_offline -out:tools/Builder.dll "${refs[@]/#/-r:}" -r:Mono.Cecil.dll "$src/Builder.cs"
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > tools/Builder.runtimeconfig.json
dotnet tools/Builder.dll
compile_offline -out:tools/StorageTests.dll "${refs[@]/#/-r:}" "$src/Storage.cs" "$src/Tests.cs"
cp tools/Builder.runtimeconfig.json tools/StorageTests.runtimeconfig.json
dotnet tools/StorageTests.dll
