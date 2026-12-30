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
| Android 10 or later on ARM64 | [Full helper APK with the original framework installer](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android-full.apk) |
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

The target is v1.05ac with LemonLoader 0.6.5.1
The helper uses Chinese labels
Choose **导出官方框架安装包** to export the original installer if you need it
Open it in the file manager and complete framework setup with internet access
Skip this step if the correct framework is already installed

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
