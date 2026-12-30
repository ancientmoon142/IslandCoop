# IslandCoop 电脑版 0.6.0-rc.1

这是卡牌生存 热带岛屿 Steam 版的非官方局域网协作模组 2 至 4 人各用自己的角色和本地存档 Windows x64 Linux 和 Steam Deck 共用一个安装包 Linux 通过 Steam Play 和 Proton 运行 Windows 版 可查阅[游戏文件清单](https://steamdb.info/depot/1694421/)和 [BepInEx 的 Steam 与 Proton 说明](https://docs.bepinex.dev/master/articles/advanced/steam_interop.html)

**请先备份原版存档和联机数据 用可舍弃的角色测试** 已经用原插件 框架库 模拟游戏对象和本机回环连接做过验证 Windows Proton 下的游戏内运行 原版存档读写和四台设备同玩仍需实测

## 安装

| 电脑上的现状 | 只选一个文件 |
| --- | --- |
| 原版游戏 无加载器 | `IslandCoop-0.6.0-rc.1-win-linux.zip` 含 [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) |
| 已有可工作的 BepInEx 5 x64 | `IslandCoop-0.6.0-rc.1-plugin-only.zip` 保留原框架 |
| 已有其他加载器 未知的 `winhttp.dll` 或 `doorstop_config.ini` | 先查明来源 备份后在干净的游戏副本或已验证的 BepInEx 5 环境中试用 |

### 安装程序

退出游戏 将整合包完整解压到空文件夹 整队合集的 `PC` 目录内容相同

| 平台 | 操作 |
| --- | --- |
| Windows x64 | 打开 `IslandCoop-Windows.exe` 找不到时选择原版游戏程序 核对目录再确认 |
| Linux 和 Steam Deck | 桌面模式在解压目录打开终端 执行 `bash IslandCoop-Linux.sh` 可使用 KDE 或 Zenity 对话框 也可以在终端输入路径 |

Windows 安装程序需要系统具备 .NET Framework 4.7.2 或更高版本

安装器会搜索 Steam 游戏库 核验游戏架构和随包文件 保留支持的旧框架 遇到未知加载器和同名冲突时停止

Linux 仍需启用 Proton 并设置下面的启动选项 安装器不会改写 Steam 设置

### 手动安装与启动选项

1. 退出游戏 在 Steam 库中右键游戏 选管理 浏览本地文件 以能看到 `Card Survival - Tropical Island.exe` 的目录为准
2. 复制 `BepInEx` 目录 首次安装还要复制 `winhttp.dll` 和 `doorstop_config.ini` 以及 `.doorstop_version` 已装兼容框架时只放入 `BepInEx/plugins/IslandCoop` 目录 Linux 下保留大小写和隐藏文件 安装完成后检查下面的目录结构 加载器会自动运行插件 电脑上无需安装 APK LemonLoader 或单独安装 .NET SDK
3. Windows 直接从 Steam 启动 Linux 和 Steam Deck 进入游戏属性 兼容性选择 Proton 再将下面一行填入通用 启动选项 有自定义启动选项时先记下原值 合并时只保留一个 `%command%`

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

```text
Card Survival - Tropical Island.exe
Card Survival - Tropical Island_Data/Managed/Assembly-CSharp.dll
winhttp.dll
doorstop_config.ini
.doorstop_version
BepInEx/core/BepInEx.dll
BepInEx/plugins/IslandCoop/IslandCoop.Desktop.dll
BepInEx/plugins/IslandCoop/BouncyCastle.Cryptography.dll
```

前两项由游戏自带 完整包带框架和插件 插件包只添加两个插件 DLL 和说明资料 不要把测试目录 `Desktop/refs` 安卓 DLL 或其他版本的 Unity 和 Json.NET 文件放进游戏

## 进入房间

1. 所有人使用兼容的协议 7 版本 连接同一可信局域网 各自进入测试存档 先存一次 等行动 对话和移动结束
2. 按 **F8** 或点左上角 **Coop** 可选择 **中文** 或 **EN** 打开 [岛屿手册](CONTENT.md) 可在读档前规划角色 隐藏面板后房间仍保持在线
3. 房主选好营地编号 点创建局域网房间 再点 `PIN` 多个地址时点房主地址切换网卡 选择与队友同网段的私有 IPv4 找不到地址时在系统网络设置中查看 六位房间码只交给队友
4. 队友点房主地址和房间码输入后选择加入局域网房间 可使用屏幕数字键 键盘或 `Ctrl+V` 粘贴 `Tab` 切换输入项 `Delete` 清空 `Backspace` 删除一位 `Enter` 完成 `Esc` 返回
5. **在 90 秒内核对房主屏幕的全部四组 共 16 个十六进制字符** 完全一致才确认 开新房时校验码会改变 遇到不一致就取消 重新核实房主
6. 先试分工 信号 查看队伍和材料需求 各自保留背包 地图 日期和战斗 陪伴默认关闭 启用会修改本机孤独感 仓库按营地 地点和本地存档关联 交接会操作原版卡牌并自动保存 休息消耗本地游戏时间 详见[协作机制](PROTOCOL.md)

## 常见问题

| 现象 | 处理方法 |
| --- | --- |
| 没有入口 | 确认解压目录层级 按 F8 查看 `BepInEx/LogOutput.log` 里是否有 `IslandCoop desktop` 若无日志 先确认框架 Linux 再检查启动选项  |
| 有框架但插件未加载 | 确认游戏是 Windows x64 Unity Mono 检查两个插件 DLL 是否完整 有无同名旧版或重复依赖 此插件只针对上面列出的原版程序名  |
| 显示简易菜单 | 等待场景加载完成 正常时日志会出现 `Original game interface ready` 若持续显示简易菜单 请记录游戏版本和日志中的异常类型 |
| 中文显示方框 | 先点 EN 然后检查原版语言和字体设置 简易菜单会尝试微软雅黑 Noto Sans CJK SC 文泉驿微黑等字体 也可检查 Proton 环境里的中文字体 |
| 连接超时 | 仅为房主的游戏进程在可信专用网络允许 TCP 41835 入站 核对地址和端口占用 检查访客 Wi-Fi 隔离 VPN 睡眠和网络变化 无需关闭防火墙或配置公网端口转发  |
| 存档或仓库不可用 | 原版存档先保存一次 等地图空闲再打开面板 检查 `BepInEx/config/IslandCoop/runtime.txt` 的 `CSTI_GAME_READY` 和各项能力 `save=False` 时先排查存档接口和本地写入权限  |
| 切换地图或暂停后离线 | 恢复到原角色和地点再重新加入 切换完整场景会关闭房间 联机时请求后台继续运行 离开后恢复原设置 操作系统休眠仍会断线  |
| 交接中断 | 保留所有记录 原角色 原存档重新连到原房主和原营地 回原地点核实地面卡牌和存档 再决定是否确认 不要猜测结果 删除订单或重复交接  |

## 数据与卸载

- `BepInEx/config/io.github.ancientmoon142.islandcoop.cfg` 保存语言和折叠按钮开关 退出游戏后将 `ShowButton` 设为 `false` 可只留 F8
- `BepInEx/config/IslandCoop/character-plan.json` 只保存自建方案中的特质编号
- `BepInEx/config/IslandCoop/saves/` 保存分档的公共仓库 订单与交接记录 将原游戏存档和这一整个目录一起备份 一起恢复 复用存档槽前应结束全部交接并备份旧数据
- 升级和卸载前结束交接 通知队友 保存并退出游戏 把 `BepInEx/plugins/IslandCoop` 整个移到 `plugins` 目录之外 其他模组仍需框架时保留 BepInEx 和启动选项 仅在不再使用框架时还原原文件和启动选项

## 开发与验收

编译和离线打包命令见[构建文档](BUILD.md) 桌面插件通过 BepInEx 5 的 `BaseUnityPlugin` 接入 Android 入口仍由原加载器调用 两端共用协议 房间 工时 存档和交接逻辑 桌面端调用游戏自带的 Newtonsoft.Json 和随包附带的 Bouncy Castle BepInEx 元数据中的四段版本 `0.6.0.1` 对应本次 `0.6.0-rc.1` 候选包

- `Desktop/Tests/Contracts.cs` 只读检查游戏和引擎元数据 本次核对使用 [CSTI-ModCore 的公开参考程序集](https://github.com/SatoshiNoPikachu/CSTI-ModCore/tree/68415a9ee65d30c30fac8a91278f1eb767c65f01/lib) 游戏和 Unity 接口的核对结果见同版 VALIDATION.md 参考程序集不随包提供 匹配签名不能验证实际行为或游戏数据
- 桌面套件在 BepInEx 5.4.23.6 和 5.4.21 上运行 另在模拟 x86-64 Linux 的 Mono 和 Wine 中复核 内容包括实际 BepInEx 插件发现 界面操作 协议和模拟保存
- 运行了三种四人组合 电脑四人 电脑和安卓各两人且电脑当房主 电脑和安卓各两人且安卓当房主 每种组合各跑过协议和菜单测试 混合菜单测试使用安卓 0.6.0-rc.1 助手内的原始插件 还用 LemonLoader 自带的 ARM64 .NET 8.0.6 和模拟 x86-64 的 Mono 跨运行库复测 所有进程通过本机回环通信
- 实机验收仍需在 Windows 和 Proton 分别试装 检查面板文字与点击 存档切换 后台恢复 跨机组队 同时领物 重连 原生保存与还原 记录版本和结果时删去房间码 校验码 IP 和个人存档信息
