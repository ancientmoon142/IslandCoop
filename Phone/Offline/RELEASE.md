**安卓 403 和安装回调修复测试版 3**

如果日志在 Retrieving release info from GitHub 后显示 403 rate limit exceeded  这是重装之前的发布信息查询失败  请关闭旧安装器  保留游戏  不需要卸载或提供 GitHub 令牌

如果旧框架已经装好且能正常进入游戏  不必重新打补丁  如果首次启动报 Failed to Download UnityDependencies  请先看 [已有框架的补救方法](https://github.com/ancientmoon142/IslandCoop/blob/lemonloader-offline-test3/Phone/Offline/README.md#已安装框架的补救方法)

| 你的情况 | 下载其中一个 |
| --- | --- |
| 已有岛屿联机助手 | [单独的框架修复工具 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Framework-Fix-test3.apk) |
| 第一次安装 | [含联机模组和框架修复工具的整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Android-403-test3.apk) |
| 想解压后直接拿到两个 APK | [双 APK 整合包 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Android-403-test3.zip) |

**手机端 Patch 和还原原版应用都会重装游戏并清除应用数据  未确认存档和 OBB 备份能恢复时请勿操作**  [上游风险说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

### 先校验

关闭旧版框架安装器  已装好 LemonLoader 0.6.5.1 时跳过框架安装  直接使用联机助手

1. 已有助手的玩家安装单独修复工具  新玩家在修复整合助手里点 **导出框架修复工具** 再安装导出的 APK  ZIP 用户直接安装解压出的框架修复工具
2. 打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  等待结果  测试到这里即可  这一步不修改游戏  自动下载不需要安装或存储权限
3. 保留自己的原版安装包  只有确认能恢复存档和 OBB 并接受重装后才继续  在 **Permissions** 检查 **安装应用权限** 后选择 Patch
4. 首次授予游戏存储权限后完全退出再启动  到主菜单后完全退出  打开 **岛屿联机助手** 检查 MelonLoader 目录并安装模组

取消或超时后请先确认游戏是否仍在  如果已完成卸载后中断  可能需要手动重装原版并恢复存档和 OBB  框架助手的应用备份不包含存档  卸载助手会删除它保存的应用备份

### 两份依赖可分开准备

框架和警告列表已内置  首次从上游获取两份 Unity 文件共约 25 MB  每份分别核对大小和 SHA256  第二份下载失败时保留第一份的有效缓存

手机网络受限时可在其他设备下载 [安装用 ARM64 文件](https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a) 和 [首次启动用压缩包](https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip)

把 `libunity.so.arm64-v8a` 和 `2019.4.38.zip` 原样放到手机内部存储的 **Download** 顶层  不要解压  在 **Permissions** 中开启 **手动导入文件**  再点 **准备并校验依赖**  安卓 11 起导入时需要 [所有文件访问权限](https://developer.android.com/training/data-storage/manage-all-files)  导入成功后可以关闭

### 这次修了什么

- 修复 [系统回调](https://developer.android.com/reference/android/content/pm/PackageInstaller#STATUS_PENDING_USER_ACTION) 被拦截  空间不足  设备不兼容或超时后一直等待的问题  缺少确认页面时停止  取消后不再自动重试
- 先核对备份和全部分包  完整写入系统安装会话后再请求卸载  卸载和安装各等待最多五分钟  成功后再核对游戏状态
- 框架助手只声明目标游戏的可见性  结果服务不再对外开放  手动导入文件权限可选  从包内目录定位原生库  不依赖分包文件名中的 arm64 字样
- 补丁不额外开启录音和调试  缺少依赖或生成签名失败时停止  新备份记录并复核每个 APK 的摘要  分包标识或摘要不匹配时停止  老备份没有历史摘要时仅能检查版本和结构
- 关闭生成器残留的下载入口和引擎备用联网路径  首次生成使用本地文件  核对 60 个模块并修复缺失或损坏的内容  保留无关文件

启动库和生成器的修改只在重新安装框架后生效  已能正常游玩的玩家无需为此重装

### 范围与测试

非官方测试版  目标为安卓 10 起 ARM64 卡牌生存 热带岛屿 v1.05ac 和 Unity 2019.4.38f1  公开附件没有游戏或 Unity 库  部分上游组件按 4 KB 对齐  出现大内存页提醒时建议取消安装  [安卓兼容性说明](https://developer.android.com/guide/practices/page-sizes)

使用与 [IslandCoop 0.6.0-rc.1](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.6.0-rc.1) 相同的两个联机 DLL 和协议 7  电脑玩家无需重新下载

向上游组件模拟 403  429  404  500 和返回网页的 200  测试本地导入  真实直链下载  缓存修复和下载中断  读取签名 APK 中的程序集模拟安装结果  用临时空白包检查单包和分包签名  安卓 15 的 ART 核对了 18 个系统接口  6 个组件和没有游戏界面时的启动库入口

两套运行环境分别使用空白测试包走完依赖准备  补丁生成  签名和模拟系统安装会话  写入内容与生成文件一致  未向安卓提交真实的安装或卸载请求

测试期间  上游原版生成器在命令行 Mono 运行库中读取 ZIP 时间信息时出现过间歇性崩溃  已单独复测  尚未确认原因和对游戏内启动的影响

尚未实测系统重装  游戏内首次生成  存档恢复或多台设备游戏联机  测试使用的临时包未安装

[完整说明](https://github.com/ancientmoon142/IslandCoop/blob/lemonloader-offline-test3/Phone/Offline/README.md)　[修复工具和整合助手对应源码](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Framework-Fix-test3-source.zip)　[文件校验清单](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/SHA256SUMS.txt)　[GitHub 限流说明](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)

Unofficial Android fix for release lookup limits and first launch dependencies
Use the standalone installer if you already have the helper
Choose **准备并校验依赖** to check dependencies without modifying the game
The direct download works without storage and install permissions
Only manual import needs file access
Patching or restoring the app erases game data
Verify your backups first
