**原版安装器遇到 403 rate limit exceeded 时使用这个版本**

本次修复的是获取框架发布信息时的 GitHub 接口限流  这个报错发生在重装游戏之前  不用卸载游戏  不用提供 GitHub 令牌

| 你的情况 | 下载其中一个 |
| --- | --- |
| 已有岛屿联机助手 | [单独的框架修复工具 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Framework-Fix-test1.apk) |
| 第一次安装 | [含联机模组和框架修复工具的整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Android-403-test1.apk) |
| 想解压后直接拿到两个 APK | [双 APK 整合包 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Android-403-test1.zip) |

**手机端 Patch 和还原原版应用都会重装游戏并清除应用数据  未确认存档和 OBB 备份能恢复时请勿操作**  [上游风险说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

### 先校验

关闭旧版框架安装器  已装好 LemonLoader 0.6.5.1 时跳过框架安装  直接使用联机助手

1. 已有助手的玩家安装单独修复工具  新玩家在修复整合助手里点 **导出框架修复工具** 再安装导出的 APK  ZIP 用户直接安装解压出的框架修复工具
2. 打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  等待结果  测试到这里即可  这一步不修改游戏
3. 只有确认能恢复备份并接受游戏重装后才继续 Patch  配置完成后进游戏主菜单再完全退出  打开 **岛屿联机助手** 检查 MelonLoader 目录并安装模组

### 下载失败时

框架和警告列表已内置  公开版首次从上游直链单独获取约 23 MB 的 Unity 依赖  文件校验通过后可重复使用缓存

如果手机访问不了 GitHub 可在其他设备[下载上游 ARM64 依赖](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a)  把原文件放到手机内部存储的 **Download** 目录第一层  保留文件名 `libunity.so.arm64-v8a`  回到框架助手再点 **准备并校验依赖**

### 范围与测试

非官方 Android ARM64 测试版  目标为卡牌生存 热带岛屿 v1.05ac 和 Unity 2019.4.38f1  公开包没有游戏或 Unity 库  游戏首次启动仍可能需要联网

使用与 [IslandCoop 0.6.0-rc.1](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.6.0-rc.1) 相同的两个联机 DLL 和协议 7  电脑玩家无需重新下载

两组 ARM64 运行环境各通过 55 项检查  覆盖真实直链下载  本地导入  损坏文件拒绝  取消确认  实际游戏版本元数据读取和原版引擎解压  Android ART 另行检查了六个框架安装器组件和整合助手的文件导出  尚未在游戏中执行重装  存档恢复或多台设备实测

[完整说明](https://github.com/ancientmoon142/IslandCoop/blob/lemonloader-offline-test1/Phone/Offline/README.md)　[修复工具和整合助手对应源码](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/IslandCoop-Framework-Fix-test1-source.zip)　[文件校验清单](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test1/SHA256SUMS.txt)　[GitHub 限流说明](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)

Unofficial Android installer fix for the release lookup rate limit
Use the standalone installer if you already have the helper
Choose **准备并校验依赖** to check dependencies without modifying the game
Patching or restoring the app erases game data
Verify your backups first
