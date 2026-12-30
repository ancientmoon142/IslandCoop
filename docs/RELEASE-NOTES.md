# 岛屿联机 0.6.0-rc.1

卡牌生存 热带岛屿的二至四人局域网协作模组

**公开测试版** 全队请一起升级到协议 7

每人需要自备游戏　[Steam 电脑原版](https://store.steampowered.com/app/1694420/Card_Survival_Tropical_Island/)　[Google Play 安卓原版](https://play.google.com/store/apps/details?id=com.winterspringgames.survivaljourney)

## 只选一个下载

| 平台 | 下载 | 安装 |
| --- | --- | --- |
| 整队 | [整队合集 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-team.zip) | 解压后看 START.txt 电脑用 PC 手机用 Android |
| Windows 和 Linux | [电脑整合包 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-win-linux.zip) | 完整解压后 Windows 运行 IslandCoop-Windows.exe Linux 运行 IslandCoop-Linux.sh |
| Android | [安卓整合助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android-full.apk) | 首次从助手导出官方框架安装包 再打开导出的工具联网配置 已装匹配框架可直接选择目录 |
| 电脑已有 BepInEx 5 x64 | [仅插件 ZIP](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-plugin-only.zip) | 保留现有框架 |
| 安卓已有 LemonLoader 0.6.5.1 | [轻量助手 APK](https://github.com/ancientmoon142/IslandCoop/releases/download/v0.6.0-rc.1/IslandCoop-0.6.0-rc.1-android.apk) | 检查目录后安装联机模组 |

> **升级前用旧版结束交接 取回物资 备份游戏和联机目录**
>
> 自建角色的仓库按角色配置分开 旧库存不会自动合并
>
> **安卓手机执行 Patch 会清除游戏数据** 先确认备份能恢复 请阅读 [框架官方说明](https://github.com/LemonLoader/MelonLoader/wiki/Installation)

Linux 和 Steam Deck 请启用 Proton 再将下行复制到 Steam 游戏启动选项

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

电脑从 Steam 启动后按 **F8** 安卓每次启动在 **Mods** 中核对完整校验值再加载 **IslandCoop**

点 **Coop** 再点 **中文** 打开 **岛屿手册** 各自读档保存一次 房主创建房间并点 **PIN** 队友使用私有地址和六位房间码连接 逐组对照四组校验码 一致后才确认

## 新增玩法

- 联机面板和游戏内的 Mods 菜单使用本机原版设置的书页 装订环 字体和按钮样式 原版界面暂不可用时自动切换到简易菜单
- 预览猎人 农夫 游客和人鱼开局 复制特质 在读档前拟定自建方案 再到原版新游戏创建角色
- 十三个手册章节 查看蓝图阶段 材料缺额 工具 液体数量 指南 事件 行动和关联内容
- 十八种工种 五种协作目标 支持队友认领 取消和对齐结束时间
- 修正七种指定设施的地点卡识别 扩展仓库支持更多符合检查的普通堆叠物品
- 清理模组面板和安装提示中的装饰符号

地图 战斗 事件和背包各自推进 未实现整个世界同步 陪伴会影响孤独感 交接会改动真实卡牌并自动保存 唯一物品和带状态的复杂卡牌受限

## 验证范围

| 已检查 | 方法与范围 |
| --- | --- |
| 原版界面 | 静态核对安卓主菜单和游戏场景中 20 个图像引用 6 处文字和 2 个按钮高亮目标 双端模拟四种屏幕尺寸和按钮操作 |
| 角色和手册 | 本地 v1.05ac 游戏数据驱动的模拟检查 2860 个注册对象 其中包含 1908 张卡牌 89 项特质 303 个目标 另有 488 条指南和 119 个页面 |
| 手册点击 | 两端各自模拟进入十三个章节 中英文共打开 6934 个条目和 7204 页说明 核对选中对象和按钮布局 |
| 自建角色 | 用 89 项特质和模拟角色检查 4007 种配置 每端拦截 12021 次不匹配的存档检查 不代表原版允许这些开局 |
| 蓝图 | 核对 440 个阶段 1129 条材料要求和 58 项液体条件 |
| 行动和说明 | 核对 3053 条行动及 3813 条触发与结果关联 模拟 536 条指南内容的显示和隐藏 |
| 中英文 | 电脑和安卓各完成 6934 次目标编码与读回 真实样本有十一类卡牌 手牌类别用模拟样例补测 |
| 跨端互读 | 电脑和安卓互换房主 通过本机管道各核对 1734 轮四人请求和回复 |
| 多人 | 实际插件与模拟游戏对象 四个本机进程检查电脑组 安卓组 电脑房主混合组 安卓房主混合组 |
| 物资 | 固定清单中 25 项通过模拟存取和保存 1 种材料和 5 种设施因唯一限制或带状态被拦截 |
| 安装 | Windows 命令行 Linux 脚本和安卓助手均使用测试目录 检查升级和失败回退 |

手机模拟四个 x64 Windows 进程时发现冷启动可能超过测试等待时间 一次计时约 67 秒 延长测试等待后完成联机和交接 游戏插件的连接限制没有改变

**尚未验证** 原游戏内界面渲染与触控 逐场战斗 事件分支和结局 实机存档写入与恢复 四台物理设备联机及手机系统文件选择器 请先用可舍弃的存档试用

[电脑安装](https://github.com/ancientmoon142/IslandCoop/blob/v0.6.0-rc.1/docs/DESKTOP.md)　[手机速查](https://github.com/ancientmoon142/IslandCoop/blob/v0.6.0-rc.1/快速开始.txt)　[玩法手册](https://github.com/ancientmoon142/IslandCoop/blob/v0.6.0-rc.1/docs/CONTENT.md)　[测试明细](https://github.com/ancientmoon142/IslandCoop/blob/v0.6.0-rc.1/docs/TESTING.md)　[校验和回退](https://github.com/ancientmoon142/IslandCoop/blob/v0.6.0-rc.1/docs/RELEASE.md)

原版游戏和存档不在发行包中 项目源码和许可随版发布 发布附件提供签名校验清单
