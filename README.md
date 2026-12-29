# LemonLoader A10 Local  |  test1

[**下载 Android 10 安装器测试版 APK（约 29 MB）**](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-a10-test1/LemonLoader-A10-Local-test1.apk)　|　[源码与构建说明](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-a10-test1/LemonLoader-A10-Local-test1-source.zip)

这是基于 [LemonLoader 0.6.5.1](https://github.com/LemonLoader/MelonLoader/releases/tag/0.6.5.1) 的非官方安装器测试版，用于排查 Android 10 上启动闪退的问题。需要联机模组和岛屿联机助手的玩家请前往 [IslandCoop 0.5.0-rc.1](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.5.0-rc.1)。

### 如何测试

1. 下载上方的 APK。应用名称为 **LemonLoader A10 Local**，包名为 `local.island.a10.lemoninstallerapp`，可以保留原安装器。
2. 打开应用。如果能进入权限页或应用列表，本次启动测试就完成了。仅测试启动时无需授权。
3. 如果仍然闪退，请记录手机型号、系统版本和退出前的画面。如果出现 `Connection Error`，请记录提示文字。

**请勿在本次测试中点 Patch 或卸载游戏。** [上游安装说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation) 提醒，手机端打补丁会清除游戏应用数据。请事先备份存档和 OBB 文件，并确认能恢复。两个安装器可能共用工作目录，请避免同时操作。

### 改动与验证

Android 10 使用系统读写存储权限，Android 11 及以上保留原授权流程。这个独立签名的版本修改了存储权限逻辑、提示文字和应用标识，保留上游补丁引擎。APK 已通过 Android 10 签名检查和文件校验，权限逻辑通过了 211 条模拟断言。尚未在华为 nova 7 SE 上实测，游戏启动和存档操作也未验证。

APK SHA-256 为 `58fbc70514306212234331f1d833aba338cad45f8e4b14bfa0c1137ca065aa68`。附件中的校验文件同时列出源码压缩包的摘要。构建方法及上游参考范围见源码包中的 `BUILD.md`，安装器遵循 GPLv3。

Unofficial Android 10 startup test for the LemonLoader installer. Stop at the permissions screen or app list. Do not patch or uninstall the game during this test. The on-device patch process erases game data.

[构建说明](BUILD.md)　[变更说明](NOTES.txt)　[许可](LICENSE)
