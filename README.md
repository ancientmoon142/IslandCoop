# IslandCoop 岛屿联机

卡牌生存 热带岛屿的非官方局域网协作模组

支持 Windows x64 使用 Proton 的 Linux 和 Steam Deck 以及 Android ARM64

每人使用自己的角色和存档 含房主共二至四人 房主也可以先独自开房

**0.6.0-rc.1 公开测试版**　[English](README.en.md)　[玩法手册](docs/CONTENT.md)　[发布页](https://github.com/ancientmoon142/IslandCoop/releases/tag/v0.6.0-rc.1)

## 选一个下载

| 适合谁 | 文件 | 使用方法 |
| --- | --- | --- |
| 给全队准备 | [整队合集 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-team.zip) | 解压后先看 START.txt 电脑用 PC 目录 手机用 Android 里的 APK |
| 只用电脑 | [电脑整合包 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-win-linux.zip) | 自带安装程序 BepInEx 5 x64 和插件 |
| 手机新安装或遇到 403 | [安卓 403 修复整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Android-403-test3.apk) | 含联机模组和非官方框架修复工具 首次另取两份 Unity 依赖 共约 25 MB |
| 已有助手遇到 403 | [单独框架修复工具 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/lemonloader-offline-test3/IslandCoop-Framework-Fix-test3.apk) | 安装后在 Apps 选游戏 点准备并校验依赖 |
| 需要原版框架安装器 | [安卓整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android-full.apk) | 含模组和可导出的原版 LemonLoader 安装工具 |
| 电脑已有兼容框架 | [仅电脑插件 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-plugin-only.zip) | 复制插件并保留已有框架 |
| 手机已有框架 | [安卓轻量助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android.apk) | 检查目录后安装模组 |

每位玩家都需要原版游戏　[Steam 电脑原版](https://store.steampowered.com/app/1694420/Card_Survival_Tropical_Island/)　[Google Play 安卓原版](https://play.google.com/store/apps/details?id=com.winterspringgames.survivaljourney)

联机面板和安卓游戏内的 Mods 菜单会读取本机原版设置里的笔记本 书页 装订环 字体和按钮样式

游戏界面还没加载好时会暂用简易菜单 包里没有原版游戏或美术资源

升级前用旧版完成交接 取回仓库物资 备份存档和模组目录

所有玩家一起升级到协议 7 自建角色的仓库按角色配置分开 旧库存不会自动合并

## 电脑安装

退出游戏 将整合包完整解压到空目录

**Windows** 双击 `IslandCoop-Windows.exe` 核对游戏目录后确认

**Linux 和 Steam Deck** 在桌面模式打开解压目录 运行 `bash IslandCoop-Linux.sh`

在 Steam 游戏属性里启用 Proton 并将下行复制到启动选项

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

从 Steam 启动游戏 按 **F8** 或点 **Coop** 打开面板 点 **中文** 切换语言

[电脑安装与排查](docs/DESKTOP.md)　[Proton 启动设置](https://docs.bepinex.dev/master/articles/advanced/steam_interop.html)

## 手机安装

> **手机端 Patch 会清除游戏应用数据**

> 请先确认备份可以恢复 没有可恢复的备份时请勿 Patch

> [框架官方安装说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

**原版安装器遇到 403 rate limit exceeded**  这是查询发布版本时的限流  发生在重装游戏之前  关闭该安装器  已有联机助手时只下载上面的单独修复工具  不用再导出旧的官方工具

测试版 3 在线校验依赖时无需授予安装或存储权限  手动从 Download 导入时才需要在 Permissions 开启文件访问  如要安装或还原  请先保留原版安装包  确认存档和 OBB 能恢复  再到 Permissions 检查安装应用权限  系统提示超时或取消时先核对游戏是否仍在  不会自动重试

1. Android 10 起 ARM64 目标游戏 v1.05ac 框架 LemonLoader 0.6.5.1  已装匹配框架的玩家从第三步开始
2. 新安装可在修复整合助手点 **导出框架修复工具**  用文件管理器安装导出的 APK  打开 **岛屿联机框架助手**  在 Apps 选卡牌生存  点 **准备并校验依赖**  校验不会改游戏  确认备份可恢复后再决定是否执行 Patch
3. 首次授予游戏存储权限后完全退出再启动  进入主菜单后完全退出游戏 回助手选 **选择目录并检查** 选择内部存储中的 `MelonLoader` 目录 点 **安装联机模组**
4. 游戏内打开 **Mods** 选择 **IslandCoop** 与助手逐组核对完整校验值 确认可信后点 **Load once** 五秒内再点 **Run trusted DLL** 每次重启都需确认

**已打过补丁且卡在首次启动**  出现 Failed to Download UnityDependencies 时先看下面的补救方法  无需为了下载失败重复重装  如果出现大内存页提醒请先取消安装  上游部分启动库在 16 KB 机型上仍有兼容风险

[修复版详情和手动导入 Unity 依赖](Phone/Offline/README.md)　[修复版发布页](https://github.com/ancientmoon142/IslandCoop/releases/tag/lemonloader-offline-test3)　[手机速查](快速开始.txt)　[手动安装和交接恢复](使用说明.txt)

## 开局和组队

打开 **岛屿手册** 比较猎人 农夫 游客和人鱼 可以复制特质到自建方案 再在原版新游戏里创建角色

各自读档并保存一次 房主选择营地并创建局域网房间 点 **PIN** 展开房间信息

队友填写房主私有 IPv4 和六位房间码 逐组核对房主屏幕上的四组校验码 十六位全部相同才确认

只使用可信局域网 默认 TCP 41835 不做公网端口转发

| 想一起做什么 | 从哪里开始 |
| --- | --- |
| 一起准备开局 | 角色与开局里查看预设物品和特质 自建方案支持本地保存 |
| 合作建造 | 制作与建造里点蓝图和相关内容 查看现有数量 用缺额发布需求 队友点我来帮忙 |
| 查游戏内容 | 十三个手册章节覆盖全部十二类原版卡牌 还有指南 日志 遭遇 技能 行动和解锁提示 |
| 安排工作 | 选择工种 对齐队友结束时间 采集六十分钟和做饭三十分钟可以并行完成 |
| 交换物资 | 从公共仓库确认交接 扩展仓库支持更多没有额外状态的普通堆叠物品 |

每人保留自己的地图 战斗 事件和背包 目标和分工不会代做动作

陪伴默认关闭 启用会改变孤独感 休息会消耗时间 交接会改动真实卡牌并自动保存

请先用可舍弃的存档试用 完成交接再离开 房间不会同步整个游戏世界

## 测试和维护

自动测试使用模拟游戏对象 通过真实网络回环检查电脑和安卓四进程混合组队

原版样本的 1908 张卡牌和其余注册条目均已在两端模拟打开 包含中英文说明和翻页测试

尚未完成 Windows 和 Proton 原游戏 手机系统选择器 真实存档写入及四台物理设备验收

[测试范围](docs/TESTING.md)　[源码构建](docs/BUILD.md)　[下载校验和回退](docs/RELEASE.md)　[协议](docs/PROTOCOL.md)　[加载器](docs/LOADER.md)

[更新记录](CHANGELOG.md)　[参与维护](CONTRIBUTING.md)　[安全报告](SECURITY.md)　[第三方说明](THIRD_PARTY_NOTICES.md)　[GPLv3](LICENSE)

原创代码由 IslandCoop contributors 按 GPL-3.0-only 发布 项目与游戏开发商无隶属关系
