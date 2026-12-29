# IslandCoop for Android

[简体中文](README.md)   [Build](docs/BUILD.md)   [Test coverage](docs/TESTING.md)   [License](LICENSE)

**0.5.0-rc.1** is an unofficial, in-game co-op mod and plugin loader for *Card Survival: Tropical Island*. Each of up to four players, including the host, controls a character in their own local save.

## Before installing

Use an authorized copy of the game. The target is Android 10 or newer on ARM64, game v1.05ac (sample build 133), Unity 2019.4.38f1, IL2CPP, and [LemonLoader 0.6.5.1](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1). The Android 10 target and four physical phones running the game still need live testing. The existing phone tests used Android 15 and simulated game objects.

**Back up your game and confirm the backup can be restored.** The mobile patch process clears game app data. See the [framework installation instructions](https://github.com/LemonLoader/MelonLoader/wiki/Installation). Use disposable saves. The offline helper does not patch or back up your game.

## Install and play

1. Set up the framework separately. Start the game once, reach its main menu and fully exit.
2. Run the matching Android helper and select the local `MelonLoader` folder or its game-specific subfolder. The helper UI is in Chinese. For manual setup, extract the mod archive and copy the two DLLs under `/sdcard/MelonLoader/com.winterspringgames.survivaljourney/`, keeping their paths.

   `Mods/CSTIModLoader.dll`

   `UserData/TideMods/Plugins/IslandCoop.dll`
3. In the game, open **Mods**, select **IslandCoop** and check all four SHA-256 groups. Tap **Load once** and confirm with **Run trusted DLL** within five seconds. This is required on every launch.
4. Each player opens and saves their own test game. Open **Co-op**. On a trusted LAN one player selects the camp number and **Host LAN**, then taps **PIN**. Others enter the host's private IPv4 address and six-digit room code, then tap **Join LAN**.
5. Compare all 16 verification digits with the host's screen before tapping **Same code**. Cancel if anything differs. The joining phone verifies the full certificate on the next TLS connection before sending the room code. Use TCP 41835 on your private network only.

## Game rules

The team time bar opens a work schedule. Select a teammate to match their projected finish, or use **Fit** for the latest teammate. **Use gap** accounts for time teammates already spent. Parallel jobs lasting 60 and 30 minutes take 60 minutes of team time. The second player can still use 30 minutes. Plans never advance game time.

**Bond** is opt-in. Overlapping time at the same site can reduce local loneliness. Overlapping **Talk** budgets have a stronger effect. Travel and unobserved intervals receive no credit. **Camp** shares eligible materials, requests and status. Confirmed transfers use native autosaves. Each phone keeps its own world, weather, encounters and inventory.

Finish outstanding transfers before leaving or upgrading. Hosts closing a shared room and players with unfinished transfers see an extra confirmation. Choose **Stay** to finish the order first. For an interruption, rejoin the original host using the original saves and camp number, return to the same location and verify the ground card count before resolving. Keep transaction journals. To disable the plugin, finish transfers, save, exit the game and move its DLL outside the plugin folder.

© 2026 IslandCoop contributors. Original code is available under [GPL-3.0-only](LICENSE), without warranty. The complete source accompanies the Android and mod packages. Game files, external installers, signing keys and third-party runtimes are excluded. See [third-party notices](THIRD_PARTY_NOTICES.md).
