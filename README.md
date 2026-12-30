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
| 只用手机 | [安卓整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android-full.apk) | 含模组和可导出的原版 LemonLoader 安装工具 |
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

1. Android 10 起 ARM64 目标游戏 v1.05ac 框架 LemonLoader 0.6.5.1
2. 打开岛屿联机助手 首次安装点 **导出官方框架安装包** 从文件管理器打开导出的 APK 并按说明联网配置框架 已装匹配框架时跳过这一步
3. 进入主菜单后完全退出游戏 回助手选 **选择目录并检查** 选择内部存储中的 `MelonLoader` 目录 点 **安装联机模组**
4. 游戏内打开 **Mods** 选择 **IslandCoop** 与助手逐组核对完整校验值 确认可信后点 **Load once** 五秒内再点 **Run trusted DLL** 每次重启都需确认

[手机速查](快速开始.txt)　[手动安装和交接恢复](使用说明.txt)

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
