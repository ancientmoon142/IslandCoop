#!/usr/bin/env bash
set -eu
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
runtime="${DOTNET_ROOT:-/data/data/com.termux/files/usr/lib/dotnet}"
csc=("$runtime"/sdk/8.*/Roslyn/bincore/csc.dll)
refs=("$runtime"/packs/Microsoft.NETCore.App.Ref/8.*/ref/net8.0/*.dll)
android=(work/{System.Private.CoreLib,System.Runtime,Mono.Android,Java.Interop,Microsoft.Maui.Essentials,Xamarin.AndroidX.Core}.dll)
compile() { dotnet "${csc[0]}" -nologo -deterministic -optimize+ -nostdlib "$@"; }
compile -target:library -out:work/Storage.dll "${android[@]/#/-r:}" src/Storage.cs
mkdir -p tools
cp Mono.Cecil.dll tools/
compile -target:exe -out:tools/Build.dll "${refs[@]/#/-r:}" -r:Mono.Cecil.dll src/Build.cs
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > tools/Build.runtimeconfig.json
dotnet tools/Build.dll
compile -target:exe -out:tools/Tests.dll "${refs[@]/#/-r:}" src/Storage.cs src/Tests.cs
cp tools/Build.runtimeconfig.json tools/Tests.runtimeconfig.json
dotnet tools/Tests.dll
