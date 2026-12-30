**安卓 403 和首次启动修复测试版 2**

如果日志在 Retrieving release info from GitHub 后显示 403 rate limit exceeded  这是重装之前的发布信息查询失败  请关闭旧安装器  保留游戏  不需要卸载或提供 GitHub 令牌

如果旧框架已经装好且能正常进入游戏  不必重新打补丁  如果首次启动报 Failed to Download UnityDependencies  请先看 [已有框架的补救方法](https://github.com/ancientmoon142/IslandCoop/blob/lemonloader-offline-test2/Phone/Offline/README.md#已安装框架的补救方法)

| 你的情况 | 下载其中一个 |
| --- | --- |
| 已有岛屿联机助手 | [单独的框架修复工具 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test2/IslandCoop-Framework-Fix-test2.apk) |
| 第一次安装 | [含联机模组和框架修复工具的整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test2/IslandCoop-Android-403-test2.apk) |
| 想解压后直接拿到两个 APK | [双 APK 整合包 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test2/IslandCoop-Android-403-test2.zip) |

**手机端 Patch 和还原原版应用都会重装游戏并清除应用数据  未确认存档和 OBB 备份能恢复时请勿操作**  [上游风险说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

### 先校验

关闭旧版框架安装器  已装好 LemonLoader 0.6.5.1 时跳过框架安装  直接使用联机助手

1. 已有助手的玩家安装单独修复工具  新玩家在修复整合助手里点 **导出框架修复工具** 再安装导出的 APK  ZIP 用户直接安装解压出的框架修复工具
2. 打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  等待结果  测试到这里即可  这一步不修改游戏
3. 只有确认能恢复备份并接受游戏重装后才继续 Patch  首次授予游戏存储权限后完全退出再启动  到主菜单后完全退出  打开 **岛屿联机助手** 检查 MelonLoader 目录并安装模组

### 两份依赖可分开准备

框架和警告列表已内置  首次从上游获取两份 Unity 文件共约 25 MB  每份分别核对大小和 SHA256  第二份下载失败时保留第一份的有效缓存

手机网络受限时可在其他设备下载 [安装用 ARM64 文件](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a) 和 [首次启动用压缩包](https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip)

把 `libunity.so.arm64-v8a` 和 `2019.4.38.zip` 原样放到手机内部存储的 **Download** 顶层  不要解压  回到框架助手点 **准备并校验依赖**

### 这次还修了什么

- 新框架的生成器使用本地依赖  不查询远程配置或下载预生成包  本机生成仍需要时间和空间
- 不再只看版本号  检查 60 个模块的内容  缺失或损坏时从校验通过的压缩包恢复  保留无关文件
- 安卓 10 使用普通存储权限  安卓 11 起检查系统文件访问授权  没有专属设置页时尝试系统列表  授权后请完全退出再启动
- 启动时逐文件暂存并检查长度  读取中断时保留先前文件  新启动库和生成器只会在安装框架后生效

### 范围与测试

非官方测试版  目标为安卓 10 起 ARM64 卡牌生存 热带岛屿 v1.05ac 和 Unity 2019.4.38f1  公开附件没有游戏或 Unity 库  部分上游组件按 4 KB 对齐  出现大内存页提醒时建议取消安装  [安卓兼容性说明](https://developer.android.com/guide/practices/page-sizes)

使用与 [IslandCoop 0.6.0-rc.1](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.6.0-rc.1) 相同的两个联机 DLL 和协议 7  电脑玩家无需重新下载

用上游组件复现了 403  429  404  500 和返回网页的 200  覆盖本地导入  真实直链下载  校验失败后重试  原版引擎解压和临时空包布局  生成器测试覆盖本地缓存和依赖修复  Android ART 检查了安装器组件和没有游戏界面时的启动库入口  尚未执行游戏重装  游戏内首次生成  存档恢复或多台设备实测

[完整说明](https://github.com/ancientmoon142/IslandCoop/blob/lemonloader-offline-test2/Phone/Offline/README.md)　[修复工具和整合助手对应源码](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test2/IslandCoop-Framework-Fix-test2-source.zip)　[文件校验清单](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test2/SHA256SUMS.txt)　[GitHub 限流说明](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)

Unofficial Android fix for release lookup limits and first launch dependencies
Use the standalone installer if you already have the helper
Choose **准备并校验依赖** to check dependencies without modifying the game
Patching or restoring the app erases game data
Verify your backups first
