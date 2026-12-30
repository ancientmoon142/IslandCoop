# IslandCoop

An unofficial local network mod for Card Survival Tropical Island

**0.6.0-rc.1 public test release**　[中文](README.md)　[GitHub release](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.6.0-rc.1)

Two to four players can work together on a trusted LAN
Each player needs their own game and save on [Steam](https://store.steampowered.com/app/1694420/Card_Survival_Tropical_Island/) or [Google Play](https://play.google.com/store/apps/details?id=com.winterspringgames.survivaljourney)
The host can open a room alone

## Choose one download

| Device | Package |
| --- | --- |
| Mixed group | [Team ZIP with both desktop and Android installers](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-team.zip) |
| Windows x64 or Linux with Proton | [Desktop ZIP with BepInEx 5 x64](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-win-linux.zip) |
| First Android setup or GitHub 403 | [Android helper APK with the unofficial framework fix](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Android-403-test3.apk) |
| GitHub 403 with an existing helper | [Standalone framework fix APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Framework-Fix-test3.apk) |
| Original framework installer on Android ARM64 | [Full helper APK with the original framework installer](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android-full.apk) |
| Existing BepInEx 5 x64 | [Desktop plugin only](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-plugin-only.zip) |
| Existing LemonLoader 0.6.5.1 | [Small offline helper APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android.apk) |

Coop and the in-game Android Mods menu use the notebook pages rings fonts and button styles from the running game
Simple controls take over while the original menu or input system is unavailable
The installers contain no game or game art

Finish pending trades and retrieve your supplies before upgrading
Back up game saves and mod data together
All players need protocol 7 and compatible clock settings
Custom characters now use separate storage based on local character settings
Old inventories are never merged automatically

## Desktop

Extract the whole package to a new directory
The team package keeps the desktop files under `PC`

On Windows open `IslandCoop-Windows.exe` and check the game folder before installing
On Linux and Steam Deck use desktop mode and run `bash IslandCoop-Linux.sh` in that directory
Enable Proton and set the following [Steam launch option](https://docs.bepinex.dev/master/articles/advanced/steam_interop.html)

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

For manual installation follow the bundled `IslandCoop-README.txt`
Launch the game through Steam and press F8 to open Coop

## Android

**Patching on a phone clears game app data**
Check that you can restore your backup before using Patch
See the [official installation guide](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

The target is Android 10 or later on ARM64 with v1.05ac and LemonLoader 0.6.5.1
Skip framework setup if that version is already working

If the original installer reports **403 rate limit exceeded** during release lookup then close it
This happens before the reinstall stage
Use the standalone fix if you already have the mod helper
For a new setup open the combined helper and choose **导出框架修复工具** to export the fixed installer
Open the exported APK in the file manager
In **岛屿联机框架助手** select the game under Apps and choose **准备并校验依赖**
This verifies both files without changing the game or requiring storage or app installation permissions for the direct download
Keep a copy of the original game installer and verify that you can restore your saves and OBB files before patching or restoring
Check **安装应用权限** under Permissions for these operations
If Android times out or you cancel a prompt check whether the game is still installed before trying again

The unofficial [framework fix](https://github.com/ancientmoon142/IslandCoop/releases/tag/lemonloader-offline-test3) bundles the original loader data and avoids GitHub API calls
It verifies two pinned Unity downloads totaling about 25 MB and caches each one separately
For offline setup put the [ARM64 file](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a) and [startup archive](https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip) in Download as `libunity.so.arm64-v8a` and `2019.4.38.zip` then enable **手动导入文件** in Permissions before verification
You can turn file access off after import
The new generator checks local modules without contacting remote services
If a previous install stops at Failed to Download UnityDependencies see the [existing install instructions](Phone/Offline/README.md) before considering a reinstall
Fully exit and restart the game after granting storage access
Some upstream libraries still have 4 KB alignment so devices using 16 KB pages may have launch issues

Start the game once and fully exit after reaching the main menu
Choose **选择目录并检查** in the helper and select the `MelonLoader` directory
Choose **安装联机模组** and start the game again
Open Mods and select IslandCoop
Check all four lines of the SHA256 value against the helper before you trust the DLL
Choose **Load once** then **Run trusted DLL** within five seconds on each launch

## Play together

Open Island guide and compare the Hunter Farmer Tourist and Mermaid starts
Use Copy perks or My plan before creating a survivor in the original New Game screen
The plan stays on this device and never unlocks perks

Load and save a disposable test world on each device
Use **Host LAN** then **PIN** or choose **Join LAN** with the private IPv4 address and six digits
Compare all four groups of the verification code with the host before accepting
Use only a trusted LAN on TCP 41835

Pick a blueprint and inspect its related ingredients
Use the estimated shortfall to ask for supplies and let a teammate claim the task
Use the job board to coordinate work and compare finish times
The host keeps a shared camp inventory for each location
Trades change cards and save the local game
Rest spends time and optional Bond affects loneliness

Maps battles events and backpacks stay local
Automated checks verify the original Android scene references and exercise the menus using simulated game objects
The notebook tests open 6934 entries and 7204 description pages per platform across both languages
Live gameplay on Windows Proton Android and four physical devices still needs verification

[Build](docs/BUILD.md)　[Testing](docs/TESTING.md)　[Verification](docs/RELEASE.md)　[Third party notices](THIRD_PARTY_NOTICES.md)　[GPLv3](LICENSE)
