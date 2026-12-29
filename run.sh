#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_PROCESSOR_COUNT=2 DOTNET_gcServer=0
bash loader/build.sh
dotnet build Test -m:1 -c Release --nologo
dotnet Test/bin/Release/net8.0/IslandCoop.Tests.dll
cmp Test/bin/Release/net8.0/IslandCoop.dll Mod/bin/Release/net8.0/IslandCoop.dll
cmp Test/bin/Release/net8.0/CSTIModLoader.dll Build/CSTIModLoader.dll
cp Mod/bin/Release/net8.0/IslandCoop.dll Build/
(cd Build && sha256sum CSTIModLoader.dll IslandCoop.dll | tee checks.sha256)
