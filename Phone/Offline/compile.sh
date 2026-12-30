#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
runtime="${DOTNET_ROOT:?Set DOTNET_ROOT to the directory with the .NET 8 SDK}"
csc=("$runtime"/sdk/8.*/Roslyn/bincore/csc.dll)
refs=("$runtime"/packs/Microsoft.NETCore.App.Ref/8.*/ref/net8.0/*.dll)
android=(work/{System.Private.CoreLib,System.Runtime,System.Runtime.InteropServices,Mono.Android,Java.Interop,Microsoft.Maui.Essentials,Xamarin.AndroidX.Core,AssetRipper.Primitives,MelonLoader.Installer.Core,System.Collections,System.IO.Compression,System.Security.Cryptography,MelonLoader.Installer.App}.dll)
compile_offline() {
    dotnet "${csc[0]}" -nologo -deterministic -optimize+ -nostdlib -warnaserror+ -langversion:12 "$@"
}
extra=()
if [ "${CSTI_DIRECT:-1}" = 1 ]; then
    extra=(-define:DIRECT -r:work/System.Net.Http.dll -r:work/System.Private.Uri.dll "$src/Direct.cs")
fi
mkdir -p tools
cp Mono.Cecil.dll tools/
compile_offline -out:tools/Builder.dll "${refs[@]/#/-r:}" -r:Mono.Cecil.dll "$src/Builder.cs" "$src/CoreLink.cs" "$src/Startup/Generator.cs"
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > tools/Builder.runtimeconfig.json
compile_offline -target:library -out:work/Island.RuntimeInput.dll "${refs[@]/#/-r:}" "$src/Startup/RuntimeLibraries.cs"
dotnet tools/Builder.dll --generator
if [ ! -s work/Island.Bootstrap.so ] || [ ! -s work/NativeSources.zip ]; then bash "$src/Native/build.sh"; fi
python3 "$src/Native/verify.py" work/Island.Bootstrap.so
cat > work/Bindings.cs <<BINDINGS
namespace MelonLoader.Installer.App.Utils;
internal static partial class IslandOffline
{
    internal const long GeneratorLength = $(wc -c < work/Island.Generator.dll);
    internal const long BootstrapLength = $(wc -c < work/Island.Bootstrap.so);
    internal const string GeneratorDigest = "$(sha256sum work/Island.Generator.dll | cut -d' ' -f1 | tr a-f A-F)";
    internal const string BootstrapDigest = "$(sha256sum work/Island.Bootstrap.so | cut -d' ' -f1 | tr a-f A-F)";
}
BINDINGS
compile_offline -target:library -out:work/Island.Input.dll "${android[@]/#/-r:}" "$src/Storage.cs" "$src/Assets.cs" "$src/Packages.cs" "$src/Install.cs" "$src/StagedRuntime.cs" work/Bindings.cs "${extra[@]}"
if [ "${1:-}" = --bindings ]; then exit 0; fi
dotnet tools/Builder.dll
compile_offline -out:tools/StorageTests.dll "${refs[@]/#/-r:}" "$src/Storage.cs" "$src/Tests.cs"
cp tools/Builder.runtimeconfig.json tools/StorageTests.runtimeconfig.json
dotnet tools/StorageTests.dll
