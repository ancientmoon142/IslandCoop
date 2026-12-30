岛屿联机    0.6.0-rc.1    Windows x64    Linux 和 Steam Deck 使用 Proton

卡牌生存 热带岛屿    非官方局域网协作模组    2 至 4 人    协议 7
请先备份游戏存档和 BepInEx/config/IslandCoop    用可舍弃的存档试用
已通过模拟对象测试    仍需在 Windows 和 Proton 下运行原游戏验收

一    首次安装

退出游戏    将电脑整合包完整解压到任意空文件夹
整队合集里的 PC 目录与电脑整合包内容相同
不要在压缩包预览窗口里直接运行安装程序

Windows    打开 IslandCoop-Windows.exe
检查找到的目录    找不到时选择游戏程序    确认后从 Steam 启动游戏
需要系统提供的 .NET Framework 4.7.2 或更高版本

Linux 和 Steam Deck    进入桌面模式    在这个文件夹打开终端并执行
bash IslandCoop-Linux.sh
确认游戏目录    若未找到请手动选择或输入游戏目录的完整路径
在 Steam 游戏属性里启用 Proton    在通用的启动选项里填写
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
保留双引号    已有启动选项请先记下原值    合并时只保留一个 %command%
从 Steam 启动 Windows 版游戏    无需另装 Linux 原生加载器

二    已有模组和手动安装

整合包里的安装程序会尝试保留支持的既有框架    遇到未知文件会停止
旧版升级前先结束所有交接并取回物资    一起备份模组目录和游戏存档
如果 BepInEx 5 x64 已能正常运行    也可单独下载 plugin-only.zip
遇到其他加载器或来源不明的同名文件    请先确认其用途    不要直接覆盖

在 Steam 库右键游戏    选管理    选浏览本地文件
首次手动安装把电脑整合包里的 BepInEx 目录和以下三个文件放到游戏程序旁
winhttp.dll    doorstop_config.ini    .doorstop_version
已有兼容框架只需复制 BepInEx/plugins/IslandCoop 目录
Linux 保留大小写和隐藏文件    目录结构示例

Card Survival - Tropical Island.exe
BepInEx/core/BepInEx.dll
BepInEx/plugins/IslandCoop/IslandCoop.Desktop.dll
BepInEx/plugins/IslandCoop/BouncyCastle.Cryptography.dll

三    开局和组队

按 F8 或点 Coop    点中文切换语言    隐藏面板会保留连接
打开岛屿手册    选择角色与开局    可以复制预设的特质到自建方案
实际角色在原版新游戏里创建    读档后再查看状态 蓝图和物资
各自保存一次    房主选营地并创建局域网房间    点 PIN 展开房主地址和房间码
有多张网卡可点地址切换    选择与队友在同一局域网的 IPv4
队友输入房主地址和六位房间码    点加入局域网房间
逐组对照房主屏幕上的四组校验码    共十六位    全部相同才确认
地址和房间码可以用屏幕键盘输入    Ctrl V 粘贴    Tab 切换
退格删一位    Delete 清空    回车完成    Esc 返回
全队需使用协议 7 且游戏时间单位兼容    安卓队友使用同一版本

先试分工 信号和协作目标    游戏世界和背包各自独立
开启陪伴会调整本机孤独感    休息消耗游戏时间    交接会操作卡牌并自动保存
交接完成后再离开 换档或升级    中断时保留全部记录
回到同一房主 同一营地 同一角色存档和原地点核对    有疑问先暂停交接

四    排查和停用

没有入口    检查文件位置 F8 启动选项和 BepInEx/LogOutput.log
接口不可用    读档后展开面板    查看 BepInEx/config/IslandCoop/runtime.txt
无法加入    检查同一可信局域网和协议    房主仅向专用网络放行游戏 TCP 41835
            不做公网端口转发    访客网络隔离 休眠或换网可能导致断线
面板样式    读取原版设置菜单的笔记本和按钮    加载期间可能短暂显示简易菜单
中文方框    点 EN 切回英文    检查原版语言和字体设置    简易菜单使用系统或 Proton 环境里的字体
配置文件    BepInEx/config/io.github.ancientmoon142.islandcoop.cfg
仓库和交接    BepInEx/config/IslandCoop/saves
停用模组    完成交接后退出游戏    把 BepInEx/plugins/IslandCoop 整个移到 plugins 之外
            保留仓库 配置和其他插件    若不再使用框架再还原框架和启动选项

English quick start

Back up both the game and mod data and use a disposable save
Extract the full package before opening IslandCoop-Windows.exe on Windows
On Linux and Steam Deck run bash IslandCoop-Linux.sh in the extracted directory
Enable Proton and copy the WINEDLLOVERRIDES line above to Steam launch options
For an existing BepInEx 5 x64 setup copy just the IslandCoop plugin directory
Press F8 to open Coop    Open Island guide to plan a survivor
Load and save a game    Use Host LAN and PIN or Join LAN with a private IPv4 and six digits
Compare all four verification groups with the host before accepting
Use a trusted private network only    Finish all transfers before leaving
Worlds stay separate    Storage and Bond can change your save
Live game testing on Windows and Proton remains pending

IslandCoop    GPL-3.0-only    Source and notices in IslandCoop-docs
